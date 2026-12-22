namespace PMS.Application.Common.Interfaces;

/// <summary>
/// Which edition this process runs as. The only way code outside the desktop module asks
/// "is this the desktop edition?" (docs/desktop-implementation-plan.md, section 1).
/// </summary>
public interface IEditionInfo
{
    bool IsDesktop { get; }
    /// <summary><c>Web</c> or <c>Desktop</c>.</summary>
    string Edition { get; }
    string AppVersion { get; }
}
