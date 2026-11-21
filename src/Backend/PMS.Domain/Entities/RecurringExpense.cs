using PMS.Domain.Common;
using PMS.Domain.Enums;

namespace PMS.Domain.Entities;

/// <summary>
/// An expense that repeats (rent every month, cleaning every week). Each due date becomes a real
/// <see cref="Expense"/> — once, tracked by <see cref="LastGeneratedOn"/> — so editing the template
/// only changes future dates. Pausing skips the dates that fall while it is paused.
/// </summary>
public class RecurringExpense : AuditableEntity, ITenantScoped
{
    /// <summary>Safety stop: most occurrences one catch-up creates for one template.</summary>
    public const int MaxOccurrencesPerCatchUp = 1_000;

    public Guid TenantID { get; set; }
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public Guid? StoreId { get; set; }
    public string? Note { get; set; }
    public ExpenseFrequency Frequency { get; set; }
    /// <summary>The first due date; later ones follow from it (a monthly one on the 31st falls on the last day of shorter months).</summary>
    public DateOnly StartDate { get; set; }
    /// <summary>Last date that may be due; null = no end.</summary>
    public DateOnly? EndDate { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>The latest due date already turned into an expense (or skipped while paused).</summary>
    public DateOnly? LastGeneratedOn { get; set; }

    public Store? Store { get; set; }

    /// <summary>The n-th due date (0 = <see cref="StartDate"/>), always counted from the start so month ends don't drift.</summary>
    public static DateOnly Occurrence(DateOnly start, ExpenseFrequency frequency, int n) => frequency switch
    {
        ExpenseFrequency.Weekly => start.AddDays(7 * n),
        ExpenseFrequency.Monthly => start.AddMonths(n),
        ExpenseFrequency.Quarterly => start.AddMonths(3 * n),
        ExpenseFrequency.Yearly => start.AddYears(n),
        _ => throw new ArgumentOutOfRangeException(nameof(frequency), frequency, "Unknown expense frequency.")
    };

    /// <summary>Due dates not yet turned into expenses, up to <paramref name="today"/> (none while paused).</summary>
    public IReadOnlyList<DateOnly> DueDatesThrough(DateOnly today)
    {
        var dates = new List<DateOnly>();
        if (!IsActive) return dates;
        var limit = EndDate is { } end && end < today ? end : today;
        for (var n = 0; dates.Count < MaxOccurrencesPerCatchUp; n++)
        {
            var date = Occurrence(StartDate, Frequency, n);
            if (date > limit) break;
            if (LastGeneratedOn is null || date > LastGeneratedOn) dates.Add(date);
        }
        return dates;
    }

    /// <summary>The next date that will become an expense, or null when it has ended or is paused.</summary>
    public DateOnly? NextDueDate(DateOnly today)
    {
        if (!IsActive) return null;
        for (var n = 0; n <= MaxOccurrencesPerCatchUp * 10; n++)
        {
            var date = Occurrence(StartDate, Frequency, n);
            if (EndDate is { } end && date > end) return null;
            if ((LastGeneratedOn is null || date > LastGeneratedOn) && date >= today) return date;
        }
        return null;
    }

    /// <summary>
    /// Pauses or resumes. Resuming skips the dates that fell while paused (they are marked as
    /// handled) — a paused rent is not charged retroactively.
    /// </summary>
    public void SetActive(bool active, DateOnly today)
    {
        if (active && !IsActive)
        {
            var yesterday = today.AddDays(-1);
            if (LastGeneratedOn is null || LastGeneratedOn < yesterday) LastGeneratedOn = yesterday;
        }
        IsActive = active;
    }
}
