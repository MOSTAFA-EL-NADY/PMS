using MediatR;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Settings.GetPlatformSettings;

namespace PMS.Admin.Application.Features.Settings.UpdatePlatformSettings;

/// <summary>
/// Saves the platform's settings. The trial days count for shops that register from now on; the
/// grace days count for every shop at once (their state is worked out on each request). Empty text
/// fields are cleared.
/// </summary>
[PlatformAdminOnly]
public sealed record UpdatePlatformSettingsCommand(
    int TrialDays, int GraceDays, string? InstaPayAccount, string? VodafoneCashNumber, string? PaymentAccountName,
    string? SupportPhone, string? SupportWhatsApp, string? SupportEmail) : IRequest<PlatformSettingsDto>;
