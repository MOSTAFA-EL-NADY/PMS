using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Users.Common;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Platform;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Security;

namespace PMS.Admin.Application.Features.Users.SetTenantUserActive;

public sealed class SetTenantUserActiveCommandHandler : IRequestHandler<SetTenantUserActiveCommand, TenantUserDto>
{
    private readonly IGenericRepository<User> _users;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _admin;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<SetTenantUserActiveCommandHandler> _logger;

    public SetTenantUserActiveCommandHandler(IGenericRepository<User> users, IGenericRepository<PlatformAuditEntry> audit,
        ICurrentAdmin admin, IUnitOfWork uow, ILogger<SetTenantUserActiveCommandHandler> logger)
    {
        _users = users; _audit = audit; _admin = admin; _uow = uow; _logger = logger;
    }

    public async Task<TenantUserDto> Handle(SetTenantUserActiveCommand request, CancellationToken ct)
    {
        var user = await _users.QueryTracked().FindTrackedAsync(request.TenantId, request.UserId, ct);
        if (user.IsActive == request.IsActive)
            return await _users.Query().RowAsync(request.TenantId, user.Id, ct);

        // The same rule as the shop's own Users screen: an Admin stays while they are the last one on.
        if (!request.IsActive && user.Role!.Code == RoleCodes.Admin
            && !await _users.Query().AcrossTenants().AnyAsync(u => u.TenantID == request.TenantId && u.Id != user.Id
                                                                   && u.IsActive && u.Role!.Code == RoleCodes.Admin, ct))
            throw new BusinessRuleException(ErrorCodes.User.LastAdmin, "The organization needs at least one active Admin.");

        user.IsActive = request.IsActive;
        await _audit.AddAsync(PlatformAudit.Entry(request.IsActive ? PlatformAuditActions.UserEnabled : PlatformAuditActions.UserDisabled,
            _admin, request.TenantId, user.Id), ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} {Action} user {UserId} of tenant {TenantId}",
            _admin.AdminId, request.IsActive ? "enabled" : "disabled", user.Id, request.TenantId);
        return await _users.Query().RowAsync(request.TenantId, user.Id, ct);
    }
}
