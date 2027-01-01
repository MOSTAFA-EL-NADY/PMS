using System.Reflection;

namespace PMS.ArchitectureTests;

/// <summary>One anchor type per layer, so each rule loads the real compiled assembly.</summary>
internal static class Assemblies
{
    public static readonly Assembly Domain = typeof(PMS.Domain.Entities.ITenantScoped).Assembly;
    public static readonly Assembly Application = typeof(PMS.Application.DependencyInjection).Assembly;
    public static readonly Assembly Infrastructure = typeof(PMS.Infrastructure.DependencyInjection).Assembly;
    public static readonly Assembly Api = typeof(Program).Assembly;
    public static readonly Assembly Hosting = typeof(PMS.Hosting.HostingSetup).Assembly;
    public static readonly Assembly AdminApplication = typeof(PMS.Admin.Application.DependencyInjection).Assembly;
    public static readonly Assembly AdminApi = typeof(PMS.Admin.Api.Program).Assembly;
}
