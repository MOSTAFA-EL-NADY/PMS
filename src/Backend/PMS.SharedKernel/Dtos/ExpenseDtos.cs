namespace PMS.SharedKernel.Dtos;

// Expenses: running costs of the business (not stock purchases). Category and note are user text
// in any language; frequency is a code (`weekly` / `monthly` / `quarterly` / `yearly`).

public class ExpenseDto
{
    public Guid Id { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public string Category { get; set; } = string.Empty;
    /// <summary>Null = the whole business (all stores).</summary>
    public Guid? StoreId { get; set; }
    public string? Store { get; set; }
    public string? Note { get; set; }
    /// <summary>Set when a recurring expense created it.</summary>
    public Guid? RecurringExpenseId { get; set; }
}

public class SaveExpenseRequest
{
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public string Category { get; set; } = string.Empty;
    public Guid? StoreId { get; set; }
    public string? Note { get; set; }
}

public class ExpenseTotalsDto
{
    public int Count { get; set; }
    public decimal Amount { get; set; }
}

public class RecurringExpenseDto
{
    public Guid Id { get; set; }
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public Guid? StoreId { get; set; }
    public string? Store { get; set; }
    public string? Note { get; set; }
    public string Frequency { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool IsActive { get; set; }
    /// <summary>The next date that will become an expense; null when ended or paused.</summary>
    public DateOnly? NextDueDate { get; set; }
}

public class SaveRecurringExpenseRequest
{
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public Guid? StoreId { get; set; }
    public string? Note { get; set; }
    public string Frequency { get; set; } = string.Empty;
    public DateOnly StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
}

public class SetRecurringExpenseActiveRequest
{
    public bool IsActive { get; set; }
}

// ---- profit & loss ----

public class ExpenseCategoryTotalDto
{
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
}

/// <summary>Net sales − cost of goods = gross profit; − expenses = net profit. Margins are % of net sales (null without sales).</summary>
public class ProfitTotalsDto
{
    /// <summary>Discounts given on the period's sales (already off net sales).</summary>
    public decimal Discounts { get; set; }
    public decimal NetSales { get; set; }
    public decimal CostOfGoods { get; set; }
    public decimal GrossProfit { get; set; }
    public decimal? GrossMarginPercent { get; set; }
    public decimal Expenses { get; set; }
    /// <summary>Biggest first.</summary>
    public List<ExpenseCategoryTotalDto> ExpensesByCategory { get; set; } = new();
    public decimal NetProfit { get; set; }
    public decimal? NetMarginPercent { get; set; }
}

/// <summary>Percent change from the previous period of the same length; null when that period had none.</summary>
public class ProfitChangesDto
{
    public decimal? NetSales { get; set; }
    public decimal? GrossProfit { get; set; }
    public decimal? Expenses { get; set; }
    public decimal? NetProfit { get; set; }
}

public class ProfitReportDto
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    public ProfitTotalsDto Current { get; set; } = new();
    public ProfitTotalsDto Previous { get; set; } = new();
    /// <summary>Current against previous; null where the previous period had none.</summary>
    public ProfitChangesDto Changes { get; set; } = new();
    public bool HasEstimatedCost { get; set; }
    /// <summary>A store is selected: only its own expenses count; business-wide ones are left out.</summary>
    public bool StoreExpensesOnly { get; set; }
}
