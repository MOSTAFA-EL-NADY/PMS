using System.Globalization;
using System.Reflection;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using PMS.Application.Common.Behaviors;
using PMS.Application.Common.Inventory;
using PMS.Application.Common.Loyalty;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.Application.Common.Time;
using PMS.Application.Features.DesktopSystem.Common;
using PMS.Application.Features.ProductManagement.Common;
using PMS.Application.Features.Purchasing.Common;

namespace PMS.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        // Validation text is only the English DevMessage; users see the translated error code.
        // Pin it so a server running under another UI culture doesn't localize it.
        ValidatorOptions.Global.LanguageManager.Culture = CultureInfo.GetCultureInfo("en");

        var assembly = Assembly.GetExecutingAssembly();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));
        services.AddValidatorsFromAssembly(assembly);
        // Order matters: who may send a request is checked before its validation rules run.
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(AuthorizationBehavior<,>));
        // Desktop edition: changes stop when the trial is over (does nothing on the web edition).
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LicenseBehavior<,>));
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddMemoryCache();
        services.AddScoped<ICurrentUserPermissions, CurrentUserPermissions>();
        services.AddSingleton<IPaginator, Paginator>();
        services.AddScoped<IBusinessTimeZones, BusinessTimeZones>();
        services.AddScoped<ProductVariantSynchronizer>();
        services.AddScoped<SaleLoyalty>();
        services.AddScoped<ReceiptStockPosting>();
        services.AddScoped<InventoryCostAveraging>();
        return services;
    }
}
