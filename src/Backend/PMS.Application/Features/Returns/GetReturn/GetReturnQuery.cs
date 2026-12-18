using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Returns.GetReturn;

/// <summary>One return with its lines; null when it doesn't exist (for this tenant).</summary>
[RequiresPermission(Permissions.Returns.Create, Permissions.Sales.ViewAll, Permissions.Finance.ReportsSales)]
public record GetReturnQuery(Guid Id) : IRequest<ReturnDto?>;
