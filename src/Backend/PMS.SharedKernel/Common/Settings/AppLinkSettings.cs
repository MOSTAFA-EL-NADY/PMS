namespace PMS.SharedKernel.Settings;

/// <summary>
/// Where the web app lives (section <c>App</c>), for links the API puts in emails. Not a secret.
/// </summary>
public class AppLinkSettings
{
    /// <summary>The web app's address with no trailing slash, e.g. https://pms.yourshop.com.</summary>
    public string PublicUrl { get; set; } = string.Empty;
}
