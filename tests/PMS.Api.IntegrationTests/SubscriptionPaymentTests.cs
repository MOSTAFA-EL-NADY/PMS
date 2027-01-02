using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Domain.Entities;
using PMS.Domain.Subscriptions;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// The shop's "I paid" form (PR A4): the owner reports an InstaPay or Vodafone Cash transfer, it waits
/// for PMS, once per press, once per shop, once per reference across every shop. The admin's
/// confirmation is another process, so it is done straight in the database here.
/// </summary>
public class SubscriptionPaymentTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Password = "Password1!";
    private const decimal MonthlyPrice = 300m;
    private readonly CustomWebApplicationFactory _factory;

    public SubscriptionPaymentTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task<T> InDbAsync<T>(Func<ApplicationDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    /// <summary>A monthly price (no yearly one) and both payment accounts, as the admin sets them.</summary>
    private Task<int> SetUpPayingAsync() => InDbAsync(async db =>
    {
        await db.Plans.Where(p => p.Code == PlanCodes.Standard)
            .ExecuteUpdateAsync(p => p.SetProperty(x => x.PriceMonthly, MonthlyPrice).SetProperty(x => x.PriceYearly, (decimal?)null));
        return await db.PlatformSettings.ExecuteUpdateAsync(s => s
            .SetProperty(x => x.InstaPayAccount, "pms@instapay")
            .SetProperty(x => x.VodafoneCashNumber, "01000000000"));
    });

    private static object Report(Guid? clientId = null, string method = SubscriptionPaymentMethods.InstaPay, string cycle = BillingCycles.Monthly,
        decimal amount = MonthlyPrice, string? reference = null, string? payer = "01111111111") => new
    {
        clientRequestId = clientId ?? Guid.NewGuid(), method, cycle, amount,
        reference = reference ?? Guid.NewGuid().ToString("N")[..12], payerNumber = payer,
    };

    private static async Task<SubscriptionPaymentDto> DataAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<SubscriptionPaymentDto>>())!.Data!;
    }

    private static async Task<string> ErrorAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors![0].Code;

    private static async Task<PagedResult<SubscriptionPaymentDto>> ListAsync(HttpClient client, int page = 1, int pageSize = 10)
        => (await client.GetFromJsonAsync<ApiResponse<PagedResult<SubscriptionPaymentDto>>>($"/api/subscription/payments?page={page}&pageSize={pageSize}"))!.Data!;

    [Fact]
    public async Task TheOwnerReportsAPayment_ItWaits_AndASecondPressSavesNothingNew()
    {
        await SetUpPayingAsync();
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var clientId = Guid.NewGuid();

        var first = await DataAsync(await client.PostAsJsonAsync("/api/subscription/payments",
            Report(clientId, SubscriptionPaymentMethods.VodafoneCash, reference: "ab 12-34", payer: " 01222222222 ")));
        Assert.Equal(SubscriptionPaymentStatuses.Pending, first.Status);
        Assert.Equal("AB1234", first.Reference);
        Assert.Equal("01222222222", first.PayerNumber);
        Assert.Equal(SubscriptionRules.Currency, first.CurrencyCode);
        Assert.False(first.RecordedByPms);

        // The same press again: the same payment.
        var again = await DataAsync(await client.PostAsJsonAsync("/api/subscription/payments", Report(clientId, reference: "other")));
        Assert.Equal(first.Id, again.Id);

        // Another one while the first waits: refused.
        var second = await client.PostAsJsonAsync("/api/subscription/payments", Report());
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Equal(ErrorCodes.SubscriptionPayment.PendingExists, await ErrorAsync(second));
        Assert.Equal(first.Id, Assert.Single((await ListAsync(client)).Items).Id);
    }

    [Fact]
    public async Task AReference_IsReportedOnce_AcrossEveryShop_UntilItIsRejected()
    {
        await SetUpPayingAsync();
        var (shopA, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var (shopB, authB) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var reference = "TX" + Guid.NewGuid().ToString("N")[..8];

        var a = await DataAsync(await shopA.PostAsJsonAsync("/api/subscription/payments", Report(reference: reference)));
        // Written another way, it is still the same reference.
        var taken = await shopB.PostAsJsonAsync("/api/subscription/payments", Report(reference: $" {reference.ToLowerInvariant()[..4]} {reference.ToLowerInvariant()[4..]}"));
        Assert.Equal(HttpStatusCode.BadRequest, taken.StatusCode);
        Assert.Equal(ErrorCodes.SubscriptionPayment.ReferenceUsed, await ErrorAsync(taken));
        // The same reference by the other method is another transfer.
        await DataAsync(await shopB.PostAsJsonAsync("/api/subscription/payments", Report(method: SubscriptionPaymentMethods.VodafoneCash, reference: reference)));

        // PMS rejects shop A's: the reference is free again, and shop A sees why.
        await InDbAsync(db => db.SubscriptionPayments.IgnoreQueryFilters().Where(p => p.Id == a.Id)
            .ExecuteUpdateAsync(p => p.SetProperty(x => x.Status, SubscriptionPaymentStatuses.Rejected)
                .SetProperty(x => x.RejectReason, "المبلغ ما وصلش").SetProperty(x => x.DecidedAt, DateTime.UtcNow)));
        var rejected = Assert.Single((await ListAsync(shopA)).Items);
        Assert.Equal(SubscriptionPaymentStatuses.Rejected, rejected.Status);
        Assert.Equal("المبلغ ما وصلش", rejected.RejectReason);
        await DataAsync(await shopA.PostAsJsonAsync("/api/subscription/payments", Report(reference: reference)));
        // Shop B never sees shop A's payments.
        Assert.All((await ListAsync(shopB)).Items, p => Assert.Equal(SubscriptionPaymentMethods.VodafoneCash, p.Method));
        Assert.NotEqual(Guid.Empty, authB.User.TenantId);
    }

    [Fact]
    public async Task TheFormIsRefused_WhenTheCycleOrTheMethodCantBePaid_OrTheFieldsAreWrong()
    {
        await SetUpPayingAsync();
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var yearly = await client.PostAsJsonAsync("/api/subscription/payments", Report(cycle: BillingCycles.Yearly));
        Assert.Equal(ErrorCodes.SubscriptionPayment.CycleUnavailable, await ErrorAsync(yearly));

        foreach (var bad in new[]
                 {
                     Report(method: "cash"), Report(cycle: BillingCycles.None), Report(amount: 0),
                     Report(reference: " - "), Report(payer: null),
                 })
        {
            var response = await client.PostAsJsonAsync("/api/subscription/payments", bad);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        try
        {
            await InDbAsync(db => db.PlatformSettings.ExecuteUpdateAsync(s => s.SetProperty(x => x.VodafoneCashNumber, (string?)null)));
            var noAccount = await client.PostAsJsonAsync("/api/subscription/payments", Report(method: SubscriptionPaymentMethods.VodafoneCash));
            Assert.Equal(ErrorCodes.SubscriptionPayment.MethodUnavailable, await ErrorAsync(noAccount));
        }
        finally
        {
            await SetUpPayingAsync();
        }
        Assert.Empty((await ListAsync(client)).Items);
    }

    [Fact]
    public async Task AnExpiredShop_CanStillReport_AndIsOpenOncePmsConfirms()
    {
        await SetUpPayingAsync();
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var grace = await InDbAsync(db => db.PlatformSettings.Select(s => s.GraceDays).FirstAsync());
        await InDbAsync(db => db.TenantSubscriptions.IgnoreQueryFilters().Where(s => s.TenantID == auth.User.TenantId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.TrialEndsAt, DateTime.UtcNow.AddDays(-(grace + 1)))));
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/product")).StatusCode);

        var payment = await DataAsync(await client.PostAsJsonAsync("/api/subscription/payments", Report()));
        Assert.Equal(SubscriptionPaymentStatuses.Pending, Assert.Single((await ListAsync(client)).Items).Status);

        // PMS confirms (the admin API does this): a month from now, and the shop opens at once.
        var end = DateTime.UtcNow.AddMonths(1);
        await InDbAsync(async db =>
        {
            await db.SubscriptionPayments.IgnoreQueryFilters().Where(p => p.Id == payment.Id).ExecuteUpdateAsync(p => p
                .SetProperty(x => x.Status, SubscriptionPaymentStatuses.Confirmed).SetProperty(x => x.PeriodTo, end));
            return await db.TenantSubscriptions.IgnoreQueryFilters().Where(s => s.TenantID == auth.User.TenantId).ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, SubscriptionStatuses.Active).SetProperty(x => x.CurrentPeriodEnd, end));
        });
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/product")).StatusCode);
        var confirmed = Assert.Single((await ListAsync(client)).Items);
        Assert.Equal(SubscriptionPaymentStatuses.Confirmed, confirmed.Status);
        Assert.Equal(end, confirmed.PeriodTo!.Value, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task PayingIsTheOwners_ACashierCantSeeOrReport()
    {
        await SetUpPayingAsync();
        var (_, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var email = $"cashier-{Guid.NewGuid():N}@test.com";
        await InDbAsync(async db =>
        {
            var hasher = _factory.Services.GetRequiredService<IPasswordHasher>();
            var role = await db.Roles.IgnoreQueryFilters().SingleAsync(r => r.TenantID == auth.User.TenantId && r.Code == RoleCodes.Cashier);
            db.Users.Add(new User
            {
                TenantID = auth.User.TenantId, RoleId = role.Id, StoreId = auth.User.StoreId,
                Username = "كاشير", Email = email, PasswordHash = hasher.Hash(Password),
            });
            return await db.SaveChangesAsync();
        });
        var cashier = _factory.CreateClient();
        var login = await cashier.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = Password });
        cashier.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            (await login.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!.Token);

        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.GetAsync("/api/subscription/payments")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cashier.PostAsJsonAsync("/api/subscription/payments", Report())).StatusCode);
    }

    [Fact]
    public async Task TwoPressesAtTheSameMoment_SaveOnePayment_AndTwoFormsOnePending()
    {
        await SetUpPayingAsync();
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var clientId = Guid.NewGuid();
        var same = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.PostAsJsonAsync("/api/subscription/payments", Report(clientId, reference: "SAME1"))));
        var ids = new HashSet<Guid>();
        foreach (var r in same) ids.Add((await DataAsync(r)).Id);
        Assert.Single(ids);

        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var forms = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => other.PostAsJsonAsync("/api/subscription/payments", Report())));
        Assert.Equal(1, forms.Count(r => r.StatusCode == HttpStatusCode.OK));
        foreach (var r in forms.Where(r => r.StatusCode != HttpStatusCode.OK))
            Assert.Equal(ErrorCodes.SubscriptionPayment.PendingExists, await ErrorAsync(r));
        Assert.Equal(1, (await ListAsync(other)).TotalCount);
    }

    [Fact]
    public async Task TheList_IsPagedOnTheServer_NewestFirst()
    {
        await SetUpPayingAsync();
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        // Twelve decided payments: more than one page of the default ten.
        await InDbAsync(async db =>
        {
            for (var i = 0; i < 12; i++)
                db.SubscriptionPayments.Add(new SubscriptionPayment
                {
                    TenantID = auth.User.TenantId, Amount = MonthlyPrice, Method = SubscriptionPaymentMethods.InstaPay,
                    Reference = $"OLD{i}{Guid.NewGuid():N}"[..20], Cycle = BillingCycles.Monthly,
                    Status = SubscriptionPaymentStatuses.Confirmed, CreatedAt = DateTime.UtcNow.AddDays(-30 + i),
                });
            return await db.SaveChangesAsync();
        });
        var page1 = await ListAsync(client);
        Assert.Equal(12, page1.TotalCount);
        Assert.Equal(10, page1.Items.Count);
        Assert.True(page1.Items[0].ReportedAt > page1.Items[^1].ReportedAt);
        Assert.Equal(2, (await ListAsync(client, page: 2)).Items.Count);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/subscription/payments?pageSize=500")).StatusCode);
    }
}
