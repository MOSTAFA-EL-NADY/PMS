using Serilog.Context;

namespace PMS.Hosting.Logging;

/// <summary>
/// First in the pipeline: gives the request its correlation id (<see cref="CorrelationIds"/>), as
/// <see cref="HttpContext.TraceIdentifier"/>, on every log line it writes and in the
/// <c>X-Correlation-Id</c> response header. Error responses carry it as <c>traceId</c> too.
/// </summary>
public sealed class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;

    public CorrelationIdMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        var id = CorrelationIds.FromHeader(context.Request.Headers[CorrelationIds.HeaderName].FirstOrDefault());
        context.TraceIdentifier = id;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[CorrelationIds.HeaderName] = id;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty(LogProperties.CorrelationId, id))
            await _next(context);
    }
}
