using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.SalesAndPos.Queries;

/// <summary>Exact lookup by barcode or SKU (what a scanner or a typed code produces).</summary>
public record ScanPosItemQuery(Guid StoreId, string Code) : IRequest<PosItemDto>;
