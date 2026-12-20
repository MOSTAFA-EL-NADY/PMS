using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.GetCurrentUser;

public class GetCurrentUserQueryHandler : IRequestHandler<GetCurrentUserQuery, UserDto?>
{
    private readonly IGenericRepository<User> _users;

    public GetCurrentUserQueryHandler(IGenericRepository<User> users) => _users = users;

    public async Task<UserDto?> Handle(GetCurrentUserQuery request, CancellationToken ct)
    {
        return await _users.Query()
            .Where(u => u.Id == request.UserId)
            .Select(u => new UserDto
            {
                Id = u.Id,
                Username = u.Username,
                Email = u.Email,
                Role = u.Role!.Code,
                Permissions = u.Role!.Permissions.Select(p => p.PermissionKey).OrderBy(k => k).ToList(),
                MustChangePassword = u.MustChangePassword,
                TenantId = u.TenantID,
                TenantName = u.Tenant!.Name,
                StoreId = u.StoreId,
                PreferredLanguage = u.PreferredLanguage,
                CurrencyCode = u.Tenant!.CurrencyCode,
                TimeZone = u.Tenant!.TimeZone
            })
            .FirstOrDefaultAsync(ct);
    }
}
