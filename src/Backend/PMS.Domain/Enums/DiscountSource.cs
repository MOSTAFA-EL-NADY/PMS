namespace PMS.Domain.Enums;

/// <summary>Where a discount on a sale came from. Code: <c>promotion</c>, <c>line</c>, <c>order</c>.</summary>
public enum DiscountSource
{
    /// <summary>An automatic promotion (one row per line it touched).</summary>
    Promotion,
    /// <summary>Typed by the cashier on one line; replaces any promotion on it.</summary>
    ManualLine,
    /// <summary>Typed by the cashier on the whole sale; shared across the lines.</summary>
    ManualOrder
}
