using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.MatchInvoiceImport;

/// <summary>Matches the rows of a supplier's invoice file to the tenant's items, one result per row in order.</summary>
[RequiresPermission(Permissions.Purchasing.Manage)]
public record MatchInvoiceImportQuery(MatchInvoiceImportRequest Request) : IRequest<List<ImportRowMatchDto>>;
