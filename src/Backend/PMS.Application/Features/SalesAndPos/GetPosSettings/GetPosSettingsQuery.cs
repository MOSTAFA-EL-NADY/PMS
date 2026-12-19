using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.GetPosSettings;

/// <summary>The tenant's till rules: the till needs them to sell, Settings to edit them.</summary>
[RequiresPermission(Permissions.Pos.Sell, Permissions.Admin.SettingsManage)]
public record GetPosSettingsQuery : IRequest<PosSettingsDto>;
