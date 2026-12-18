using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.SalesAndPos.GetSalesOrder;

/// <summary>One sale with lines and payments (receipt / success screen).</summary>
[RequiresPermission(Permissions.Pos.Sell, Permissions.Sales.ViewAll, Permissions.Returns.Create, Permissions.Finance.ReportsSales)]
public record GetSalesOrderQuery(Guid Id) : IRequest<SalesOrderDto?>;
