using System.Collections.Concurrent;
using Serilog.Core;
using Serilog.Events;

namespace PMS.Api.IntegrationTests;

/// <summary>Every log event the API writes in one test factory, for tests to look into.</summary>
public sealed class CapturedLogs : ILogEventSink
{
    private readonly ConcurrentQueue<LogEvent> _events = new();

    public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);

    public IReadOnlyList<LogEvent> All => _events.ToArray();

    /// <summary>Events whose <see cref="CorrelationIdProperty"/> is <paramref name="correlationId"/>.</summary>
    public IReadOnlyList<LogEvent> ForRequest(string correlationId)
        => All.Where(e => Scalar(e, CorrelationIdProperty) == correlationId).ToList();

    public const string CorrelationIdProperty = "CorrelationId";

    /// <summary>A property's value as text (strings without their quotes), or null.</summary>
    public static string? Scalar(LogEvent e, string property)
        => e.Properties.TryGetValue(property, out var value)
            ? value is ScalarValue { Value: var v } ? v?.ToString() : value.ToString()
            : null;

    /// <summary>Everything an event would put in a log: its rendered message, every property and the exception.</summary>
    public static string Text(LogEvent e)
        => string.Join(" | ", new[] { e.RenderMessage(), e.Exception?.ToString() ?? string.Empty }
            .Concat(e.Properties.Select(p => $"{p.Key}={p.Value}")));
}
