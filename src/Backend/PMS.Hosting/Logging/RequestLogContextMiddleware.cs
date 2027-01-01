using Serilog;
using Serilog.Context;

namespace PMS.Hosting.Logging;

/// <summary>
/// Right after authentication: puts the tenant, user and role (<see cref="RequestLogContext"/>) on
/// every log line written while the request runs, and on its one request-summary line.
/// </summary>
public sealed class RequestLogContextMiddleware
{
    private readonly RequestDelegate _next;

    public RequestLogContextMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context, IDiagnosticContext diagnostics)
    {
        var disposables = new List<IDisposable>();
        foreach (var (name, value) in RequestLogContext.For(context))
        {
            if (name == LogProperties.CorrelationId) continue; // pushed already, first in the pipeline
            diagnostics.Set(name, value);
            disposables.Add(LogContext.PushProperty(name, value));
        }

        try
        {
            await _next(context);
        }
        finally
        {
            for (var i = disposables.Count - 1; i >= 0; i--) disposables[i].Dispose();
        }
    }
}
