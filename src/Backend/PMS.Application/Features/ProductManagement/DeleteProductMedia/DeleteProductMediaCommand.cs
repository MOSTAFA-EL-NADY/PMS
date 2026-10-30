using MediatR;

namespace PMS.Application.Features.ProductManagement.DeleteProductMedia;

public record DeleteProductMediaCommand(Guid MediaId) : IRequest<bool>;
