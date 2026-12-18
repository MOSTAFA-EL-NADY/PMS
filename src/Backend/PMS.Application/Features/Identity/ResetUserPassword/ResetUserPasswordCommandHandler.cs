using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Security;
using PMS.Application.Features.Identity.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Identity.ResetUserPassword;

public class ResetUserPasswordCommandHandler : IRequestHandler<ResetUserPasswordCommand, UserSummaryDto>
{
    private readonly IGenericRepository<User> _users;
    private readonly ICurrentUserPermissions _actor;
    private readonly IPasswordHasher _hasher;
    private readonly IUnitOfWork _uow;

    public ResetUserPasswordCommandHandler(
        IGenericRepository<User> users, ICurrentUserPermissions actor, IPasswordHasher hasher, IUnitOfWork uow)
    {
        _users = users; _actor = actor; _hasher = hasher; _uow = uow;
    }

    public async Task<UserSummaryDto> Handle(ResetUserPasswordCommand request, CancellationToken ct)
    {
        var actor = await _actor.GetAccessAsync(ct);
        var user = await _users.QueryTracked().Include(u => u.Role).FirstOrDefaultAsync(u => u.Id == request.Id, ct)
                   ?? throw new NotFoundException(ErrorCodes.User.NotFound, "User not found.");
        UserAccounts.EnsureMayManage(actor, user.Role!.Code);

        user.PasswordHash = _hasher.Hash(request.Request.Password);
        user.MustChangePassword = true;
        user.SessionVersion++;
        await _uow.SaveChangesAsync(ct);
        return await _users.Query().SummaryAsync(user.Id, actor.RoleCode, ct);
    }
}
