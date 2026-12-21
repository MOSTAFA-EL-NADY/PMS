using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Organization.UpdateReceiptSettings;

/// <summary>Saves what printed receipts and return slips show. Receipts printed before keep what they said.</summary>
[RequiresPermission(Permissions.Admin.SettingsManage)]
public record UpdateReceiptSettingsCommand(UpdateReceiptSettingsRequest Request) : IRequest<ReceiptSettingsDto>;
