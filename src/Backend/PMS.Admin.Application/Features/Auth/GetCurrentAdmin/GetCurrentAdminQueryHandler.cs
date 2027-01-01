using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Auth.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;

namespace PMS.Admin.Application.Features.Auth.GetCurrentAdmin;

public sealed class GetCurrentAdminQueryHandler : IRequestHandler<GetCurrentAdminQuery, AdminProfileDto>
{
    private readonly IGenericRepository<PlatformAdmin> _admins;
    private readonly ICurrentAdmin _current;

    public GetCurrentAdminQueryHandler(IGenericRepository<PlatformAdmin> admins, ICurrentAdmin current)
    {
        _admins = admins; _current = current;
    }

    public async Task<AdminProfileDto> Handle(GetCurrentAdminQuery request, CancellationToken ct)
        => await _admins.Query()
               .Where(a => a.Id == _current.AdminId)
               .Select(a => new AdminProfileDto(a.Id, a.Email, a.Name, a.LastLoginAt))
               .FirstOrDefaultAsync(ct)
           ?? throw new UnauthorizedException(ErrorCodes.Auth.InvalidToken, "The platform admin no longer exists.");
}
