namespace PMS.Admin.Application.Features.Auth.Common;

/// <summary>The password was right: the step token for the two-factor step named by <see cref="Next"/>.</summary>
public sealed record AdminSignInStepDto(string StepToken, DateTime ExpiresAt, string Next);

/// <summary>What the admin app shows to set up two-factor sign-in: the QR code, and the key to type instead.</summary>
public sealed record AdminTotpSetupDto(string QrCode, string ManualKey, string Issuer, string AccountName);

/// <summary>A signed-in admin.</summary>
public sealed record AdminProfileDto(Guid Id, string Email, string Name, DateTime? LastLoginAt);

/// <summary>A session token and who it is for.</summary>
public sealed record AdminSessionDto(string Token, DateTime ExpiresAt, AdminProfileDto Admin);
