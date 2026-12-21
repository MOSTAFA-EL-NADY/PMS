namespace PMS.SharedKernel.Dtos;

// ---- Create ----

/// <summary>
/// Items handed back against a sale. The server works out the refund — the client never sends
/// amounts. <see cref="Reason"/> (`wrongSize`…), line <c>Condition</c> (`good`…) and
/// <see cref="RefundMethod"/> (`cash`/`card`/`wallet`) are codes. Retrying with the same
/// <see cref="Id"/> returns the original return.
/// </summary>
public class CreateReturnRequest
{
    public Guid? Id { get; set; }
    public Guid OrderId { get; set; }
    /// <summary>Where the items come back (and where restocked items go).</summary>
    public Guid StoreId { get; set; }
    public string Reason { get; set; } = string.Empty;
    /// <summary>Optional note. User text, any language.</summary>
    public string? Note { get; set; }
    public string RefundMethod { get; set; } = string.Empty;
    public List<CreateReturnLineRequest> Lines { get; set; } = new();
}

public class CreateReturnLineRequest
{
    /// <summary>The sale line (<c>SalesOrderLineDto.Id</c>) the units come from.</summary>
    public Guid OrderLineId { get; set; }
    public int Quantity { get; set; }
    public string Condition { get; set; } = string.Empty;
    /// <summary>Put the units back into stock (false for damaged goods).</summary>
    public bool Restock { get; set; }
}

// ---- Read ----

/// <summary>One return with its lines — for the detail view and the printed return slip.</summary>
public class ReturnDto
{
    public Guid Id { get; set; }
    /// <summary>Return number, sequential per store ("1", "2"…).</summary>
    public string Number { get; set; } = string.Empty;
    public Guid OrderId { get; set; }
    /// <summary>Receipt number of the original sale.</summary>
    public string OrderNumber { get; set; } = string.Empty;
    /// <summary>Store of the original sale.</summary>
    public string OrderStore { get; set; } = string.Empty;
    /// <summary>The original sale's branch: its time is shown in that branch's time zone.</summary>
    public Guid OrderStoreId { get; set; }
    public DateTime OrderDateTime { get; set; }
    public Guid StoreId { get; set; }
    public string Store { get; set; } = string.Empty;
    /// <summary>The returning branch's address (data), printed when Settings → Receipts asks for it.</summary>
    public string? StoreAddress { get; set; }
    public string User { get; set; } = string.Empty;
    public DateTime ReturnDateTime { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string RefundMethod { get; set; } = string.Empty;
    public decimal RefundTotal { get; set; }
    /// <summary>Loyalty points this return took back from the sale's customer (0 or more).</summary>
    public int PointsReversed { get; set; }
    /// <summary>Spent points given back, because part of the sale was paid in points.</summary>
    public int PointsRefunded { get; set; }
    /// <summary>What those points are worth.</summary>
    public decimal PointsRefundValue { get; set; }
    /// <summary>Taken off what the customer still owed on a sale paid in part, instead of paid back.</summary>
    public decimal CreditedToBalance { get; set; }
    /// <summary>Money handed back: RefundTotal − PointsRefundValue − CreditedToBalance.</summary>
    public decimal CashRefund { get; set; }
    public List<ReturnLineDto> Lines { get; set; } = new();
}

public class ReturnLineDto
{
    public Guid OrderLineId { get; set; }
    public Guid VariantId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal RefundAmount { get; set; }
    public string Condition { get; set; } = string.Empty;
    public bool Restock { get; set; }
}

/// <summary>One row of the returns list.</summary>
public class ReturnSummaryDto
{
    public Guid Id { get; set; }
    public string Number { get; set; } = string.Empty;
    public Guid OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public Guid StoreId { get; set; }
    public string Store { get; set; } = string.Empty;
    public string User { get; set; } = string.Empty;
    public DateTime ReturnDateTime { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string RefundMethod { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public decimal RefundTotal { get; set; }
}

/// <summary>Totals over the returns matching the list filters — the screen's KPI cards.</summary>
public class ReturnTotalsDto
{
    public int ReturnCount { get; set; }
    public int ItemCount { get; set; }
    public decimal RefundTotal { get; set; }
}
