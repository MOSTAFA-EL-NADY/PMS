using MediatR;

namespace PMS.Application.Features.ProductManagement.Commands;

public record RemoveAttributeCommand(Guid CategoryId, string Key) : IRequest<bool>;
