using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.LookupPurchasableVariant;

/// <summary>The active item a scanned or typed code names, for a purchase invoice line.</summary>
public record LookupPurchasableVariantQuery(string Code) : IRequest<PurchasableVariantDto>;
