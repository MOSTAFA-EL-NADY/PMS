using MediatR;
using PMS.Application.Common.Pagination;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.Purchasing.GetPurchasableVariants;

/// <summary>Active variants for the purchase order item picker, by product name / SKU / barcode, with their cost.</summary>
[RequiresPermission(Permissions.Purchasing.Manage)]
public record GetPurchasableVariantsQuery(string? Search, int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<PurchasableVariantDto>>, IPagedQuery;
