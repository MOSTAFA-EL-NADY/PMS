using PMS.Domain.Common;

namespace PMS.Domain.Entities;

/// <summary>
/// A running cost of the business (rent, salaries, utilities…) on a calendar day. Not stock
/// purchases — those reach profit as cost of goods sold. Entered by hand, or created from a
/// <see cref="RecurringExpense"/> on each due date (then <see cref="RecurringExpenseId"/> is set);
/// either way it is an ordinary expense that can be edited or deleted.
/// </summary>
public class Expense : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    /// <summary>User text, any language (e.g. "Rent", "إيجار").</summary>
    public string Category { get; set; } = string.Empty;
    /// <summary>The store it belongs to; null = the whole business (all stores).</summary>
    public Guid? StoreId { get; set; }
    public string? Note { get; set; }
    /// <summary>The recurring expense that created it, if any.</summary>
    public Guid? RecurringExpenseId { get; set; }

    public Store? Store { get; set; }
    public RecurringExpense? RecurringExpense { get; set; }
}
