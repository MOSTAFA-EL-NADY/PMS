using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using PMS.Admin.Api.Cli;
using PMS.Admin.Api.Services;
using PMS.Admin.Application;
using PMS.Admin.Application.Common.Interfaces;
using PMS.Admin.Application.Common.Security;
using PMS.Application.Common.Interfaces;
using PMS.Hosting;
using PMS.Hosting.Logging;
using PMS.Hosting.Middleware;
using PMS.Infrastructure;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Settings;

namespace PMS.Admin.Api;

/// <summary>
/// The platform admin's API (docs/admin-app-plan.md): its own process and port, its own JWT key
/// (<c>AdminJwt:Key</c>), the same database as the shops. In production it is reached only through
/// a VPN or an IP allowlist. <c>dotnet run -- platform-admin …</c> runs the command line instead
/// (<see cref="AdminCli"/>). A class with Main, not top-level statements, so tests can load both
/// hosts' <c>Program</c> types side by side.
/// </summary>
public class Program
{
    private const string AdminCors = "admin-frontend";
    private const string Project = "src/Backend/PMS.Admin.Api";
    /// <summary>The Application property on its log lines, and the Data Protection application name.</summary>
    public const string ApplicationName = "PMS.Admin.Api";

    public static async Task<int> Main(string[] args)
    {
        var app = Build(args);
        if (AdminCli.IsCommand(args))
            return await AdminCli.RunAsync(app.Services, args);
        await app.RunAsync();
        return 0;
    }

    public static WebApplication Build(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var jwt = builder.ReadJwtSettings(AdminJwtSettings.SectionName, Project);
        var diagnostics = builder.ConfigureLogging(ApplicationName);

        builder.Services.AddCorsPolicy(AdminCors, builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? []);
        builder.Services.AddAdminApplication();
        builder.Services.AddPersistence(builder.Configuration, Project);
        // "Send a password link" emails a shop's user the same link their own "forgot password" would.
        builder.Services.AddAccountEmails(builder.ReadEmailSettings(), builder.ReadAppLinkSettings());
        builder.Services.AddAuthRateLimiting(builder.Configuration.GetSection("RateLimiting").Get<RateLimitSettings>() ?? new RateLimitSettings());

        // Trial / period reminders and "a payment is waiting" (docs/subscriptions-plan.md, phase 5).
        builder.Services.AddSingleton(builder.Configuration.GetSection(NotificationSettings.SectionName).Get<NotificationSettings>() ?? new NotificationSettings());
        builder.Services.AddHostedService<SubscriptionNotificationService>();

        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ITenantContext, NoTenantContext>();
        builder.Services.AddScoped<ICurrentAdmin, HttpCurrentAdmin>();
        builder.Services.AddSingleton(new AdminJwtSettings(jwt));
        builder.Services.AddSingleton<IAdminTokenIssuer, AdminTokenIssuer>();
        builder.Services.AddSingleton<ITotpService, TotpService>();
        builder.Services.AddSingleton<IAdminSecretProtector, AdminSecretProtector>();
        builder.Services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToFileSystem(new DirectoryInfo(Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath,
                builder.Configuration["AdminSecurity:KeysPath"] ?? "App_Data/keys"))));

        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options => options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = jwt.Issuer,
                ValidAudience = jwt.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key)),
                ClockSkew = TimeSpan.FromMinutes(jwt.ClockSkewMinutes),
            });
        builder.Services.AddAuthorization();
        builder.Services.AddControllers()
            .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
                new BadRequestObjectResult(ApiResponse<object>.Fail(ValidationErrorMapper.Map(context.ModelState))
                    .WithTraceId(context.HttpContext.TraceIdentifier)));

        var app = builder.Build();

        app.UseMiddleware<CorrelationIdMiddleware>();
        app.UseRequestLogging(diagnostics);
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseHttpsRedirection();
        app.UseCors(AdminCors);
        app.UseAuthentication();
        app.UseMiddleware<RequestLogContextMiddleware>();
        app.UseRateLimiter();
        app.UseAuthorization();
        app.MapControllers();
        app.MapGet("/health", () => Results.Ok(new { status = "ok" })).AllowAnonymous();
        return app;
    }
}
