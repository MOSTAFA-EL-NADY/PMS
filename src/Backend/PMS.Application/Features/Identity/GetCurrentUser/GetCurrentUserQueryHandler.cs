using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Subscriptions;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.GetCurrentUser;

public class GetCurrentUserQueryHandler : IRequestHandler<GetCurrentUserQuery, UserDto?>
{
    private readonly IGenericRepository<User> _users;
    private readonly ICurrentSubscriptionStatus _subscription;

    public GetCurrentUserQueryHandler(IGenericRepository<User> users, ICurrentSubscriptionStatus subscription)
    {
        _users = users; _subscription = subscription;
    }

    public async Task<UserDto?> Handle(GetCurrentUserQuery request, CancellationToken ct)
    {
        var user = await _users.Query()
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
        if (user is not null) user.Subscription = await _subscription.GetAsync(ct);
        return user;
    }
}
