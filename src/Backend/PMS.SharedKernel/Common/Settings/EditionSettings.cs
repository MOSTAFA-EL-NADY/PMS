namespace PMS.SharedKernel.Settings;

/// <summary>
/// Which edition this process runs as (section <c>Hosting</c>, key <c>Mode</c>). One build serves
/// both: the web edition is the default, and <c>Hosting:Mode=Desktop</c> (set by the desktop
/// launcher, with <c>ASPNETCORE_ENVIRONMENT=Desktop</c>) turns on the one-shop, one-PC edition.
/// Plan: <c>docs/desktop-implementation-plan.md</c>.
/// </summary>
public class EditionSettings
{
    public const string SectionName = "Hosting";
    public const string Web = "Web";
    public const string Desktop = "Desktop";

    public string Mode { get; set; } = Web;

    public bool IsDesktop => string.Equals(Mode, Desktop, StringComparison.OrdinalIgnoreCase);
}
