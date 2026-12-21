using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using PMS.Api;
using PMS.Api.Logging;
using PMS.Api.Middleware;
using PMS.Api.Services;
using PMS.Application;
using PMS.Application.Common.Interfaces;
using PMS.Infrastructure;
using PMS.Infrastructure.Persistence;
using PMS.Infrastructure.Services;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Settings;

var builder = WebApplication.CreateBuilder(args);

const string FrontendCors = "frontend";
// Secrets (Jwt:Key, ConnectionStrings:Postgres) are never committed: user-secrets locally, env vars elsewhere.
var jwtSettings = builder.ReadJwtSettings();

// Logs: console + rolling JSON file + Seq when Diagnostics:SeqUrl is set (Logging/LoggingSetup).
var diagnosticsSettings = builder.ConfigureLogging();
builder.Services.AddCorsPolicy(FrontendCors);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, jwtSettings);

// Account emails (password reset): SMTP when set up, otherwise files in App_Data/mail.
var emailSettings = builder.ReadEmailSettings();
builder.Services.AddAccountEmails(emailSettings, builder.ReadAppLinkSettings());

// Sign-in endpoints are limited per client address (brute force, mail flooding): 429 COMMON.TOO_MANY_REQUESTS.
builder.Services.AddAuthRateLimiting(builder.Configuration.GetSection("RateLimiting").Get<RateLimitSettings>() ?? new RateLimitSettings());

// Uploaded media lives outside the web root and is served only by the authenticated MediaController.
var fileStorageSettings = builder.ReadFileStorageSettings();
builder.Services.AddSingleton(fileStorageSettings);
builder.Services.AddScoped<IFileStorageService, LocalFileStorageService>();

// Tenant context resolved from the JWT (replaces the Phase-0 dev tenant context).
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
            ClockSkew = TimeSpan.FromMinutes(jwtSettings.ClockSkewMinutes)
        };
    });
builder.Services.AddAuthorization();

builder.Services.AddControllers()
    // Malformed bodies are rejected before any validator runs; keep them in the same coded envelope.
    .ConfigureApiBehaviorOptions(options => options.InvalidModelStateResponseFactory = context =>
        new BadRequestObjectResult(ApiResponse<object>.Fail(ValidationErrorMapper.Map(context.ModelState))
            .WithTraceId(context.HttpContext.TraceIdentifier)));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (!emailSettings.SmtpConfigured && !app.Environment.IsDevelopment())
    app.Logger.LogWarning("Email:Smtp:Host is not set: password-reset emails are written to {Directory} instead of sent.",
        emailSettings.PickupDirectory);

// Correlation id first, so every line of the request (the summary line too) carries it.
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseRequestLogging(diagnosticsSettings);
app.UseMiddleware<ExceptionHandlingMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
    await DbSeeder.SeedAsync(db, hasher);
}

app.UseHttpsRedirection();

app.UseCors(FrontendCors);
app.UseAuthentication();
// Tenant, user and role on every log line from here on.
app.UseMiddleware<RequestLogContextMiddleware>();
// After authentication, so a limit can be per signed-in user (browser error reports).
app.UseRateLimiter();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program { }
