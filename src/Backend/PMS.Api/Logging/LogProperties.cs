namespace PMS.Api.Logging;

/// <summary>Names of the properties every request's log lines carry (search on them in Seq).</summary>
public static class LogProperties
{
    public const string CorrelationId = "CorrelationId";
    public const string TenantId = "TenantId";
    public const string UserId = "UserId";
    public const string Role = "Role";
    public const string Route = "Route";
    public const string ClientIp = "ClientIp";
    public const string Application = "Application";
    public const string AppVersion = "AppVersion";
    public const string ApplicationName = "PMS.Api";
}
