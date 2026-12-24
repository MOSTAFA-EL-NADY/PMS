using MediatR;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Application.Features.ProductManagement.GetLabelSummary;

/// <summary>
/// How many items "Print labels" would list, counted before any is downloaded (regression B06): the
/// ones the Products screen's filters match, and those of them with units on hand at the store.
/// </summary>
[RequiresPermission(Permissions.Catalog.Manage, Permissions.Catalog.PricingManage, Permissions.Purchasing.Manage)]
public record GetLabelSummaryQuery(
    string? Search = null,
    string? Category = null,
    string? Status = null,
    Guid? StoreId = null,
    string? PriceCheck = null,
    DateTime? PriceChangedSince = null) : IRequest<LabelSummaryDto>;
