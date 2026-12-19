using System.Text.Json;

namespace PMS.Infrastructure.Email;

/// <summary>
/// No SMTP set up (development, tests, CI): each email is written as one JSON file to the pickup
/// directory instead — what a developer reads, and what the tests open the link from.
/// </summary>
public sealed class PickupDirectoryEmailSender : IEmailSender
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly string _directory;

    public PickupDirectoryEmailSender(string directory) => _directory = directory;

    public async Task SendAsync(EmailMessage message, CancellationToken ct)
    {
        Directory.CreateDirectory(_directory);
        var name = $"{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}.json";
        var temp = Path.Combine(_directory, name + ".tmp");
        await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(new
        {
            to = message.ToAddress,
            toName = message.ToName,
            subject = message.Subject,
            language = message.Language,
            text = message.TextBody,
            html = message.HtmlBody,
            sentAt = DateTime.UtcNow,
        }, Json), ct);
        // Renamed when complete, so a reader never sees half a file.
        File.Move(temp, Path.Combine(_directory, name));
    }
}
