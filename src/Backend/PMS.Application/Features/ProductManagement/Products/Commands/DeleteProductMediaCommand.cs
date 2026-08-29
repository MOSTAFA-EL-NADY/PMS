using MediatR;

namespace PMS.Application.Features.ProductManagement.Commands;

public record DeleteProductMediaCommand(Guid MediaId) : IRequest<bool>;
