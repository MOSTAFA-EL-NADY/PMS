using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using PMS.Admin.Application.Common.Audit;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Settings.GetPlatformSettings;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Domain.Entities;
using PMS.Domain.Platform;

namespace PMS.Admin.Application.Features.Settings.UpdatePlatformSettings;

public sealed class UpdatePlatformSettingsCommandHandler : IRequestHandler<UpdatePlatformSettingsCommand, PlatformSettingsDto>
{
    private readonly IGenericRepository<PlatformSettings> _settings;
    private readonly IGenericRepository<PlatformAuditEntry> _audit;
    private readonly ICurrentAdmin _admin;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<UpdatePlatformSettingsCommandHandler> _logger;

    public UpdatePlatformSettingsCommandHandler(IGenericRepository<PlatformSettings> settings, IGenericRepository<PlatformAuditEntry> audit,
        ICurrentAdmin admin, IUnitOfWork uow, ILogger<UpdatePlatformSettingsCommandHandler> logger)
    {
        _settings = settings; _audit = audit; _admin = admin; _uow = uow; _logger = logger;
    }

    public async Task<PlatformSettingsDto> Handle(UpdatePlatformSettingsCommand r, CancellationToken ct)
    {
        var s = await _settings.QueryTracked().FirstOrDefaultAsync(x => x.Id == PlatformSettings.SingletonId, ct);
        if (s is null)
        {
            s = new PlatformSettings { Id = PlatformSettings.SingletonId };
            await _settings.AddAsync(s, ct);
        }
        s.TrialDays = r.TrialDays;
        s.GraceDays = r.GraceDays;
        s.InstaPayAccount = Clean(r.InstaPayAccount);
        s.VodafoneCashNumber = Clean(r.VodafoneCashNumber);
        s.PaymentAccountName = Clean(r.PaymentAccountName);
        s.SupportPhone = Clean(r.SupportPhone);
        s.SupportWhatsApp = Clean(r.SupportWhatsApp);
        s.SupportEmail = Clean(r.SupportEmail)?.ToLowerInvariant();
        await _audit.AddAsync(PlatformAudit.Entry(PlatformAuditActions.SettingsUpdated, _admin), ct);
        await _uow.SaveChangesAsync(ct);
        _logger.LogInformation("Admin {AdminId} updated the platform settings", _admin.AdminId);

        return new PlatformSettingsDto(s.TrialDays, s.GraceDays, s.InstaPayAccount, s.VodafoneCashNumber, s.PaymentAccountName,
            s.SupportPhone, s.SupportWhatsApp, s.SupportEmail);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
