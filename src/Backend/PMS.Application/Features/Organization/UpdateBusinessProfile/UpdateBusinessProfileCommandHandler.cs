using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Organization.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.UpdateBusinessProfile;

public class UpdateBusinessProfileCommandHandler : IRequestHandler<UpdateBusinessProfileCommand, GeneralSettingsDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly ITenantContext _tenant;
    private readonly IUnitOfWork _uow;

    public UpdateBusinessProfileCommandHandler(IGenericRepository<Tenant> tenants, ITenantContext tenant, IUnitOfWork uow)
    {
        _tenants = tenants; _tenant = tenant; _uow = uow;
    }

    public async Task<GeneralSettingsDto> Handle(UpdateBusinessProfileCommand command, CancellationToken ct)
    {
        var tenantId = _tenant.TenantId;
        var tenant = await _tenants.QueryTracked().FirstOrDefaultAsync(t => t.Id == tenantId, ct)
            ?? throw new NotFoundException(ErrorCodes.Common.Unexpected, "Tenant not found.");
        tenant.Name = command.Request.BusinessName.Trim();
        var phone = command.Request.ContactPhone?.Trim();
        tenant.ContactPhone = string.IsNullOrEmpty(phone) ? null : phone;
        await _uow.SaveChangesAsync(ct);
        return GeneralSettingsProjection.From(tenant);
    }
}
