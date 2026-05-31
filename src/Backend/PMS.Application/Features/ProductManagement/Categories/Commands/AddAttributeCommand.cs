using MediatR;

namespace PMS.Application.Features.ProductManagement.Commands;

public record AddAttributeCommand(Guid CategoryId, string Key, string Label) : IRequest<bool>;
