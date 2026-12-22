using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PMS.Application.Common.Desktop;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure.Desktop;

/// <summary>Registers the desktop edition's services (the API calls it only when <c>Hosting:Mode=Desktop</c>).</summary>
public static class DesktopInfrastructure
{
    public static IServiceCollection AddDesktopInfrastructure(this IServiceCollection services,
        DesktopSettings settings, DesktopSecretStore secrets, LocalPostgres? postgres)
    {
        services.AddSingleton(settings);
        services.AddSingleton(secrets);
        if (postgres is not null) services.AddSingleton(postgres);
        services.AddSingleton<DesktopConfigStore>();
        services.AddSingleton<IRecoveryKeyStore, RecoveryKeyStore>();
        services.AddSingleton(sp => new PostgresTools(sp.GetRequiredService<IConfiguration>(), settings));
        services.AddSingleton<BackupService>();
        services.AddSingleton<IBackupService>(sp => sp.GetRequiredService<BackupService>());
        services.AddSingleton<IMachineFingerprint, MachineFingerprint>();
        services.AddSingleton<ILicensePublicKey, EmbeddedLicensePublicKey>();
        services.AddSingleton<ILicenseService, LicenseService>();
        services.AddSingleton<ILogExporter, LogExporter>();
        return services;
    }
}
