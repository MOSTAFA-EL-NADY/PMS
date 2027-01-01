using System.Reflection;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using PMS.SharedKernel.Settings;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace PMS.Hosting.Logging;

/// <summary>
/// Serilog wiring. Logs go to the console (Docker and IIS collect it), to a rolling JSON file
/// (one per day, kept <see cref="DiagnosticsSettings.RetainedFileDays"/> days) and to Seq when
/// <c>Diagnostics:SeqUrl</c> is set. Levels come from the <c>Serilog:MinimumLevel</c> section.
/// Sinks registered in DI as <see cref="Serilog.Core.ILogEventSink"/> are added too (the tests'
/// in-memory sink). Request bodies, query strings and headers are never logged.
/// </summary>
public static class LoggingSetup
{
    public static DiagnosticsSettings ConfigureLogging(this WebApplicationBuilder builder, string applicationName = LogProperties.ApplicationName)
    {
        var settings = builder.Configuration.GetSection(DiagnosticsSettings.SectionName).Get<DiagnosticsSettings>()
            ?? new DiagnosticsSettings();
        if (!string.IsNullOrWhiteSpace(settings.FilePath))
            settings.FilePath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, settings.FilePath));

        var version = Assembly.GetEntryAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        builder.Host.UseSerilog((context, services, configuration) =>
        {
            configuration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Enrich.WithMachineName()
                .Enrich.WithEnvironmentName()
                .Enrich.WithProperty(LogProperties.Application, applicationName)
                .Enrich.WithProperty(LogProperties.AppVersion, version ?? "unknown")
                .WriteTo.Console();

            if (!string.IsNullOrWhiteSpace(settings.FilePath))
                configuration.WriteTo.File(new CompactJsonFormatter(), settings.FilePath,
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit: settings.RetainedFileDays,
                    fileSizeLimitBytes: (long)settings.FileSizeLimitMegabytes * DiagnosticsSettings.BytesPerMegabyte,
                    rollOnFileSizeLimit: true,
                    shared: true);

            if (!string.IsNullOrWhiteSpace(settings.SeqUrl))
                configuration.WriteTo.Seq(settings.SeqUrl, apiKey: string.IsNullOrWhiteSpace(settings.SeqApiKey) ? null : settings.SeqApiKey);
        },
        // Each host keeps its own logger (Serilog's static Log.Logger is left alone), so two hosts in
        // one process — the integration tests run several — never write to each other's sinks.
        preserveStaticLogger: true);
        return settings;
    }

    /// <summary>
    /// One line per request: method, path (no query string), status and time taken. Slower than
    /// <see cref="DiagnosticsSettings.SlowRequestMilliseconds"/> → warning, a server error → error.
    /// </summary>
    public static IApplicationBuilder UseRequestLogging(this IApplicationBuilder app, DiagnosticsSettings settings)
        => app.UseSerilogRequestLogging(options =>
        {
            // This host's logger, not the static one (see preserveStaticLogger above).
            options.Logger = app.ApplicationServices.GetRequiredService<Serilog.ILogger>();
            options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed:0} ms";
            options.GetLevel = (context, elapsed, exception) => LevelFor(context.Response.StatusCode, elapsed, exception, settings);
            options.EnrichDiagnosticContext = (diagnostics, context) =>
            {
                if (context.Features.Get<IEndpointFeature>()?.Endpoint is RouteEndpoint endpoint)
                    diagnostics.Set(LogProperties.Route, endpoint.RoutePattern.RawText);
            };
        });

    public static LogEventLevel LevelFor(int statusCode, double elapsedMilliseconds, Exception? exception, DiagnosticsSettings settings)
        => exception is not null || statusCode >= StatusCodes.Status500InternalServerError ? LogEventLevel.Error
            : elapsedMilliseconds > settings.SlowRequestMilliseconds ? LogEventLevel.Warning
            : LogEventLevel.Information;
}
