using PMS.Domain.Entities;

namespace PMS.Admin.Application.Common.Interfaces;

/// <summary>A signed token and when it stops working (UTC).</summary>
public sealed record AdminToken(string Token, DateTime ExpiresAt);

/// <summary>Signs the admin API's tokens with its own key (<c>AdminJwt</c>), never the shops' key.</summary>
public interface IAdminTokenIssuer
{
    /// <summary>A signed-in admin's session.</summary>
    AdminToken IssueSession(PlatformAdmin admin);

    /// <summary>A short token for the two-factor step that follows the password (<c>AdminTokenPurposes</c>).</summary>
    AdminToken IssueStep(PlatformAdmin admin, string purpose);
}

/// <summary>Time-based one-time codes (RFC 6238: 6 digits, 30 seconds), as authenticator apps make them.</summary>
public interface ITotpService
{
    /// <summary>A new random secret, in Base32 (what an authenticator app is given).</summary>
    string NewSecret();

    /// <summary>The <c>otpauth://</c> address an authenticator app reads from the QR code.</summary>
    string SetupUri(string secret, string accountName);

    /// <summary>The QR code of <paramref name="content"/> as a PNG <c>data:</c> URI.</summary>
    string QrCodeDataUri(string content);

    /// <summary>
    /// The time step the code belongs to when it is right now (one step either side is allowed for
    /// clock drift) and later than <paramref name="lastUsedStep"/>; null otherwise, so a code works once.
    /// </summary>
    long? Verify(string secret, string code, long? lastUsedStep);
}

/// <summary>Encrypts secrets kept in the database (the TOTP secret), so a copy of the database alone can't make codes.</summary>
public interface IAdminSecretProtector
{
    string Protect(string plain);
    string Unprotect(string protectedValue);
}
