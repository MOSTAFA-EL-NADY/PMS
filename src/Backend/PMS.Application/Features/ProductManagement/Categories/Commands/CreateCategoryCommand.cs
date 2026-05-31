using MediatR;

namespace PMS.Application.Features.ProductManagement.Commands;

public record CreateCategoryCommand(string Name) : IRequest<Guid>;
