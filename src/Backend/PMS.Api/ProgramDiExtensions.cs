using Serilog;

namespace PMS.Api
{
    public static class ProgramDiExtensions
    {
        public static void ConfigureSerilog(this WebApplicationBuilder builder)
        {
            builder.Host.UseSerilog((context, services, configuration) => configuration
                   .ReadFrom.Configuration(context.Configuration)
                   .Enrich.FromLogContext()
                   .WriteTo.Console());
        }
        public static void AddCorsPolicy(this IServiceCollection services, string corsPolicyName)
        {
            services.AddCors(options => options.AddPolicy(corsPolicyName, policy => policy
                 .WithOrigins("http://localhost:4200", "https://localhost:4200")
                 .AllowAnyHeader()
                 .AllowAnyMethod()));
        }
    }
}
