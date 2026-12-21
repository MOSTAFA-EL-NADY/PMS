namespace PMS.Api
{
    public static class ProgramDiExtensions
    {
        public static void AddCorsPolicy(this IServiceCollection services, string corsPolicyName)
        {
            services.AddCors(options => options.AddPolicy(corsPolicyName, policy => policy
                 .WithOrigins("http://localhost:4200", "https://localhost:4200")
                 .AllowAnyHeader()
                 .AllowAnyMethod()
                 // The browser may read the request's correlation id (also in error bodies as traceId).
                 .WithExposedHeaders(PMS.Api.Logging.CorrelationIds.HeaderName)));
        }
    }
}
