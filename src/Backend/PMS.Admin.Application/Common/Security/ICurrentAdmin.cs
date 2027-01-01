namespace PMS.Admin.Application.Common.Security;

/// <summary>Who sent the request, as the admin API's token says (no database read).</summary>
public interface ICurrentAdmin
{
    Guid? AdminId { get; }
    int SessionVersion { get; }
    /// <summary><see cref="AdminTokenKinds.Session"/> or <see cref="AdminTokenKinds.Step"/>; null without a token.</summary>
    string? TokenKind { get; }
    /// <summary>For a step token, what it is for (<see cref="AdminTokenPurposes"/>).</summary>
    string? Purpose { get; }
    /// <summary>The client's address, for the audit log.</summary>
    string? IpAddress { get; }
}
