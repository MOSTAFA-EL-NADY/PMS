using MediatR;

namespace PMS.Application.Features.ProductManagement.DeleteProduct;

/// <summary>Soft-deletes (deactivates) a product and its variants.</summary>
public record DeleteProductCommand(Guid Id) : IRequest<bool>;
