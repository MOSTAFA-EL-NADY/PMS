using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Domain.Common;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Expenses (one-off and recurring) and the profit report: CRUD, catch-up creating each due date
/// once, pause / delete keeping history, coded errors, net profit = gross profit − expenses, a store
/// counting only its own expenses, Arabic categories and tenant isolation.
/// </summary>
public class ExpensesTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ExpensesTests(CustomWebApplicationFactory factory) => _factory = factory;

    // A new tenant's branches and main zone are TimeZones.Default, so "today" is that zone's date.
    private static DateOnly Today => TimeZones.Today(TimeZones.Default);
    private static string Iso(DateOnly d) => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private static string Instant(DateTime d) => Uri.EscapeDataString(d.ToString("O", CultureInfo.InvariantCulture));

    private static async Task<T> OkAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    private static async Task<ApiError> ErrorAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
    }

    private static Task<ExpenseDto> AddAsync(HttpClient c, DateOnly date, decimal amount, string category, Guid? storeId = null, string? note = null)
        => c.PostAsJsonAsync("/api/expenses", new SaveExpenseRequest { Date = date, Amount = amount, Category = category, StoreId = storeId, Note = note })
            .ContinueWith(t => OkAsync<ExpenseDto>(t.Result)).Unwrap();

    private static async Task<PagedResult<ExpenseDto>> ListAsync(HttpClient c, string query = "")
        => await OkAsync<PagedResult<ExpenseDto>>(await c.GetAsync($"/api/expenses?pageSize=200&{query}"));

    [Fact]
    public async Task OneOffExpenses_CanBeAddedListedFilteredEditedAndDeleted_InAnyLanguage()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var store = await PosTestData.MainStoreIdAsync(c);

        var rent = await AddAsync(c, Today.AddDays(-3), 1500.005m, "  إيجار   المحل ", store, "شهر نوفمبر");
        Assert.Equal(("إيجار المحل", 1500.01m, "شهر نوفمبر"), (rent.Category, rent.Amount, rent.Note));
        Assert.Equal(store, rent.StoreId);
        Assert.False(string.IsNullOrEmpty(rent.Store));
        var power = await AddAsync(c, Today, 200, "Utilities");

        var all = await ListAsync(c);
        Assert.Equal([power.Id, rent.Id], all.Items.Select(e => e.Id));                // newest first
        Assert.Single((await ListAsync(c, $"storeId={store}")).Items);                 // business-wide one excluded
        Assert.Single((await ListAsync(c, $"category={Uri.EscapeDataString("إيجار المحل")}")).Items);
        Assert.Equal(rent.Id, Assert.Single((await ListAsync(c, $"search={Uri.EscapeDataString("نوفمبر")}")).Items).Id);   // note, Arabic
        Assert.Equal(power.Id, Assert.Single((await ListAsync(c, "search=UTIL")).Items).Id);                                // category, any case
        Assert.Single((await ListAsync(c, $"from={Iso(Today)}&to={Iso(Today)}")).Items);

        var totals = await OkAsync<ExpenseTotalsDto>(await c.GetAsync("/api/expenses/totals"));
        Assert.Equal((2, 1700.01m), (totals.Count, totals.Amount));

        var edited = await OkAsync<ExpenseDto>(await c.PutAsJsonAsync($"/api/expenses/{power.Id}",
            new SaveExpenseRequest { Date = Today, Amount = 250, Category = "Utilities", Note = "ELEC-7" }));
        Assert.Equal((250m, "ELEC-7"), (edited.Amount, edited.Note));

        var categories = await OkAsync<PagedResult<string>>(await c.GetAsync("/api/expenses/categories"));
        Assert.Equal(["Utilities", "إيجار المحل"], categories.Items);

        await OkAsync<bool>(await c.DeleteAsync($"/api/expenses/{power.Id}"));
        Assert.Single((await ListAsync(c)).Items);
        Assert.Equal(ErrorCodes.Expense.NotFound, (await ErrorAsync(await c.DeleteAsync($"/api/expenses/{power.Id}"), HttpStatusCode.NotFound)).Code);
    }

    [Fact]
    public async Task BadInput_IsACodedError()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        Assert.Equal(ErrorCodes.Validation.GreaterThan, (await ErrorAsync(await c.PostAsJsonAsync("/api/expenses",
            new SaveExpenseRequest { Date = Today, Amount = 0, Category = "Rent" }), HttpStatusCode.BadRequest)).Code);
        Assert.Equal(ErrorCodes.Validation.Required, (await ErrorAsync(await c.PostAsJsonAsync("/api/expenses",
            new SaveExpenseRequest { Date = Today, Amount = 5, Category = " " }), HttpStatusCode.BadRequest)).Code);
        Assert.Equal(ErrorCodes.Store.NotFound, (await ErrorAsync(await c.PostAsJsonAsync("/api/expenses",
            new SaveExpenseRequest { Date = Today, Amount = 5, Category = "Rent", StoreId = Guid.NewGuid() }), HttpStatusCode.NotFound)).Code);

        var badFrequency = await ErrorAsync(await c.PostAsJsonAsync("/api/expenses/recurring", new SaveRecurringExpenseRequest
        { Category = "Rent", Amount = 5, Frequency = "daily", StartDate = Today }), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Expense.InvalidFrequency, badFrequency.Code);
        Assert.Equal("daily", badFrequency.Params!["frequency"]!.ToString());
        Assert.Equal(ErrorCodes.Expense.EndBeforeStart, (await ErrorAsync(await c.PostAsJsonAsync("/api/expenses/recurring", new SaveRecurringExpenseRequest
        { Category = "Rent", Amount = 5, Frequency = "monthly", StartDate = Today, EndDate = Today.AddDays(-1) }), HttpStatusCode.BadRequest)).Code);
        Assert.Equal(ErrorCodes.Expense.RecurringNotFound, (await ErrorAsync(await c.PutAsJsonAsync($"/api/expenses/recurring/{Guid.NewGuid()}/active",
            new SetRecurringExpenseActiveRequest { IsActive = false }), HttpStatusCode.NotFound)).Code);
    }

    [Fact]
    public async Task Recurring_CreatesEachDueDateOnce_PausesSkipDates_EditsAffectTheFuture_DeleteKeepsHistory()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        // Weekly, started 3 weeks ago: today and the three weeks before are due = 4 expenses.
        var start = Today.AddDays(-21);
        var cleaning = await OkAsync<RecurringExpenseDto>(await c.PostAsJsonAsync("/api/expenses/recurring", new SaveRecurringExpenseRequest
        { Category = "تنظيف", Amount = 300, Frequency = "weekly", StartDate = start, Note = "شركة النظافة" }));
        Assert.Equal(("weekly", true, Today.AddDays(7)), (cleaning.Frequency, cleaning.IsActive, cleaning.NextDueDate));

        var created = (await ListAsync(c)).Items.Where(e => e.RecurringExpenseId == cleaning.Id).ToList();
        Assert.Equal([Today, Today.AddDays(-7), Today.AddDays(-14), start], created.Select(e => e.Date));
        Assert.All(created, e => Assert.Equal((300m, "تنظيف", "شركة النظافة"), (e.Amount, e.Category, e.Note)));

        // Reading again (and twice at once) never duplicates a date.
        await Task.WhenAll(ListAsync(c), ListAsync(c), c.GetAsync("/api/expenses/totals"));
        Assert.Equal(4, (await ListAsync(c)).Items.Count(e => e.RecurringExpenseId == cleaning.Id));

        // A changed amount applies from now on; the four past expenses keep 300.
        var edited = await OkAsync<RecurringExpenseDto>(await c.PutAsJsonAsync($"/api/expenses/recurring/{cleaning.Id}", new SaveRecurringExpenseRequest
        { Category = "تنظيف", Amount = 350, Frequency = "weekly", StartDate = start }));
        Assert.Equal(350m, edited.Amount);
        Assert.All((await ListAsync(c)).Items.Where(e => e.RecurringExpenseId == cleaning.Id), e => Assert.Equal(300m, e.Amount));

        // Paused: no next date. Pretend a month passed while paused, then resume: nothing back-filled.
        var paused = await OkAsync<RecurringExpenseDto>(await c.PutAsJsonAsync($"/api/expenses/recurring/{cleaning.Id}/active",
            new SetRecurringExpenseActiveRequest { IsActive = false }));
        Assert.Equal((false, (DateOnly?)null), (paused.IsActive, paused.NextDueDate));
        var resumed = await OkAsync<RecurringExpenseDto>(await c.PutAsJsonAsync($"/api/expenses/recurring/{cleaning.Id}/active",
            new SetRecurringExpenseActiveRequest { IsActive = true }));
        Assert.Equal(Today.AddDays(7), resumed.NextDueDate);
        Assert.Equal(4, (await ListAsync(c)).Items.Count);

        var list = await OkAsync<PagedResult<RecurringExpenseDto>>(await c.GetAsync("/api/expenses/recurring"));
        Assert.Equal(cleaning.Id, Assert.Single(list.Items).Id);

        // Deleting the recurring expense keeps the expenses it created, unlinked.
        await OkAsync<bool>(await c.DeleteAsync($"/api/expenses/recurring/{cleaning.Id}"));
        var kept = (await ListAsync(c)).Items;
        Assert.Equal(4, kept.Count);
        Assert.All(kept, e => Assert.Null(e.RecurringExpenseId));
        Assert.Empty((await OkAsync<PagedResult<RecurringExpenseDto>>(await c.GetAsync("/api/expenses/recurring"))).Items);
    }

    [Fact]
    public async Task ProfitReport_NetProfitIsGrossProfitMinusExpenses_AStoreCountsOnlyItsOwnExpenses()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await PosTestData.CreateCategoryAsync(c);
        await PosTestData.CreateProductAsync(c, "تيشيرت", "active",
            new SaveVariantRequest { Sku = "TEE", SellingPrice = 150, CostPrice = 60, IsPrimary = true });
        var store = await PosTestData.MainStoreIdAsync(c);
        var variants = await PosTestData.VariantIdsAsync(c);
        await PosTestData.StockAsync(c, variants["TEE"], store, 10);
        var checkout = new CheckoutRequest { StoreId = store };
        checkout.Lines.Add(new CheckoutLineRequest { VariantId = variants["TEE"], Quantity = 4 });       // 600 net, 240 cost
        checkout.Payments.Add(new CheckoutPaymentRequest { Method = "cash", Amount = 600 });
        await OkAsync<SalesOrderDto>(await c.PostAsJsonAsync("/api/pos/checkout", checkout));

        await AddAsync(c, Today, 100, "إيجار", store);             // the store's own
        await AddAsync(c, Today, 50, "Marketing");                 // business-wide
        await AddAsync(c, Today, 30, "Marketing");
        await AddAsync(c, Today.AddDays(-40), 999, "Old");         // outside both periods

        var from = DateTime.UtcNow.Date.AddDays(-1);
        var to = DateTime.UtcNow.Date.AddDays(2);   // Cairo's today can already be tomorrow in UTC
        var report = await OkAsync<ProfitReportDto>(await c.GetAsync($"/api/report/profit?from={Instant(from)}&to={Instant(to)}"));
        var t = report.Current;
        Assert.Equal((600m, 240m, 360m, 60.00m), (t.NetSales, t.CostOfGoods, t.GrossProfit, t.GrossMarginPercent));
        Assert.Equal(180m, t.Expenses);
        Assert.Equal([("إيجار", 100m), ("Marketing", 80m)], t.ExpensesByCategory.Select(x => (x.Category, x.Amount)));
        Assert.Equal((180m, 30.00m), (t.NetProfit, t.NetMarginPercent));
        Assert.False(report.StoreExpensesOnly);
        Assert.Equal((0m, 0m, (decimal?)null), (report.Previous.Expenses, report.Previous.NetProfit, report.Previous.NetMarginPercent));

        var storeOnly = await OkAsync<ProfitReportDto>(await c.GetAsync($"/api/report/profit?from={Instant(from)}&to={Instant(to)}&storeId={store}"));
        Assert.True(storeOnly.StoreExpensesOnly);
        Assert.Equal((100m, 260m), (storeOnly.Current.Expenses, storeOnly.Current.NetProfit));

        // Another tenant sees none of it.
        var (other, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var theirs = await OkAsync<ProfitReportDto>(await other.GetAsync($"/api/report/profit?from={Instant(from)}&to={Instant(to)}"));
        Assert.Equal((0m, 0m), (theirs.Current.Expenses, theirs.Current.NetSales));
        Assert.Empty((await ListAsync(other)).Items);
    }

    [Fact]
    public async Task ProfitReport_CountsExpenseDaysInTheBranchOrMainTimeZone()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var store = await PosTestData.MainStoreIdAsync(c);
        await AddAsync(c, new DateOnly(2026, 3, 2), 70, "Rent");
        await AddAsync(c, new DateOnly(2026, 3, 2), 20, "Cleaning", store);
        // 2 March in Cairo (UTC+2, the default zone) is [1 March 22:00 UTC, 2 March 22:00 UTC).
        var from = new DateTime(2026, 3, 1, 22, 0, 0, DateTimeKind.Utc);
        var to = new DateTime(2026, 3, 2, 22, 0, 0, DateTimeKind.Utc);
        var range = $"/api/report/profit?from={Instant(from)}&to={Instant(to)}";
        var cairo = await OkAsync<ProfitReportDto>(await c.GetAsync(range));
        Assert.Equal(90m, cairo.Current.Expenses);
        Assert.Equal(-90m, cairo.Current.NetProfit);

        // The branch moves to UTC: read in its zone that range is 1 March only. All branches still use the main zone.
        await PosTestData.SetStoreTimeZoneAsync(c, store, "UTC");
        Assert.Equal(0m, (await OkAsync<ProfitReportDto>(await c.GetAsync($"{range}&storeId={store}"))).Current.Expenses);
        Assert.Equal(90m, (await OkAsync<ProfitReportDto>(await c.GetAsync(range))).Current.Expenses);

        // A zone the browser names changes nothing any more: the server decides.
        await PosTestData.SetMainTimeZoneAsync(c, "UTC");
        Assert.Equal(0m, (await OkAsync<ProfitReportDto>(await c.GetAsync($"{range}&timeZone=Africa/Cairo"))).Current.Expenses);
    }

    [Fact]
    public async Task RecurringExpenses_ComeDueOnTheirBranchsDay_OrTheMainZonesDay()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var store = await PosTestData.MainStoreIdAsync(c);
        // Kiritimati (UTC+14) is always a calendar day ahead of Pago Pago (UTC−11).
        await PosTestData.SetStoreTimeZoneAsync(c, store, "Pacific/Kiritimati");
        await PosTestData.SetMainTimeZoneAsync(c, "Pacific/Pago_Pago");
        var aheadToday = TimeZones.Today("Pacific/Kiritimati");

        async Task<RecurringExpenseDto> CreateAsync(string category, Guid? storeId) => await OkAsync<RecurringExpenseDto>(
            await c.PostAsJsonAsync("/api/expenses/recurring", new SaveRecurringExpenseRequest
            {
                Category = category, Amount = 10, Frequency = "weekly", StartDate = aheadToday, StoreId = storeId
            }));
        var branch = await CreateAsync("نظافة الفرع", store);
        var business = await CreateAsync("Hosting", null);

        // The branch's starts today there; the business-wide one doesn't start until tomorrow in the main zone.
        var expenses = (await ListAsync(c)).Items;
        Assert.Equal([(aheadToday, "نظافة الفرع")], expenses.Select(e => (e.Date, e.Category)));
        var list = (await OkAsync<PagedResult<RecurringExpenseDto>>(await c.GetAsync("/api/expenses/recurring"))).Items;
        Assert.Equal(aheadToday.AddDays(7), list.Single(r => r.Id == branch.Id).NextDueDate);
        Assert.Equal(aheadToday, list.Single(r => r.Id == business.Id).NextDueDate);
    }

    [Fact]
    public async Task MovingARecurringExpenseOntoADateItAlreadyHas_IsACoded400_AndHugeAmountsAreRefused()
    {
        var (c, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var start = Today.AddDays(-7);
        var rent = await OkAsync<RecurringExpenseDto>(await c.PostAsJsonAsync("/api/expenses/recurring", new SaveRecurringExpenseRequest
        { Category = "إيجار", Amount = 500, Frequency = "weekly", StartDate = start }));
        var created = (await ListAsync(c)).Items.Where(e => e.RecurringExpenseId == rent.Id).ToList();
        var older = created.Single(e => e.Date == start);

        var taken = await ErrorAsync(await c.PutAsJsonAsync($"/api/expenses/{older.Id}",
            new SaveExpenseRequest { Date = Today, Amount = 500, Category = "إيجار" }), HttpStatusCode.BadRequest);
        Assert.Equal(ErrorCodes.Expense.RecurringDateTaken, taken.Code);
        // Another free date is fine.
        await OkAsync<ExpenseDto>(await c.PutAsJsonAsync($"/api/expenses/{older.Id}",
            new SaveExpenseRequest { Date = start.AddDays(1), Amount = 500, Category = "إيجار" }));

        Assert.Equal(ErrorCodes.Validation.LessThanOrEqual, (await ErrorAsync(await c.PostAsJsonAsync("/api/expenses",
            new SaveExpenseRequest { Date = Today, Amount = 99_999_999_999_999_999m, Category = "x" }), HttpStatusCode.BadRequest)).Code);
    }
}
