using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Settings;

namespace PMS.Api;

/// <summary>
/// The <see cref="RateLimitSettings.AuthPolicy"/> policy on login, registration and the password-reset
/// endpoints: a fixed window per client address, so one machine can't try passwords or send reset
/// emails without end. Behind a reverse proxy the address is the proxy's unless forwarded headers are
/// turned on — then every client shares one window.
/// </summary>
public static class AuthRateLimiting
{
    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services, RateLimitSettings settings)
    {
        services.AddRateLimiter(options =>
        {
            options.AddPolicy(RateLimitSettings.AuthPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.AuthPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.AuthWindowSeconds),
                    QueueLimit = 0,
                }));
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, ct) =>
            {
                var seconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? (int)Math.Ceiling(retryAfter.TotalSeconds)
                    : settings.AuthWindowSeconds;
                context.HttpContext.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                await context.HttpContext.Response.WriteAsJsonAsync(ApiResponse<object>.Fail(
                [
                    new ApiError
                    {
                        Code = ErrorCodes.Common.TooManyRequests,
                        DevMessage = "Too many sign-in requests from this address; try again later.",
                        Params = new Dictionary<string, object?> { ["seconds"] = seconds },
                    }
                ]), ct);
            };
        });
        return services;
    }
}
