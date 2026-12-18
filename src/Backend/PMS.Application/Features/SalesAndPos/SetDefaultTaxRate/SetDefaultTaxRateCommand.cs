using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.SetDefaultTaxRate;

/// <summary>Creates or updates the tenant's single default tax rate (applied to every sale line).</summary>
[RequiresPermission(Permissions.Admin.SettingsManage)]
public record SetDefaultTaxRateCommand(SetDefaultTaxRateRequest Request) : IRequest<TaxRateDto>;
