using MediatR;
using PMS.Admin.Application.Common.Security;

namespace PMS.Admin.Application.Features.Settings.GetPlatformSettings;

/// <summary>The platform's settings: trial and grace days, the payment accounts shops pay into, and PMS support.</summary>
public sealed record PlatformSettingsDto(
    int TrialDays, int GraceDays, string? InstaPayAccount, string? VodafoneCashNumber, string? PaymentAccountName,
    string? SupportPhone, string? SupportWhatsApp, string? SupportEmail);

[PlatformAdminOnly]
public sealed record GetPlatformSettingsQuery : IRequest<PlatformSettingsDto>;
