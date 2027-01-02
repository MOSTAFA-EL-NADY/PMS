using System.Text.Json;

namespace PMS.Admin.Application.Common.Audit;

/// <summary>
/// The details of an audit row that a shop's timeline shows: a reason code, the admin's own note
/// (what they typed, not a shop's data) and, for a subscription change, the value before and after
/// (<see cref="From"/>, <see cref="To"/>: codes or ISO instants, never display text). Stored as JSON in
/// <c>PlatformAuditLog.Details</c>.
/// </summary>
public sealed record AuditNote(string? Reason, string? Note, string? From = null, string? To = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>A note without surrounding spaces, or null when there is nothing in it.</summary>
    public static string? Clean(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();

    /// <summary>The reason and note of a row's details, or nothing when it holds neither (or isn't one).</summary>
    public static AuditNote? Read(string? details)
    {
        if (string.IsNullOrEmpty(details)) return null;
        try
        {
            return JsonSerializer.Deserialize<AuditNote>(details, Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
