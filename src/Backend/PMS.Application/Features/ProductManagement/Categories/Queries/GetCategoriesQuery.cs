using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.ProductManagement.Queries;

public record GetCategoriesQuery : IRequest<List<CategoryDto>>;
