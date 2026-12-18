using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Domain.Entities;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Roles and permissions end to end: what /me reports, that every request is checked on the
/// server (403 <c>AUTH.FORBIDDEN</c> before validation runs), that disabling a user or changing
/// their role takes effect on the next request with the same token, and that the migration
/// gives tenants that already existed the default permissions.
/// </summary>
public class RbacTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Password = "Password1!";
    private readonly CustomWebApplicationFactory _factory;

    public RbacTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Account(HttpClient Client, AuthResultDto Auth);

    /// <summary>Adds a user with the given system role to the admin's tenant and signs them in.</summary>
    private async Task<Account> AddUserAsync(AuthResultDto admin, string roleCode, string name)
    {
        var tenantId = admin.User.TenantId;
        var email = $"{roleCode.ToLowerInvariant()}-{Guid.NewGuid():N}@test.com";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var role = await db.Roles.IgnoreQueryFilters().SingleAsync(r => r.TenantID == tenantId && r.Code == roleCode);
            db.Users.Add(new User
            {
                TenantID = tenantId,
                RoleId = role.Id,
                StoreId = admin.User.StoreId,
                Username = name,
                Email = email,
                PasswordHash = hasher.Hash(Password),
            });
            await db.SaveChangesAsync();
        }

        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = Password });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var auth = (await response.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return new Account(client, auth);
    }

    private async Task<(Account Admin, Account Manager, Account Cashier)> TeamAsync()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var admin = new Account(client, auth);
        return (admin, await AddUserAsync(auth, RoleCodes.Manager, "مدير الفرع"), await AddUserAsync(auth, RoleCodes.Cashier, "كاشير"));
    }

    private static async Task<UserDto> MeAsync(HttpClient client)
        => (await client.GetFromJsonAsync<ApiResponse<UserDto>>("/api/auth/me"))!.Data!;

    private static async Task<ApiError> FirstErrorAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();

    private static async Task AssertForbiddenAsync(HttpResponseMessage response, string permission)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var error = await FirstErrorAsync(response);
        Assert.Equal(ErrorCodes.Auth.Forbidden, error.Code);
        Assert.Contains(permission, error.Params!["permission"]!.ToString());
    }

    /// <summary>
    /// The request got past authorization: it may still fail validation or not find its row,
    /// but it was never refused for who sent it.
    /// </summary>
    private static async Task AssertAllowedAsync(HttpResponseMessage response, string what)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized),
            $"{what}: {(int)response.StatusCode} {body}");
        Assert.DoesNotContain(ErrorCodes.Auth.Forbidden, body);
    }

    [Fact]
    public async Task Me_ReportsTheRoleCodeAndItsPermissions()
    {
        var (admin, manager, cashier) = await TeamAsync();

        var adminMe = await MeAsync(admin.Client);
        Assert.Equal(RoleCodes.Admin, adminMe.Role);
        Assert.Equal(Permissions.All.OrderBy(p => p, StringComparer.Ordinal), adminMe.Permissions);
        Assert.Equal(adminMe.Permissions, admin.Auth.User.Permissions);

        var managerMe = await MeAsync(manager.Client);
        Assert.Equal(RoleCodes.Manager, managerMe.Role);
        Assert.Equal(DefaultRolePermissions.Manager.OrderBy(p => p, StringComparer.Ordinal), managerMe.Permissions);

        var cashierMe = await MeAsync(cashier.Client);
        Assert.Equal(RoleCodes.Cashier, cashierMe.Role);
        Assert.Equal(DefaultRolePermissions.Cashier.OrderBy(p => p, StringComparer.Ordinal), cashierMe.Permissions);
        Assert.Equal(cashierMe.Permissions, cashier.Auth.User.Permissions);
    }

    [Fact]
    public async Task Cashier_IsRefusedOwnerAndManagerWork()
    {
        var (_, _, cashier) = await TeamAsync();
        var c = cashier.Client;

        await AssertForbiddenAsync(await c.PostAsJsonAsync($"/api/pos/orders/{Guid.NewGuid()}/void", new { reason = "x" }), Permissions.Sales.Void);
        await AssertForbiddenAsync(await c.GetAsync("/api/report/profit"), Permissions.Finance.ReportsProfit);
        await AssertForbiddenAsync(await c.GetAsync("/api/report/summary"), Permissions.Finance.ReportsSales);
        await AssertForbiddenAsync(await c.GetAsync("/api/expenses"), Permissions.Finance.ExpensesManage);
        await AssertForbiddenAsync(await c.PostAsJsonAsync($"/api/purchase-orders/{Guid.NewGuid()}/payments", new { }), Permissions.Purchasing.Pay);
        await AssertForbiddenAsync(await c.PutAsJsonAsync("/api/tax-rate/default", new SetDefaultTaxRateRequest { Name = "VAT", RatePercent = 14 }), Permissions.Admin.SettingsManage);
        await AssertForbiddenAsync(await c.PostAsJsonAsync("/api/store", new SaveStoreRequest { Name = "فرع جديد" }), Permissions.Admin.StoresManage);
        await AssertForbiddenAsync(await c.GetAsync("/api/product"), Permissions.Catalog.Manage);
        await AssertForbiddenAsync(await c.GetAsync("/api/purchase-orders"), Permissions.Purchasing.Manage);
        await AssertForbiddenAsync(await c.PostAsJsonAsync("/api/inventory/adjust", new { }), Permissions.Inventory.Adjust);
    }

    [Fact]
    public async Task Cashier_CanDoTheirDailyWork()
    {
        var (_, _, cashier) = await TeamAsync();
        var c = cashier.Client;

        foreach (var url in new[]
                 {
                     "/api/pos/items?search=x", "/api/pos/orders", "/api/inventory", "/api/inventory/overview",
                     "/api/store", "/api/tax-rate/default", "/api/customers", "/api/category", "/api/loyalty/settings",
                 })
        {
            await AssertAllowedAsync(await c.GetAsync(url), url);
        }
    }

    [Fact]
    public async Task Manager_IsRefusedOwnerOnlyWork_ButMayVoidAndReceive()
    {
        var (_, manager, _) = await TeamAsync();
        var m = manager.Client;

        await AssertForbiddenAsync(await m.GetAsync("/api/report/profit"), Permissions.Finance.ReportsProfit);
        await AssertForbiddenAsync(await m.GetAsync("/api/report/inventory-valuation"), Permissions.Finance.ReportsProfit);
        await AssertForbiddenAsync(await m.GetAsync("/api/expenses"), Permissions.Finance.ExpensesManage);
        await AssertForbiddenAsync(await m.PostAsJsonAsync($"/api/purchase-orders/{Guid.NewGuid()}/payments", new { }), Permissions.Purchasing.Pay);
        await AssertForbiddenAsync(await m.PostAsJsonAsync("/api/store", new SaveStoreRequest { Name = "فرع جديد" }), Permissions.Admin.StoresManage);
        await AssertForbiddenAsync(await m.PutAsJsonAsync("/api/tax-rate/default", new SetDefaultTaxRateRequest { Name = "VAT", RatePercent = 14 }), Permissions.Admin.SettingsManage);

        // Allowed: the request reaches the handler, which can't find the order.
        var voided = await m.PostAsJsonAsync($"/api/pos/orders/{Guid.NewGuid()}/void", new VoidSaleRequest { Reason = "خطأ في الفاتورة" });
        Assert.Equal(HttpStatusCode.NotFound, voided.StatusCode);
        var received = await m.PostAsJsonAsync($"/api/purchase-orders/{Guid.NewGuid()}/receipts",
            new ReceivePurchaseOrderRequest { Lines = { new ReceiveLineRequest { LineId = Guid.NewGuid(), Quantity = 1 } } });
        await AssertAllowedAsync(received, "receipts");

        foreach (var url in new[] { "/api/report/summary", "/api/product", "/api/purchase-orders", "/api/inventory/transfers" })
        {
            await AssertAllowedAsync(await m.GetAsync(url), url);
        }
    }

    [Fact]
    public async Task Forbidden_IsDecidedBeforeTheBodyIsValidated()
    {
        var (_, _, cashier) = await TeamAsync();

        // An empty reason would be a 400 validation error; the cashier never gets that far.
        var response = await cashier.Client.PostAsJsonAsync($"/api/pos/orders/{Guid.NewGuid()}/void", new VoidSaleRequest { Reason = "" });
        await AssertForbiddenAsync(response, Permissions.Sales.Void);
    }

    [Fact]
    public async Task DisablingAUser_StopsTheirNextRequest_WithTheSameToken()
    {
        var (_, _, cashier) = await TeamAsync();
        Assert.True((await cashier.Client.GetAsync("/api/pos/orders")).IsSuccessStatusCode);

        await UpdateUserAsync(cashier.Auth.User.Id, u => u.IsActive = false);

        foreach (var url in new[] { "/api/pos/orders", "/api/auth/me" })
        {
            var response = await cashier.Client.GetAsync(url);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.Equal(ErrorCodes.Auth.UserDisabled, (await FirstErrorAsync(response)).Code);
        }
    }

    [Fact]
    public async Task ChangingARole_TakesEffectOnTheNextRequest_WithTheSameToken()
    {
        var (admin, _, cashier) = await TeamAsync();
        await AssertForbiddenAsync(await cashier.Client.GetAsync("/api/report/profit"), Permissions.Finance.ReportsProfit);

        var adminRoleId = await RoleIdAsync(admin.Auth.User.TenantId, RoleCodes.Admin);
        await UpdateUserAsync(cashier.Auth.User.Id, u => u.RoleId = adminRoleId);

        await AssertAllowedAsync(await cashier.Client.GetAsync("/api/report/profit"), "/api/report/profit");
        Assert.Equal(RoleCodes.Admin, (await MeAsync(cashier.Client)).Role);
    }

    [Fact]
    public async Task ARoleInAnotherTenant_GrantsNothingHere()
    {
        var (adminA, _, _) = await TeamAsync();
        var (adminB, _, cashierB) = await TeamAsync();

        // Point tenant B's cashier at tenant A's admin role: the composite FK refuses it.
        var foreignRoleId = await RoleIdAsync(adminA.Auth.User.TenantId, RoleCodes.Admin);
        await Assert.ThrowsAnyAsync<DbUpdateException>(() => UpdateUserAsync(cashierB.Auth.User.Id, u => u.RoleId = foreignRoleId));
        Assert.Equal(RoleCodes.Cashier, (await MeAsync(cashierB.Client)).Role);
        Assert.NotEqual(adminA.Auth.User.TenantId, adminB.Auth.User.TenantId);
    }

    [Fact]
    public async Task Anonymous_OnlyReachesLoginAndRegistration()
    {
        var client = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/store")).StatusCode);

        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = "nobody@test.com", Password = "wrong-password" });
        Assert.NotEqual(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.NotEqual(ErrorCodes.Auth.Forbidden, (await FirstErrorAsync(login)).Code);
    }

    [Fact]
    public async Task Migration_GivesExistingTenantsTheDefaultPermissions()
    {
        var databaseName = $"pms_rbac_migration_{Guid.NewGuid():N}";
        var connectionString = new NpgsqlConnectionStringBuilder(_factory.ConnectionString) { Database = databaseName }.ConnectionString;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>().UseNpgsql(connectionString).Options;

        await using var db = new ApplicationDbContext(options, new NoTenant());
        try
        {
            var migrator = db.GetService<IMigrator>();
            await migrator.MigrateAsync("20261218133504_AddSupplierItemCodes");

            var tenantId = Guid.NewGuid();
            var roles = new Dictionary<string, Guid> { ["Admin"] = Guid.NewGuid(), ["Manager"] = Guid.NewGuid(), ["Cashier"] = Guid.NewGuid(), ["Stock clerk"] = Guid.NewGuid() };
            await using (var connection = new NpgsqlConnection(connectionString))
            {
                await connection.OpenAsync();
                await InsertRowAsync(connection, "Tenants", new() { ["Id"] = tenantId, ["Name"] = "متجر قديم", ["Slug"] = $"old-{tenantId:N}" });
                foreach (var (name, id) in roles)
                    await InsertRowAsync(connection, "Roles", new() { ["Id"] = id, ["TenantID"] = tenantId, ["Name"] = name });
            }

            await migrator.MigrateAsync();

            var granted = await db.RolePermissions.IgnoreQueryFilters()
                .Where(p => p.TenantID == tenantId)
                .Select(p => new { p.RoleId, p.PermissionKey })
                .ToListAsync();
            string[] For(Guid roleId) => granted.Where(g => g.RoleId == roleId).Select(g => g.PermissionKey).OrderBy(k => k, StringComparer.Ordinal).ToArray();

            Assert.Equal(Permissions.All.OrderBy(k => k, StringComparer.Ordinal), For(roles["Admin"]));
            Assert.Equal(DefaultRolePermissions.Manager.OrderBy(k => k, StringComparer.Ordinal), For(roles["Manager"]));
            Assert.Equal(DefaultRolePermissions.Cashier.OrderBy(k => k, StringComparer.Ordinal), For(roles["Cashier"]));
            Assert.Empty(For(roles["Stock clerk"]));

            var migrated = await db.Roles.IgnoreQueryFilters().Where(r => r.TenantID == tenantId).ToListAsync();
            Assert.All(migrated, r => Assert.Equal(r.Name, r.Code));
            Assert.Equal(3, migrated.Count(r => r.IsSystem));
            Assert.False(migrated.Single(r => r.Name == "Stock clerk").IsSystem);
        }
        finally
        {
            await db.Database.EnsureDeletedAsync();
        }
    }

    private async Task UpdateUserAsync(Guid userId, Action<User> change)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == userId);
        change(user);
        await db.SaveChangesAsync();
    }

    private async Task<Guid> RoleIdAsync(Guid tenantId, string code)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.Roles.IgnoreQueryFilters().Where(r => r.TenantID == tenantId && r.Code == code).Select(r => r.Id).SingleAsync();
    }

    /// <summary>
    /// Inserts a row into a table as it stood at an older migration, filling every required column
    /// that has no default with a plain value of its type (the given values win).
    /// </summary>
    private static async Task InsertRowAsync(NpgsqlConnection connection, string table, Dictionary<string, object> values)
    {
        var required = new List<(string Name, string Type)>();
        await using (var columns = new NpgsqlCommand(
                         "SELECT column_name, data_type FROM information_schema.columns " +
                         "WHERE table_name = @table AND is_nullable = 'NO' AND column_default IS NULL", connection))
        {
            columns.Parameters.AddWithValue("table", table);
            await using var reader = await columns.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                required.Add((reader.GetString(0), reader.GetString(1)));
        }

        foreach (var (name, type) in required.Where(c => !values.ContainsKey(c.Name)))
        {
            values[name] = type switch
            {
                "uuid" => Guid.NewGuid(),
                "boolean" => true,
                "integer" or "smallint" => 0,
                "bigint" => 0L,
                "numeric" => 0m,
                "timestamp with time zone" or "timestamp without time zone" => DateTime.UtcNow,
                _ => "USD",
            };
        }

        var names = values.Keys.ToList();
        await using var insert = new NpgsqlCommand(
            $"INSERT INTO \"{table}\" ({string.Join(", ", names.Select(n => $"\"{n}\""))}) " +
            $"VALUES ({string.Join(", ", names.Select((_, i) => $"@p{i}"))})", connection);
        for (var i = 0; i < names.Count; i++)
            insert.Parameters.AddWithValue($"p{i}", values[names[i]]);
        await insert.ExecuteNonQueryAsync();
    }

    private sealed class NoTenant : ITenantContext
    {
        public Guid TenantId => Guid.Empty;
    }
}
