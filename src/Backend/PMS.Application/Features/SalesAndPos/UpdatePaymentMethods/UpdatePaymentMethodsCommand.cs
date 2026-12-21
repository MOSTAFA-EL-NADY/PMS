using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.UpdatePaymentMethods;

/// <summary>
/// Turns card and wallet payments on or off for the whole business (Settings → Payment methods).
/// Cash is always on. Sales already made keep their payments.
/// </summary>
[RequiresPermission(Permissions.Admin.SettingsManage)]
public record UpdatePaymentMethodsCommand(UpdatePaymentMethodsRequest Request) : IRequest<PosSettingsDto>;
