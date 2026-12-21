using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.UpdatePosSettings;

/// <summary>
/// Saves the tenant's manual discount limit. Sales already made keep their discounts. Card and
/// wallet are switched by <c>UpdatePaymentMethodsCommand</c>, so this leaves them as they are.
/// </summary>
[RequiresPermission(Permissions.Admin.SettingsManage)]
public record UpdatePosSettingsCommand(UpdatePosSettingsRequest Request) : IRequest<PosSettingsDto>;
