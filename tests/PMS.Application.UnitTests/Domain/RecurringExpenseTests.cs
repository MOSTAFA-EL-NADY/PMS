using PMS.Domain.Entities;
using PMS.Domain.Enums;

namespace PMS.Application.UnitTests.Domain;

/// <summary>Due dates of recurring expenses: frequencies, month ends, end dates, catch-up, pausing.</summary>
public class RecurringExpenseTests
{
    private static DateOnly D(int y, int m, int d) => new(y, m, d);

    private static RecurringExpense Monthly(DateOnly start, DateOnly? end = null) =>
        new() { Category = "Rent", Amount = 1000, Frequency = ExpenseFrequency.Monthly, StartDate = start, EndDate = end };

    [Fact]
    public void Monthly_on_the_31st_falls_on_the_last_day_of_shorter_months_without_drifting()
    {
        var dates = Monthly(D(2026, 1, 31)).DueDatesThrough(D(2026, 5, 31));
        Assert.Equal([D(2026, 1, 31), D(2026, 2, 28), D(2026, 3, 31), D(2026, 4, 30), D(2026, 5, 31)], dates);
    }

    [Theory]
    [InlineData(ExpenseFrequency.Weekly, 2026, 1, 15)]
    [InlineData(ExpenseFrequency.Quarterly, 2026, 4, 1)]
    [InlineData(ExpenseFrequency.Yearly, 2027, 1, 1)]
    public void Second_due_date_follows_the_frequency(ExpenseFrequency frequency, int y, int m, int d)
        => Assert.Equal(D(y, m, d), RecurringExpense.Occurrence(D(2026, 1, frequency == ExpenseFrequency.Weekly ? 8 : 1), frequency, 1));

    [Fact]
    public void Catch_up_skips_dates_already_generated_and_stops_at_the_end_date()
    {
        var rent = Monthly(D(2026, 1, 1), end: D(2026, 4, 15));
        rent.LastGeneratedOn = D(2026, 2, 1);
        Assert.Equal([D(2026, 3, 1), D(2026, 4, 1)], rent.DueDatesThrough(D(2026, 12, 1)));
    }

    [Fact]
    public void Nothing_is_due_before_the_start_or_while_paused()
    {
        Assert.Empty(Monthly(D(2026, 6, 1)).DueDatesThrough(D(2026, 5, 31)));
        var paused = Monthly(D(2026, 1, 1));
        paused.SetActive(false, D(2026, 3, 10));
        Assert.Empty(paused.DueDatesThrough(D(2026, 5, 1)));
        Assert.Null(paused.NextDueDate(D(2026, 5, 1)));
    }

    [Fact]
    public void Resuming_skips_the_dates_that_fell_while_paused()
    {
        var rent = Monthly(D(2026, 1, 1));
        rent.LastGeneratedOn = D(2026, 2, 1);
        rent.SetActive(false, D(2026, 2, 10));
        rent.SetActive(true, D(2026, 5, 10));
        Assert.Equal(D(2026, 5, 9), rent.LastGeneratedOn);
        Assert.Empty(rent.DueDatesThrough(D(2026, 5, 31)));
        Assert.Equal(D(2026, 6, 1), rent.NextDueDate(D(2026, 5, 10)));
    }

    [Fact]
    public void Next_due_date_is_today_or_later_and_null_once_ended()
    {
        var rent = Monthly(D(2026, 1, 1), end: D(2026, 3, 1));
        Assert.Equal(D(2026, 2, 1), rent.NextDueDate(D(2026, 1, 20)));
        rent.LastGeneratedOn = D(2026, 3, 1);
        Assert.Null(rent.NextDueDate(D(2026, 3, 2)));
    }
}
