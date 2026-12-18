using FluentValidation;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using PMS.Application.Common.Behaviors;
using PMS.Application.Common.Inventory;
using PMS.Application.Common.Loyalty;
using PMS.Application.Common.Pagination;
using PMS.Application.Features.ProductManagement.Common;
using PMS.Application.Features.Purchasing.Common;
using System.Globalization;
using System.Reflection;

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
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        services.AddSingleton<IPaginator, Paginator>();
        services.AddScoped<ProductVariantSynchronizer>();
        services.AddScoped<SaleLoyalty>();
        services.AddScoped<ReceiptStockPosting>();
        services.AddScoped<InventoryCostAveraging>();
        return services;
    }
}
