using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Regression B04, B10, B11: EF Core turns a sum or a count over a navigation inside GroupBy into a
/// subquery in the SELECT list, which PostgreSQL runs once per group (per day of a year-long trend,
/// per category × store). The figures stay right and only get slow on a big shop, so this test reads
/// the SQL of the screens fixed for it and refuses any aggregate inside a subquery. (Other reports
/// still use one on a handful of groups or on one page of rows, where it costs little: the supplier
/// reports per supplier, the cashier report per cashier.)
/// </summary>
public class QueryShapeTests : IClassFixture<CustomWebApplicationFactory>, IDisposable
{
    /// <summary>"(SELECT COALESCE(sum(" or "(SELECT count(": an aggregate run as a subquery.</summary>
    private static readonly Regex AggregateSubquery =
        new(@"\(\s*SELECT\s+(COALESCE\(\s*)?(sum|count|max|min|avg)\(", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly CustomWebApplicationFactory _factory;
    private readonly ConcurrentBag<(Guid? Tenant, string Sql)> _commands = [];
    private readonly IDisposable _subscription;

    public QueryShapeTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
        _subscription = DiagnosticListener.AllListeners.Subscribe(new ListenerObserver(_commands));
    }

    public void Dispose() => _subscription.Dispose();

    [Fact]
    public async Task StockAndReportScreens_NeverAddUpInASubqueryPerGroup()
    {
        var shop = await CustomerTestData.SeedAsync(_factory);
        var order = await CustomerTestData.SellAsync(shop, null, ("TEE-S", 2), ("LIN-1", 1));
        var refund = new CreateReturnRequest { OrderId = order.Id, StoreId = shop.StoreId, Reason = "changedMind", RefundMethod = "cash" };
        refund.Lines.Add(new CreateReturnLineRequest
        {
            OrderLineId = order.Lines.Single(l => l.Sku == "TEE-S").Id, Quantity = 1, Condition = "good", Restock = true
        });
        Assert.True((await shop.Client.PostAsJsonAsync("/api/returns", refund)).IsSuccessStatusCode);
        var tenant = shop.Auth.User.TenantId;

        var from = Uri.EscapeDataString(DateTime.UtcNow.Date.AddDays(-30).ToString("O"));
        var to = Uri.EscapeDataString(DateTime.UtcNow.Date.AddDays(1).ToString("O"));
        var range = $"from={from}&to={to}";
        string[] screens =
        [
            "/api/inventory/overview", $"/api/inventory/overview?storeId={shop.StoreId}",
            "/api/inventory?pageSize=5", "/api/inventory?status=out&pageSize=5", "/api/inventory?status=low&pageSize=5",
            $"/api/report/summary?{range}", $"/api/report/profit?{range}", $"/api/report/sales-trend?{range}",
            $"/api/report/categories?{range}", $"/api/report/stores?{range}", $"/api/report/products?{range}",
            $"/api/report/cost-changes?{range}",
            "/api/report/slow-movers?days=30", $"/api/report/slow-movers?days=30&storeId={shop.StoreId}", "/api/report/slow-movers/bulk?days=30"
        ];
        _commands.Clear();
        foreach (var screen in screens)
        {
            var response = await shop.Client.GetAsync(screen);
            Assert.True(response.IsSuccessStatusCode, $"{screen}: {await response.Content.ReadAsStringAsync()}");
        }

        var ours = _commands.Where(c => c.Tenant == tenant).Select(c => c.Sql).ToList();
        Assert.NotEmpty(ours);
        Assert.All(ours, sql => Assert.False(AggregateSubquery.IsMatch(sql), sql));
    }

    /// <summary>
    /// The category report never joins sale lines to the catalog in SQL: on a shop PostgreSQL has no
    /// statistics for yet, that join became a nested loop and the report never answered.
    /// </summary>
    [Fact]
    public async Task CategorySales_NeverJoinSaleLinesToTheCatalog()
    {
        var shop = await CustomerTestData.SeedAsync(_factory);
        await CustomerTestData.SellAsync(shop, null, ("TEE-S", 2), ("LIN-1", 1));
        var tenant = shop.Auth.User.TenantId;

        var from = Uri.EscapeDataString(DateTime.UtcNow.Date.AddDays(-30).ToString("O"));
        var to = Uri.EscapeDataString(DateTime.UtcNow.Date.AddDays(1).ToString("O"));
        _commands.Clear();
        var response = await shop.Client.GetAsync($"/api/report/categories?from={from}&to={to}");
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());

        var ours = _commands.Where(c => c.Tenant == tenant).Select(c => c.Sql).ToList();
        Assert.Contains(ours, sql => sql.Contains("\"SalesOrderLines\""));
        Assert.Contains(ours, sql => sql.Contains("\"ProductVariants\""));
        Assert.All(ours.Where(sql => sql.Contains("\"SalesOrderLines\"")), sql =>
        {
            Assert.DoesNotContain("\"ProductVariants\"", sql);
            Assert.DoesNotContain("\"Products\"", sql);
        });
        Assert.All(ours.Where(sql => sql.Contains("\"ProductVariants\"")), sql => Assert.DoesNotContain("\"Products\"", sql));
    }

    /// <summary>Collects every command EF runs, with the tenant its filter was for.</summary>
    private sealed class ListenerObserver(ConcurrentBag<(Guid?, string)> commands) : IObserver<DiagnosticListener>
    {
        public void OnNext(DiagnosticListener listener)
        {
            if (listener.Name == DbLoggerCategory.Name)
                listener.Subscribe(new CommandObserver(commands));
        }

        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }

    private sealed class CommandObserver(ConcurrentBag<(Guid?, string)> commands) : IObserver<KeyValuePair<string, object?>>
    {
        public void OnNext(KeyValuePair<string, object?> e)
        {
            if (e.Key != RelationalEventId.CommandExecuted.Name || e.Value is not CommandExecutedEventData data) return;
            var tenant = data.Command.Parameters.Cast<System.Data.Common.DbParameter>()
                .FirstOrDefault(p => p.ParameterName.Contains("CurrentTenantId"))?.Value as Guid?;
            commands.Add((tenant, data.Command.CommandText));
        }

        public void OnCompleted() { }
        public void OnError(Exception error) { }
    }
}
