using PMS.Domain.Common;
using PMS.Domain.Enums;

namespace PMS.Domain.Entities;

/// <summary>
/// One discount applied to a sale — the record behind <see cref="SalesOrderLine.LineDiscount"/> and
/// <see cref="SalesOrder.DiscountTotal"/>, which are rolled up from these rows. Promotion and manual
/// line discounts point at their line; a manual order discount has no line (its share of each line is
/// part of that line's <c>LineDiscount</c>). Name, kind and value are snapshots.
/// </summary>
public class SalesOrderDiscount : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid OrderId { get; set; }
    public Guid? LineId { get; set; }
    public DiscountSource Source { get; set; }
    /// <summary>The promotion applied (null for manual discounts, or a promotion this server doesn't know).</summary>
    public Guid? PromotionId { get; set; }
    /// <summary>Promotion name at sale time.</summary>
    public string? Name { get; set; }
    /// <summary>For manual discounts: percent or amount, and the value the cashier typed.</summary>
    public DiscountKind? Kind { get; set; }
    public decimal? Value { get; set; }
    /// <summary>Money taken off (tax-exclusive).</summary>
    public decimal Amount { get; set; }
    /// <summary>Why the cashier gave it. User text, any language.</summary>
    public string? Reason { get; set; }

    public SalesOrder? Order { get; set; }
    public SalesOrderLine? Line { get; set; }
    public Promotion? Promotion { get; set; }
}
