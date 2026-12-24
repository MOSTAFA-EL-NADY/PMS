using PMS.Application.Common.Pagination;

namespace PMS.Application.Features.Reporting.GetInventoryValuationBulk;

public class GetInventoryValuationBulkQueryValidator : CursorQueryValidator<GetInventoryValuationBulkQuery>
{
    public GetInventoryValuationBulkQueryValidator() : base(Paging.MaxStockExportSize) { }
}
