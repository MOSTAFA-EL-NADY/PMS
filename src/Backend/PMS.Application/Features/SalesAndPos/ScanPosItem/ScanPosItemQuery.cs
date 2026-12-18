using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.ScanPosItem;

/// <summary>Exact lookup by barcode or SKU (what a scanner or a typed code produces).</summary>
[RequiresPermission(Permissions.Pos.Sell)]
public record ScanPosItemQuery(Guid StoreId, string Code) : IRequest<PosItemDto>;
