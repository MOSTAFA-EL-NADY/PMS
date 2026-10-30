using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;

namespace PMS.Application.Features.Identity.UpdateMyPreferences;

public class UpdateMyPreferencesCommandHandler : IRequestHandler<UpdateMyPreferencesCommand, bool>
{
    private readonly IGenericRepository<User> _users;
    private readonly IUnitOfWork _uow;

    public UpdateMyPreferencesCommandHandler(IGenericRepository<User> users, IUnitOfWork uow)
    {
        _users = users;
        _uow = uow;
    }

    public async Task<bool> Handle(UpdateMyPreferencesCommand request, CancellationToken ct)
    {
        var user = await _users.QueryTracked().FirstOrDefaultAsync(u => u.Id == request.UserId, ct);
        if (user is null) return false;

        user.PreferredLanguage = request.Request.PreferredLanguage.Trim().ToLowerInvariant();

        _users.Update(user);
        await _uow.SaveChangesAsync(ct);
        return true;
    }
}
