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
/// Subscriptions (web edition, PR A3): a new shop starts a free trial; once its trial or paid period
/// and its grace days have passed, only the renewal and support page's requests run. The admin API is
/// another process, so the dates are changed straight in the database here, as they are there.
/// </summary>
public class SubscriptionTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string Password = "Password1!";
    private readonly CustomWebApplicationFactory _factory;

    public SubscriptionTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task<T> InDbAsync<T>(Func<ApplicationDbContext, Task<T>> work)
    {
        using var scope = _factory.Services.CreateScope();
        return await work(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    /// <summary>Moves the shop's trial end (grace days follow it).</summary>
    private Task<int> SetTrialEndAsync(Guid tenantId, DateTime end) => InDbAsync(db => db.TenantSubscriptions.IgnoreQueryFilters()
        .Where(s => s.TenantID == tenantId)
        .ExecuteUpdateAsync(s => s.SetProperty(x => x.TrialEndsAt, end)));

    private async Task<int> GraceDaysAsync() => await InDbAsync(db => db.PlatformSettings.Select(s => s.GraceDays).FirstAsync());

    private static async Task<UserDto> MeAsync(HttpClient client)
        => (await client.GetFromJsonAsync<ApiResponse<UserDto>>("/api/auth/me"))!.Data!;

    private static async Task<ApiError> ErrorAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors![0];

    private async Task<HttpClient> CashierAsync(AuthResultDto owner)
    {
        var email = $"cashier-{Guid.NewGuid():N}@test.com";
        await InDbAsync(async db =>
        {
            var hasher = _factory.Services.GetRequiredService<IPasswordHasher>();
            var role = await db.Roles.IgnoreQueryFilters().SingleAsync(r => r.TenantID == owner.User.TenantId && r.Code == RoleCodes.Cashier);
            db.Users.Add(new User
            {
                TenantID = owner.User.TenantId, RoleId = role.Id, StoreId = owner.User.StoreId,
                Username = "كاشير", Email = email, PasswordHash = hasher.Hash(Password),
            });
            return await db.SaveChangesAsync();
        });
        var client = _factory.CreateClient();
        var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = Password });
        var auth = (await login.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return client;
    }

    [Fact]
    public async Task ANewShop_StartsAFreeTrial_OfTheStandardPlan()
    {
        var before = DateTime.UtcNow;
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var trialDays = await InDbAsync(db => db.PlatformSettings.Select(s => s.TrialDays).FirstAsync());
        Assert.NotNull(auth.User.Subscription);
        Assert.Equal(SubscriptionStates.Trial, auth.User.Subscription!.State);

        var me = (await MeAsync(client)).Subscription!;
        Assert.Equal(SubscriptionStates.Trial, me.State);
        Assert.Equal(PlanCodes.Standard, me.PlanCode);
        Assert.Equal(BillingCycles.Monthly, me.Cycle);
        Assert.InRange(me.EndsAt!.Value, before.AddDays(trialDays).AddMinutes(-1), DateTime.UtcNow.AddDays(trialDays).AddMinutes(1));
        Assert.Equal(trialDays, me.DaysLeft);
        Assert.False(me.ShowWarning);

        var page = (await client.GetFromJsonAsync<ApiResponse<MySubscriptionDto>>("/api/subscription"))!.Data!;
        Assert.Equal(PlanCodes.Standard, page.Plan!.Code);
        Assert.Equal(SubscriptionStates.Trial, page.Status.State);
        // The owner pays, so they see where to send money; a cashier doesn't.
        Assert.NotNull(page.PaymentAccounts);
        var cashier = await CashierAsync(auth);
        var cashierPage = (await cashier.GetFromJsonAsync<ApiResponse<MySubscriptionDto>>("/api/subscription"))!.Data!;
        Assert.Null(cashierPage.PaymentAccounts);
        Assert.Equal(SubscriptionStates.Trial, cashierPage.Status.State);
    }

    [Fact]
    public async Task InGrace_EverythingStillWorks_WithAWarning()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await SetTrialEndAsync(auth.User.TenantId, DateTime.UtcNow.AddDays(-1));

        var me = (await MeAsync(client)).Subscription!;
        Assert.Equal(SubscriptionStates.Grace, me.State);
        Assert.True(me.ShowWarning);
        Assert.Equal(await GraceDaysAsync() - 1, me.DaysLeft);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/product")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/category", new { name = "مهلة" })).StatusCode);
    }

    [Fact]
    public async Task Expired_OnlyTheRenewalPagesRequestsRun_ForEveryRole()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var cashier = await CashierAsync(auth);
        var end = DateTime.UtcNow.AddDays(-(await GraceDaysAsync() + 1));
        await SetTrialEndAsync(auth.User.TenantId, end);

        foreach (var c in new[] { client, cashier })
        {
            // Queries and commands alike: the shop's data stays closed until it renews (the branches
            // list is one every role may read).
            var list = await c.GetAsync("/api/store");
            Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
            var error = await ErrorAsync(list);
            Assert.Equal(ErrorCodes.Subscription.Expired, error.Code);
            Assert.Equal(end, DateTime.Parse(error.Params!["endedAt"]!.ToString()!, null, System.Globalization.DateTimeStyles.RoundtripKind), TimeSpan.FromSeconds(1));

            // The renewal page: who's signed in, the subscription, the user's own language, error reports.
            var me = await MeAsync(c);
            Assert.Equal(SubscriptionStates.Expired, me.Subscription!.State);
            Assert.True(me.Subscription.ShowWarning is false);
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/subscription")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await c.PutAsJsonAsync("/api/auth/me/preferences", new { preferredLanguage = "ar" })).StatusCode);
        }
        Assert.Equal(ErrorCodes.Subscription.Expired,
            (await ErrorAsync(await client.PostAsJsonAsync("/api/category", new { name = "منتهى" }))).Code);
        // A request the role may not send is still refused for the role first (AUTH.FORBIDDEN), then for the subscription.
        Assert.Equal(ErrorCodes.Subscription.Expired, (await ErrorAsync(await client.GetAsync("/api/report/summary"))).Code);

        // Signing in still works (it leads to the renewal page), and so does the password change.
        var login = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = auth.User.Email, Password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        // The admin extends it (another process): open again on the very next request.
        await InDbAsync(db => db.TenantSubscriptions.IgnoreQueryFilters()
            .Where(s => s.TenantID == auth.User.TenantId)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.Status, SubscriptionStatuses.Active)
                .SetProperty(x => x.CurrentPeriodEnd, DateTime.UtcNow.AddMonths(1))));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/product")).StatusCode);
        Assert.Equal(SubscriptionStates.Active, (await MeAsync(client)).Subscription!.State);
    }

    [Fact]
    public async Task ShorterGraceDays_CountForEveryShopAtOnce()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await SetTrialEndAsync(auth.User.TenantId, DateTime.UtcNow.AddDays(-2));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/product")).StatusCode);

        var grace = await GraceDaysAsync();
        try
        {
            await InDbAsync(db => db.PlatformSettings.ExecuteUpdateAsync(s => s.SetProperty(x => x.GraceDays, 1)));
            Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/product")).StatusCode);
        }
        finally
        {
            await InDbAsync(db => db.PlatformSettings.ExecuteUpdateAsync(s => s.SetProperty(x => x.GraceDays, grace)));
        }
    }

    [Fact]
    public async Task SupportDetails_AreOpenToAnyone_ForTheSuspendedMessage()
    {
        var support = (await _factory.CreateClient().GetFromJsonAsync<ApiResponse<SupportInfoDto>>("/api/public/support"))!;
        Assert.True(support.Success);
        Assert.NotNull(support.Data);
    }

    [Fact]
    public async Task AShopWithNoSubscriptionRow_IsNeverLocked()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await InDbAsync(db => db.TenantSubscriptions.IgnoreQueryFilters().Where(s => s.TenantID == auth.User.TenantId).ExecuteDeleteAsync());

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/product")).StatusCode);
        Assert.Equal(SubscriptionStates.Active, (await MeAsync(client)).Subscription!.State);
    }
}
