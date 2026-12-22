using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Organization.GetStoreTotals;

/// <summary>
/// The stores screen's cards (all, active, active warehouses), counted in the database over every
/// branch of the tenant, so they never depend on which rows the screen has loaded.
/// </summary>
[RequiresPermission(Permissions.Admin.StoresManage)]
public record GetStoreTotalsQuery : IRequest<StoreTotalsDto>;
