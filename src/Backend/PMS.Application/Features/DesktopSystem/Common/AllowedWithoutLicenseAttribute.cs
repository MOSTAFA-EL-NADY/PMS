namespace PMS.Application.Features.DesktopSystem.Common;

/// <summary>
/// The command still runs on the desktop edition when the trial is over and there's no license:
/// activating a license, backups and restore. Sign-in, setup and the user's own password and
/// language are always allowed too (see <see cref="LicenseBehavior{TRequest,TResponse}"/>).
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class AllowedWithoutLicenseAttribute : Attribute;
