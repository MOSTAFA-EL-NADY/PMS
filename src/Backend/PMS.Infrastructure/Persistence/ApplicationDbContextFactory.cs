using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using PMS.Application.Common.Interfaces;
using PMS.Infrastructure.Services;

namespace PMS.Infrastructure.Persistence;

/// <summary>
/// Design-time factory used by `dotnet ef` for migrations. Runtime uses DI registration instead.
/// </summary>
public class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
{
    public ApplicationDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("PMS_CONNECTION")
            ?? "Host=localhost;Port=5432;Database=pms;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        ITenantContext tenantContext = new DevTenantContext();
        return new ApplicationDbContext(options, tenantContext);
    }
}
