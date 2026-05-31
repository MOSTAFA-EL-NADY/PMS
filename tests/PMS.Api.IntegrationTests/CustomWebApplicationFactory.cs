using System.Linq;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Infrastructure.Persistence;
using PMS.Infrastructure.Persistence.Interceptors;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Boots the real API pipeline but swaps PostgreSQL for an isolated EF Core InMemory database,
/// so catalog endpoints can be tested without a live Postgres instance.
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"pms-tests-{Guid.NewGuid()}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" env skips the dev-only migrate+seed block in Program.cs (InMemory can't migrate).
        builder.UseEnvironment("Testing");

        // Program.cs requires a 'Postgres' connection string at startup; the actual provider is
        // replaced with InMemory below, so any non-empty value satisfies the guard.
        builder.UseSetting("ConnectionStrings:Postgres", "Host=localhost;Database=test;Username=test;Password=test");

        builder.ConfigureTestServices(services =>
        {
            // Remove the Npgsql-backed DbContext registrations, including EF 10's
            // IDbContextOptionsConfiguration<> descriptor that carries UseNpgsql.
            var toRemove = services.Where(d =>
                d.ServiceType == typeof(ApplicationDbContext) ||
                (d.ServiceType.FullName?.Contains("DbContextOptions") ?? false) ||
                (d.ServiceType.FullName?.Contains("IDbContextOptionsConfiguration") ?? false))
                .ToList();
            foreach (var d in toRemove) services.Remove(d);

            // Keep the tenant interceptor so TenantID is stamped on insert (as in production).
            services.AddDbContext<ApplicationDbContext>((sp, options) =>
            {
                options.UseInMemoryDatabase(_dbName);
                options.AddInterceptors(sp.GetRequiredService<TenantSaveChangesInterceptor>());
            });
        });
    }
}
