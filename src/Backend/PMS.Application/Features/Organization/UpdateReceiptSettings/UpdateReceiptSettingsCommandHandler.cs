using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Application.Features.Organization.Common;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.UpdateReceiptSettings;

public class UpdateReceiptSettingsCommandHandler : IRequestHandler<UpdateReceiptSettingsCommand, ReceiptSettingsDto>
{
    private readonly IGenericRepository<ReceiptSettings> _settings;
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly ITenantContext _tenant;
    private readonly IUnitOfWork _uow;

    public UpdateReceiptSettingsCommandHandler(IGenericRepository<ReceiptSettings> settings, IGenericRepository<Tenant> tenants,
        ITenantContext tenant, IUnitOfWork uow)
    {
        _settings = settings; _tenants = tenants; _tenant = tenant; _uow = uow;
    }

    public async Task<ReceiptSettingsDto> Handle(UpdateReceiptSettingsCommand command, CancellationToken ct)
    {
        var r = command.Request;
        var settings = await _settings.QueryTracked().FirstOrDefaultAsync(ct);
        if (settings is null)
        {
            settings = new ReceiptSettings();
            await _settings.AddAsync(settings, ct);
        }
        // Blank means none: no extra line, no closing message.
        settings.HeaderNote = Clean(r.HeaderNote);
        settings.FooterMessage = Clean(r.FooterMessage);
        settings.ShowStoreAddress = r.ShowStoreAddress;
        settings.ShowBusinessPhone = r.ShowBusinessPhone;
        settings.ShowPoints = r.ShowPoints;
        await _uow.SaveChangesAsync(ct);

        var tenantId = _tenant.TenantId;
        var phone = await _tenants.Query().Where(t => t.Id == tenantId).Select(t => t.ContactPhone).FirstOrDefaultAsync(ct);
        return settings.ToDto(phone);
    }

    private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
