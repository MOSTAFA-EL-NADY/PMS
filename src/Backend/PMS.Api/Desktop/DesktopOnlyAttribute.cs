using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PMS.Application.Common.Interfaces;
using PMS.SharedKernel.Common;

namespace PMS.Api.Desktop;

/// <summary>The endpoint exists only on the desktop edition: the web edition answers 404 <c>DESKTOP.NOT_AVAILABLE</c>.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class DesktopOnlyAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (!context.HttpContext.RequestServices.GetRequiredService<IEditionInfo>().IsDesktop)
            context.Result = new NotFoundObjectResult(ApiResponse<object>.Fail(ErrorCodes.Desktop.NotAvailable,
                "Only the desktop edition has this."));
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
