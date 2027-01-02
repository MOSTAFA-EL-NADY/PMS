using System.Globalization;
using System.Reflection;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using PMS.Admin.Application.Common.Security;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Admin.Application.Provisioning;
using PMS.Application.Common.Behaviors;
using PMS.Application.Common.Pagination;

namespace PMS.Admin.Application;

public static class DependencyInjection
{
    /// <summary>
    /// The admin API's use cases: MediatR over this assembly only (the shops' handlers are never
    /// registered here), with the admin's own authorization before validation.
    /// </summary>
    public static IServiceCollection AddAdminApplication(this IServiceCollection services)
    {
        ValidatorOptions.Global.LanguageManager.Culture = CultureInfo.GetCultureInfo("en");

        var assembly = Assembly.GetExecutingAssembly();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));
        services.AddValidatorsFromAssembly(assembly);
        // Order matters: who may send a request is checked before its validation rules run.
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AdminAuthorizationBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddSingleton<IPaginator, Paginator>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IPlatformAdminProvisioning, PlatformAdminProvisioning>();
        services.AddScoped<TenantFigures>();
        services.AddScoped<Common.Notifications.SubscriptionNotifier>();
        return services;
    }
}
