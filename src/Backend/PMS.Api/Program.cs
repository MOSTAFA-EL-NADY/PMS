using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using PMS.Api;
using PMS.Api.Middleware;
using PMS.Api.Services;
using PMS.Application;
using PMS.Application.Common.Interfaces;
using PMS.Infrastructure;
using PMS.Infrastructure.Persistence;
using PMS.Infrastructure.Services;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Settings;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

const string FrontendCors = "frontend";
var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>()
          ?? throw new InvalidOperationException("Missing 'Jwt' configuration section.");

builder.ConfigureSerilog();
builder.Services.AddCorsPolicy(FrontendCors);
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, jwtSettings);

// Uploaded media is written under the web root and served as static files.
var fileStorageSettings = builder.Configuration.GetSection("FileStorage").Get<FileStorageSettings>()
    ?? new FileStorageSettings();

// The web root must exist and be set BEFORE Build() — the static-file provider is resolved
// from it at host construction, so creating the directory later leaves uploads unservable.
var webRootPath = builder.Environment.WebRootPath is { Length: > 0 } existing
    ? existing
    : Path.Combine(builder.Environment.ContentRootPath, "wwwroot");
Directory.CreateDirectory(webRootPath);
builder.Environment.WebRootPath = webRootPath;

fileStorageSettings.RootPath = webRootPath;
builder.Services.AddSingleton(fileStorageSettings);
builder.Services.AddScoped<IFileStorageService, LocalFileStorageService>();

// Tenant context resolved from the JWT (replaces the Phase-0 dev tenant context).
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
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
        new BadRequestObjectResult(ApiResponse<object>.Fail(ValidationErrorMapper.Map(context.ModelState))));
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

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

// Serve uploaded product media. NOTE: static files are served WITHOUT authentication —
// filenames are random GUIDs, but anyone holding a URL can fetch it. Move to signed
// blob URLs before this handles anything more sensitive than catalog photos.
app.UseStaticFiles();

app.UseCors(FrontendCors);
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

public partial class Program { }
