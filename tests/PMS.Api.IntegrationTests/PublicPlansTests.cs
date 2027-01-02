using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Application.Common.Subscriptions;
using PMS.Domain.Subscriptions;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// The public landing page (web edition): a visitor with no account reads the plans on offer, their
/// prices and the saving worked out on the server, the trial's days and PMS support; the monthly or
/// yearly choice made there is kept on the new shop's trial.
/// </summary>
public class PublicPlansTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public PublicPlansTests(CustomWebApplicationFactory factory) => _factory = factory;

    private async Task InDbAsync(Func<ApplicationDbContext, Task> work)
    {
        using var scope = _factory.Services.CreateScope();
        await work(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>());
    }

    [Fact]
    public async Task AVisitor_SeesThePublicPlans_WithTheSavingFromTheServer()
    {
        int trialDays = 0;
        await InDbAsync(async db =>
        {
            var standard = await db.Plans.SingleAsync(p => p.Code == PlanCodes.Standard);
            standard.PriceMonthly = 300m;
            standard.PriceYearly = 3000m;
            var settings = await db.PlatformSettings.SingleAsync();
            settings.SupportPhone = "01000000000";
            trialDays = settings.TrialDays;
            await db.SaveChangesAsync();
        });

        var response = await _factory.CreateClient().GetAsync("/api/public/plans");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var data = (await response.Content.ReadFromJsonAsync<ApiResponse<PublicPlansDto>>())!.Data!;

        var plan = Assert.Single(data.Plans.Items);
        Assert.Equal(PlanCodes.Standard, plan.Code);
        Assert.Equal(300m, plan.PriceMonthly);
        Assert.Equal(3000m, plan.PriceYearly);
        Assert.Equal(SubscriptionStatusBuilder.YearlySavingPercent(300m, 3000m), plan.YearlySavingPercent);
        Assert.NotNull(plan.YearlySavingPercent);
        Assert.Equal(trialDays, data.TrialDays);
        Assert.Equal("01000000000", data.Support.Phone);
        // The internal plan of the shops that were here first is never offered.
        Assert.DoesNotContain(data.Plans.Items, p => p.Code == PlanCodes.Internal);
        Assert.Equal(1, data.Plans.TotalCount);
    }

    [Fact]
    public async Task APlanThatIsOffOrPrivate_IsNotShown()
    {
        await InDbAsync(db => db.Plans.Where(p => p.Code == PlanCodes.Standard).ExecuteUpdateAsync(p => p.SetProperty(x => x.IsPublic, false)));
        try
        {
            var data = (await _factory.CreateClient().GetFromJsonAsync<ApiResponse<PublicPlansDto>>("/api/public/plans"))!.Data!;
            Assert.Empty(data.Plans.Items);
        }
        finally
        {
            await InDbAsync(db => db.Plans.Where(p => p.Code == PlanCodes.Standard).ExecuteUpdateAsync(p => p.SetProperty(x => x.IsPublic, true)));
        }
        var bad = await _factory.CreateClient().GetAsync("/api/public/plans?pageSize=0");
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    private async Task<HttpResponseMessage> RegisterAsync(string? cycle)
    {
        var unique = Guid.NewGuid().ToString("N")[..8];
        return await _factory.CreateClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            OrganizationName = $"مكتبة {unique}", Email = $"owner-{unique}@test.com", Password = "Password1!",
            CurrencyCode = "EGP", BillingCycle = cycle,
        });
    }

    [Theory]
    [InlineData("yearly", BillingCycles.Yearly)]
    [InlineData("monthly", BillingCycles.Monthly)]
    [InlineData(null, BillingCycles.Monthly)]
    public async Task TheCyclePickedOnTheLandingPage_IsKeptOnTheTrial(string? picked, string expected)
    {
        var response = await RegisterAsync(picked);
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!;
        Assert.Equal(SubscriptionStates.Trial, auth.User.Subscription!.State);
        await InDbAsync(async db => Assert.Equal(expected,
            await db.TenantSubscriptions.IgnoreQueryFilters().Where(s => s.TenantID == auth.User.TenantId).Select(s => s.BillingCycle).SingleAsync()));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("weekly")]
    public async Task ACycleThatCantBePaid_IsRefused(string cycle)
    {
        var response = await RegisterAsync(cycle);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors![0];
        Assert.Equal(ErrorCodes.Validation.InvalidOption, error.Code);
    }
}
