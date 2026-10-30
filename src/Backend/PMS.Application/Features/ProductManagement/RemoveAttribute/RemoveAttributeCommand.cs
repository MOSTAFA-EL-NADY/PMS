using MediatR;

namespace PMS.Application.Features.ProductManagement.RemoveAttribute;

public record RemoveAttributeCommand(Guid CategoryId, string Key) : IRequest<bool>;
