using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.InventoryControl.GetStockTransfers;

/// <summary>Transfer history, newest first. <paramref name="StoreId"/> matches source OR destination.</summary>
[RequiresPermission(Permissions.Inventory.View)]
public record GetStockTransfersQuery(Guid? StoreId, int Page, int PageSize)
    : IRequest<PagedResult<StockTransferDto>>, IPagedQuery;
