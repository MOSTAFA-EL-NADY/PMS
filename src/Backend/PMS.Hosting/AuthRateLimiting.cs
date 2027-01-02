using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using PMS.Hosting.Extensions;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Settings;

namespace PMS.Hosting;

/// <summary>
/// The <see cref="RateLimitSettings.AuthPolicy"/> policy on login, registration and the password-reset
/// endpoints: a fixed window per client address, so one machine can't try passwords or send reset
/// emails without end. Behind a reverse proxy the address is the proxy's unless forwarded headers are
/// turned on — then every client shares one window. The <see cref="RateLimitSettings.ClientLogPolicy"/>
/// policy limits browser error reports per signed-in user. Every refusal is logged as a warning.
/// </summary>
public static class AuthRateLimiting
{
    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services, RateLimitSettings settings)
    {
        services.AddRateLimiter(options =>
        {
            options.AddPolicy(RateLimitSettings.AuthPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                ClientAddress(context),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.AuthPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.AuthWindowSeconds),
                    QueueLimit = 0,
                }));
            options.AddPolicy(RateLimitSettings.ClientLogPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                context.User.GetUserId()?.ToString() ?? ClientAddress(context),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.ClientLogPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.ClientLogWindowSeconds),
                    QueueLimit = 0,
                }));
            options.AddPolicy(RateLimitSettings.PublicPolicy, context => RateLimitPartition.GetFixedWindowLimiter(
                ClientAddress(context),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.PublicPermitLimit,
                    Window = TimeSpan.FromSeconds(settings.PublicWindowSeconds),
                    QueueLimit = 0,
                }));
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, ct) =>
            {
                var http = context.HttpContext;
                var seconds = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
                    ? (int)Math.Ceiling(retryAfter.TotalSeconds)
                    // Without metadata, the window of the policy that refused the request.
                    : http.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName switch
                    {
                        RateLimitSettings.ClientLogPolicy => settings.ClientLogWindowSeconds,
                        RateLimitSettings.PublicPolicy => settings.PublicWindowSeconds,
                        _ => settings.AuthWindowSeconds,
                    };
                http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(AuthRateLimiting))
                    .LogWarning("Too many requests to {RequestPath} from {ClientIp}; retry after {RetryAfterSeconds} s",
                        http.Request.Path.Value, ClientAddress(http), seconds);
                http.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
                await http.Response.WriteAsJsonAsync(ApiResponse<object>.Fail(
                [
                    new ApiError
                    {
                        Code = ErrorCodes.Common.TooManyRequests,
                        DevMessage = "Too many requests from this client; try again later.",
                        Params = new Dictionary<string, object?> { ["seconds"] = seconds },
                    }
                ]).WithTraceId(http.TraceIdentifier), ct);
            };
        });
        return services;
    }

    private static string ClientAddress(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
