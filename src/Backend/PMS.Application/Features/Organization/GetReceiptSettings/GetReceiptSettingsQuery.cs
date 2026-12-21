using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Organization.GetReceiptSettings;

/// <summary>
/// What printed receipts and return slips show. Whoever prints one reads it: the till, sales
/// history, returns, and Settings to edit it.
/// </summary>
[RequiresPermission(Permissions.Pos.Sell, Permissions.Returns.Create, Permissions.Sales.ViewAll,
    Permissions.Finance.ReportsSales, Permissions.Admin.SettingsManage)]
public record GetReceiptSettingsQuery : IRequest<ReceiptSettingsDto>;
