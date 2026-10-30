using MediatR;

namespace PMS.Application.Features.ProductManagement.DeleteCategory;

public record DeleteCategoryCommand(Guid Id) : IRequest<bool>;
