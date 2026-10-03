using PMS.Domain.Common;
using PMS.Domain.Enums;

namespace PMS.Domain.Entities;

/// <summary>
/// Header of a POS sale. The Guid id may be generated on the device (offline sales sync without
/// remapping). Payment method lives on <see cref="Payment"/> only — an order can be split-tendered.
/// </summary>
public class SalesOrder : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid StoreId { get; set; }
    public Guid CashierUserId { get; set; }
    /// <summary>Optional customer; no FK until the CRM module adds the Customers table.</summary>
    public Guid? CustomerId { get; set; }
    public DateTime TransactionDateTime { get; set; }
    public decimal SubTotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal TaxTotal { get; set; }
    public decimal TotalAmount { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.Completed;

    public Store? Store { get; set; }
    public User? Cashier { get; set; }
    public ICollection<SalesOrderLine> Lines { get; set; } = new List<SalesOrderLine>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
}
