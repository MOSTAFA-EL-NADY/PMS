using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Features.Returns.Common;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Returns.GetReturn;

public class GetReturnQueryHandler : IRequestHandler<GetReturnQuery, ReturnDto?>
{
    private readonly IGenericRepository<SalesReturn> _returns;
    private readonly ICurrentUserPermissions _permissions;

    public GetReturnQueryHandler(IGenericRepository<SalesReturn> returns, ICurrentUserPermissions permissions)
    {
        _returns = returns;
        _permissions = permissions;
    }

    /// <summary>Someone else's return reads as not found to a user who sees only their own (404).</summary>
    public async Task<ReturnDto?> Handle(GetReturnQuery request, CancellationToken ct)
        => await (await _returns.Query().VisibleToAsync(_permissions, ct)).FindDtoAsync(request.Id, ct);
}
