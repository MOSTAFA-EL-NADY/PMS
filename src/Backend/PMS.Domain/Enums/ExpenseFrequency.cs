namespace PMS.Domain.Enums;

/// <summary>How often a recurring expense falls due. Sent to the UI as a lowercase code (`expenses.frequency.*`).</summary>
public enum ExpenseFrequency
{
    Weekly = 0,
    Monthly = 1,
    Quarterly = 2,
    Yearly = 3
}
