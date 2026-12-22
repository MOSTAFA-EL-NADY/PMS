using MediatR;
using PMS.Application.Common.Security;
using PMS.Application.Features.DesktopSystem.Common;

namespace PMS.Application.Features.DesktopSystem.RestoreAtSetup;

/// <summary>
/// First-run setup on a new or repaired PC: brings the shop back from a backup instead of starting
/// a new one. Anonymous because nobody can sign in yet, and refused as soon as this PC has a shop.
/// </summary>
[AllowAnonymousRequest]
[AllowedWithoutLicense]
public record RestoreAtSetupCommand(Stream Backup, long SizeBytes, string RecoveryKey) : IRequest;
