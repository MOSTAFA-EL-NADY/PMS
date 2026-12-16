namespace PMS.SharedKernel.Dtos;

// ---- Promotions (Pricing screen) ----

/// <summary>
/// Create or edit a promotion. <c>Type</c>: <c>percentage</c> | <c>fixed</c> | <c>buyXGetY</c>;
/// <c>Scope</c>: <c>all</c> | <c>categories</c> | <c>products</c>. Times are UTC instants (the browser
/// sends its local midnight as UTC); <c>EndsAt</c> is exclusive and optional.
/// </summary>
public class SavePromotionRequest
{
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    /// <summary>Percent (percentage) or money off each unit (fixed); ignored for buyXGetY.</summary>
    public decimal Value { get; set; }
    public int BuyQuantity { get; set; }
    public int GetQuantity { get; set; }
    public string Scope { get; set; } = string.Empty;
    public List<Guid> CategoryIds { get; set; } = new();
    public List<Guid> ProductIds { get; set; } = new();
    public DateTime StartsAt { get; set; }
    public DateTime? EndsAt { get; set; }
    public bool IsActive { get; set; } = true;
}

public class SetPromotionActiveRequest
{
    public bool IsActive { get; set; }
}

/// <summary>A promotion on the Pricing screen. Type, scope and <c>Status</c> (<c>active</c> | <c>scheduled</c> |
/// <c>expired</c> | <c>inactive</c>) are codes; the name is data.</summary>
public class PromotionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public int BuyQuantity { get; set; }
    public int GetQuantity { get; set; }
    public string Scope { get; set; } = string.Empty;
    public List<PromotionTargetDto> Categories { get; set; } = new();
    public List<PromotionTargetDto> Products { get; set; } = new();
    public DateTime StartsAt { get; set; }
    public DateTime? EndsAt { get; set; }
    public bool IsActive { get; set; }
    public string Status { get; set; } = string.Empty;
    /// <summary>Sales (not voided) the promotion took something off.</summary>
    public int TimesUsed { get; set; }
}

public class PromotionTargetDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

/// <summary>Counts per status for the Pricing screen's KPI row.</summary>
public class PromotionTotalsDto
{
    public int Active { get; set; }
    public int Scheduled { get; set; }
    public int Expired { get; set; }
    public int Inactive { get; set; }
}

/// <summary>
/// A promotion the POS can apply — switched on and not yet over (scheduled ones included, so an
/// offline till starts them on time). The till checks the dates itself at sale time.
/// </summary>
public class PosPromotionDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public decimal Value { get; set; }
    public int BuyQuantity { get; set; }
    public int GetQuantity { get; set; }
    public string Scope { get; set; } = string.Empty;
    public List<Guid> CategoryIds { get; set; } = new();
    public List<Guid> ProductIds { get; set; } = new();
    public DateTime StartsAt { get; set; }
    public DateTime? EndsAt { get; set; }
}

// ---- Discounts on a sale ----

/// <summary>A cashier-typed discount. <c>Kind</c>: <c>percent</c> | <c>amount</c> (money off the line or the sale).</summary>
public class ManualDiscountRequest
{
    public string Kind { get; set; } = string.Empty;
    public decimal Value { get; set; }
    /// <summary>Optional, any language.</summary>
    public string? Reason { get; set; }
}

/// <summary>
/// A discount on a recorded sale. <c>Source</c>: <c>promotion</c> | <c>line</c> | <c>order</c>; <c>Kind</c>
/// (<c>percent</c> | <c>amount</c>) and <c>Value</c> only for manual ones. <c>LineId</c> is null for the order discount.
/// </summary>
public class SaleDiscountDto
{
    public Guid? LineId { get; set; }
    public string Source { get; set; } = string.Empty;
    public Guid? PromotionId { get; set; }
    public string? Name { get; set; }
    public string? Kind { get; set; }
    public decimal? Value { get; set; }
    public decimal Amount { get; set; }
    public string? Reason { get; set; }
}

/// <summary>A line-level discount as an offline till charged it (it is recorded, not recomputed).</summary>
public class OfflineLineDiscountRequest
{
    /// <summary><c>promotion</c> or <c>line</c>.</summary>
    public string Source { get; set; } = string.Empty;
    public Guid? PromotionId { get; set; }
    public string? Name { get; set; }
    public string? Kind { get; set; }
    public decimal? Value { get; set; }
    public decimal Amount { get; set; }
    public string? Reason { get; set; }
}
