using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.MatchInvoiceImport;

/// <summary>Matches the rows of a supplier's invoice file to the tenant's items, one result per row in order.</summary>
public record MatchInvoiceImportQuery(MatchInvoiceImportRequest Request) : IRequest<List<ImportRowMatchDto>>;
