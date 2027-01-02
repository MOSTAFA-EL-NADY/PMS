using System.Security.Cryptography;
using System.Text;

namespace PMS.Application.Common.Identity;

/// <summary>
/// How password links are made and how often one user may be sent one: by "forgot password" and by
/// the platform admin's "send a password link" (PMS.Admin.Application), so the two share one limit.
/// </summary>
public static class PasswordResetRules
{
    /// <summary>How long a link works (decided 2026-12-19).</summary>
    public const int TokenLifetimeMinutes = 30;

    /// <summary>Most links one user gets in an hour; more requests are answered as usual and send nothing.</summary>
    public const int MaxRequestsPerHour = 3;

    /// <summary>Random bytes in a token (base64url: 43 characters).</summary>
    public const int TokenBytes = 32;

    public static string NewToken() => Base64Url(RandomNumberGenerator.GetBytes(TokenBytes));

    /// <summary>What is stored for a token: lower-case hex SHA-256.</summary>
    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
