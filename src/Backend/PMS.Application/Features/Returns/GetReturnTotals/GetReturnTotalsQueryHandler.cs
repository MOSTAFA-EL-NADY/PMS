using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Returns.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Returns.GetReturnTotals;

public class GetReturnTotalsQueryHandler : IRequestHandler<GetReturnTotalsQuery, ReturnTotalsDto>
{
    private readonly IGenericRepository<SalesReturn> _returns;

    public GetReturnTotalsQueryHandler(IGenericRepository<SalesReturn> returns) => _returns = returns;

    public async Task<ReturnTotalsDto> Handle(GetReturnTotalsQuery request, CancellationToken ct)
    {
        var returns = _returns.Query().Apply(request.StoreId, request.From, request.To, request.Search);
        return new ReturnTotalsDto
        {
            ReturnCount = await returns.CountAsync(ct),
            ItemCount = await returns.SelectMany(r => r.Lines).SumAsync(l => l.Quantity, ct),
            RefundTotal = await returns.SumAsync(r => r.RefundTotal, ct)
        };
    }
}
