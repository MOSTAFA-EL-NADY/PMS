using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using PMS.Application.Common.Interfaces;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.Filters;

/// <summary>
/// The endpoint belongs to the web edition only (subscriptions): 404 <c>SUBSCRIPTION.NOT_AVAILABLE</c>
/// on the desktop edition, whose license is a signed file.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class WebOnlyAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        if (context.HttpContext.RequestServices.GetRequiredService<IEditionInfo>().IsDesktop)
            context.Result = new NotFoundObjectResult(ApiResponse<object>.Fail(ErrorCodes.Subscription.NotAvailable,
                "The desktop edition has no subscriptions."));
    }

    public void OnResourceExecuted(ResourceExecutedContext context) { }
}
