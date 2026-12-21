using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Features.Returns.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Returns.GetReturnTotals;

public class GetReturnTotalsQueryHandler : IRequestHandler<GetReturnTotalsQuery, ReturnTotalsDto>
{
    private readonly IGenericRepository<SalesReturn> _returns;
    private readonly ICurrentUserPermissions _permissions;

    public GetReturnTotalsQueryHandler(IGenericRepository<SalesReturn> returns, ICurrentUserPermissions permissions)
    {
        _returns = returns;
        _permissions = permissions;
    }

    public async Task<ReturnTotalsDto> Handle(GetReturnTotalsQuery request, CancellationToken ct)
    {
        var returns = (await _returns.Query().VisibleToAsync(_permissions, ct)).Apply(request.StoreId, request.From, request.To, request.Search);
        return new ReturnTotalsDto
        {
            ReturnCount = await returns.CountAsync(ct),
            ItemCount = await returns.SelectMany(r => r.Lines).SumAsync(l => l.Quantity, ct),
            RefundTotal = await returns.SumAsync(r => r.RefundTotal, ct)
        };
    }
}
