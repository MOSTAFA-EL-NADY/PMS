using PMS.Domain.Common;
using PMS.Domain.Enums;

namespace PMS.Domain.Entities;

public class StockTransfer : AuditableEntity, ITenantScoped
{
    public Guid TenantID { get; set; }
    public Guid SourceStoreId { get; set; }
    public Guid DestinationStoreId { get; set; }
    public DateTime TransferDate { get; set; }
    public TransferStatus Status { get; set; } = TransferStatus.Completed;
    public string? Notes { get; set; }

    public Store? SourceStore { get; set; }
    public Store? DestinationStore { get; set; }
    public ICollection<StockTransferLine> Lines { get; set; } = new List<StockTransferLine>();
}
