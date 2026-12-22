using PMS.Infrastructure.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PMS.Application.Common.Interfaces;
using PMS.Application.Interfaces;
using PMS.Infrastructure.Persistence;
using PMS.Infrastructure.Persistence.Interceptors;
using PMS.Infrastructure.Repositories;
using PMS.Infrastructure.Services;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfigurationManager configuration, JwtSettings jwtSettings)
    {
        var connectionString = configuration.GetConnectionString("Postgres")
            ?? throw new InvalidOperationException(
                "Missing connection string 'Postgres'. Set it with `dotnet user-secrets set \"ConnectionStrings:Postgres\" " +
                "\"Host=localhost;Port=5432;Database=pms;Username=postgres;Password=<yours>\" --project src/Backend/PMS.Api` " +
                "or the ConnectionStrings__Postgres environment variable (see CLAUDE.md, First-time setup).");

        // NOTE: ITenantContext is registered by the API layer (HttpTenantContext, JWT-claim based).
        services.AddScoped<TenantSaveChangesInterceptor>();

        services.AddDbContext<ApplicationDbContext>((sp, options) =>
        {
            options.UseNpgsql(connectionString);
            options.AddInterceptors(sp.GetRequiredService<TenantSaveChangesInterceptor>());
        });

        services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IReceiptNumberAllocator, ReceiptNumberAllocator>();
        services.AddScoped<IBranchStockLock, BranchStockLock>();
        services.AddScoped<ILoyaltyLedger, LoyaltyLedger>();

        services.AddSingleton(jwtSettings);
        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();

        return services;
    }

    /// <summary>
    /// Account emails: SMTP when <see cref="EmailSettings.SmtpConfigured"/>, otherwise files in the
    /// pickup directory (already resolved to an absolute path by the API).
    /// </summary>
    public static IServiceCollection AddAccountEmails(this IServiceCollection services, EmailSettings email, AppLinkSettings links)
    {
        services.AddSingleton(email);
        services.AddSingleton(links);
        if (email.SmtpConfigured)
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else
            services.AddSingleton<IEmailSender>(new PickupDirectoryEmailSender(email.PickupDirectory));
        services.AddScoped<IAccountEmails, AccountEmails>();
        return services;
    }
}
