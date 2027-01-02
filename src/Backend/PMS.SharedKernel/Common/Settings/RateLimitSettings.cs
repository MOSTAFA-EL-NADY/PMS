namespace PMS.SharedKernel.Settings;

/// <summary>
/// Limits on the sign-in endpoints (section <c>RateLimiting</c>): login, registration, forgot and
/// reset password. Counted per client address in a fixed window; over the limit → 429
/// <c>COMMON.TOO_MANY_REQUESTS</c>. Browser error reports (<see cref="ClientLogPolicy"/>) have their
/// own limit, per signed-in user, so one broken screen can't flood the logs.
/// </summary>
public class RateLimitSettings
{
    public const string AuthPolicy = "auth";
    public const int DefaultAuthPermitLimit = 10;
    public const int DefaultAuthWindowSeconds = 60;
    public const string ClientLogPolicy = "client-logs";
    public const int DefaultClientLogPermitLimit = 30;
    public const int DefaultClientLogWindowSeconds = 60;
    /// <summary>The public landing page's reads (plans, support), per client address: looser than sign-in, and counted apart from it.</summary>
    public const string PublicPolicy = "public";
    public const int DefaultPublicPermitLimit = 60;
    public const int DefaultPublicWindowSeconds = 60;

    public int AuthPermitLimit { get; set; } = DefaultAuthPermitLimit;
    public int AuthWindowSeconds { get; set; } = DefaultAuthWindowSeconds;
    public int ClientLogPermitLimit { get; set; } = DefaultClientLogPermitLimit;
    public int ClientLogWindowSeconds { get; set; } = DefaultClientLogWindowSeconds;
    public int PublicPermitLimit { get; set; } = DefaultPublicPermitLimit;
    public int PublicWindowSeconds { get; set; } = DefaultPublicWindowSeconds;
}
