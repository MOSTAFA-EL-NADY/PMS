using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Features.Returns.Common;
using PMS.Application.Features.SalesAndPos.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Returns.GetReturns;

public class GetReturnsQueryHandler : IRequestHandler<GetReturnsQuery, PagedResult<ReturnSummaryDto>>
{
    private readonly IGenericRepository<SalesReturn> _returns;
    private readonly IPaginator _paginator;
    private readonly ICurrentUserPermissions _permissions;

    public GetReturnsQueryHandler(IGenericRepository<SalesReturn> returns, IPaginator paginator, ICurrentUserPermissions permissions)
    {
        _returns = returns;
        _paginator = paginator;
        _permissions = permissions;
    }

    public async Task<PagedResult<ReturnSummaryDto>> Handle(GetReturnsQuery request, CancellationToken ct)
    {
        var rows = (await _returns.Query().VisibleToAsync(_permissions, ct))
            .Apply(request.StoreId, request.From, request.To, request.Search)
            .OrderByDescending(r => r.ReturnDateTime)
            .Select(r => new
            {
                r.Id,
                r.ReturnNumber,
                r.OriginalOrderId,
                OrderNumber = r.OriginalOrder!.ReceiptNumber,
                r.StoreId,
                Store = r.Store!.Name,
                User = r.User!.Username,
                r.ReturnDateTime,
                r.Reason,
                r.RefundMethod,
                ItemCount = r.Lines.Sum(l => l.Quantity),
                r.RefundTotal
            });

        return await _paginator.PaginateAsync(rows, request,
            async (page, token) => (await page.ToListAsync(token)).Select(r => new ReturnSummaryDto
        {
            Id = r.Id,
            Number = r.ReturnNumber.ToString(CultureInfo.InvariantCulture),
            OrderId = r.OriginalOrderId,
            OrderNumber = r.OrderNumber.ToString(CultureInfo.InvariantCulture),
            StoreId = r.StoreId,
            Store = r.Store,
            User = r.User,
            ReturnDateTime = r.ReturnDateTime,
            Reason = ReturnCodes.ToCode(r.Reason),
            RefundMethod = PaymentMethodCodes.ToCode(r.RefundMethod),
            ItemCount = r.ItemCount,
            RefundTotal = r.RefundTotal
        }).ToList(), ct);
    }
}
