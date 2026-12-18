using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.LookupPurchasableVariant;

/// <summary>The active item a scanned or typed code names, for a purchase invoice line.</summary>
[RequiresPermission(Permissions.Purchasing.Manage)]
public record LookupPurchasableVariantQuery(string Code) : IRequest<PurchasableVariantDto>;
