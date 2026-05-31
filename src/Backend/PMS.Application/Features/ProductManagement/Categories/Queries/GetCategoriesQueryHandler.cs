using MediatR;
using Microsoft.EntityFrameworkCore;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Queries;

public class GetCategoriesQueryHandler : IRequestHandler<GetCategoriesQuery, List<CategoryDto>>
{
    private readonly IGenericRepository<Category> _categories;

    public GetCategoriesQueryHandler(IGenericRepository<Category> categories) => _categories = categories;

    public async Task<List<CategoryDto>> Handle(GetCategoriesQuery request, CancellationToken ct)
    {
        return await _categories.Query()
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Attributes = c.Attributes
                    .OrderBy(a => a.Label)
                    .Select(a => new AttributeDto { Key = a.Key, Label = a.Label })
                    .ToList()
            })
            .ToListAsync(ct);
    }
}
