using MediatR;
using PMS.Application.Common.Interfaces;
using PMS.Application.Common.Pagination;
using PMS.Domain.Entities;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.GetCategories;

public class GetCategoriesQueryHandler : IRequestHandler<GetCategoriesQuery, PagedResult<CategoryDto>>
{
    private readonly IGenericRepository<Category> _categories;
    private readonly IPaginator _paginator;

    public GetCategoriesQueryHandler(IGenericRepository<Category> categories, IPaginator paginator)
    {
        _categories = categories;
        _paginator = paginator;
    }

    public Task<PagedResult<CategoryDto>> Handle(GetCategoriesQuery request, CancellationToken ct)
    {
        var categories = _categories.Query()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Attributes = c.Attributes
                    .OrderBy(a => a.Label)
                    .Select(a => new AttributeDto { Key = a.Key, Label = a.Label })
                    .ToList()
            });

        return _paginator.PaginateAsync(categories, request, ct);
    }
}
