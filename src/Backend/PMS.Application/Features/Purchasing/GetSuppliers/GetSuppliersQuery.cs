using MediatR;
using PMS.Application.Common.Pagination;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.GetSuppliers;

/// <summary>
/// Suppliers by name. <paramref name="Search"/> matches name, contact, email or phone in any
/// language; <paramref name="IsActive"/> null means both.
/// </summary>
public record GetSuppliersQuery(string? Search, bool? IsActive, int Page = Paging.FirstPage, int PageSize = Paging.DefaultPageSize)
    : IRequest<PagedResult<SupplierDto>>, IPagedQuery;
