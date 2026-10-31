using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Returns.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Returns.GetReturn;

public class GetReturnQueryHandler : IRequestHandler<GetReturnQuery, ReturnDto?>
{
    private readonly IGenericRepository<SalesReturn> _returns;

    public GetReturnQueryHandler(IGenericRepository<SalesReturn> returns) => _returns = returns;

    public Task<ReturnDto?> Handle(GetReturnQuery request, CancellationToken ct)
        => _returns.Query().FindDtoAsync(request.Id, ct);
}
