using System.Reflection;
using PMS.Application.Common.Interfaces;
using PMS.SharedKernel.Settings;

namespace PMS.Api.Desktop;

public sealed class EditionInfo : IEditionInfo
{
    public EditionInfo(EditionSettings edition, string? appVersion)
    {
        IsDesktop = edition.IsDesktop;
        Edition = IsDesktop ? EditionSettings.Desktop : EditionSettings.Web;
        AppVersion = !string.IsNullOrWhiteSpace(appVersion)
            ? appVersion
            : typeof(EditionInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?.Split('+')[0] ?? "0.0.0";
    }

    public bool IsDesktop { get; }
    public string Edition { get; }
    public string AppVersion { get; }
}
