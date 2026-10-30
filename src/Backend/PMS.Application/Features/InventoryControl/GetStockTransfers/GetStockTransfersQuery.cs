using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.GetStockTransfers;

/// <summary>Transfer history, newest first. <paramref name="StoreId"/> matches source OR destination.</summary>
public record GetStockTransfersQuery(Guid? StoreId, int Page, int PageSize)
    : IRequest<PagedResult<StockTransferDto>>, IPagedQuery;
