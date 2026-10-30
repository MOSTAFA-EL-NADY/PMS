using MediatR;

namespace PMS.Application.Features.ProductManagement.CreateCategory;

public record CreateCategoryCommand(string Name) : IRequest<Guid>;
