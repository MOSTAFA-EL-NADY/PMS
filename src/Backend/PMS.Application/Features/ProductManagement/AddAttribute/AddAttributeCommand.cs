using MediatR;

namespace PMS.Application.Features.ProductManagement.AddAttribute;

public record AddAttributeCommand(Guid CategoryId, string Key, string Label) : IRequest<bool>;
