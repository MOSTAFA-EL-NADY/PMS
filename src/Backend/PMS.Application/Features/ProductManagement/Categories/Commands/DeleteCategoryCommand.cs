using MediatR;

namespace PMS.Application.Features.ProductManagement.Commands;

public record DeleteCategoryCommand(Guid Id) : IRequest<bool>;
