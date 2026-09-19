using MediatR;

namespace PMS.Application.Features.ProductManagement.Commands;

public record SetPrimaryProductMediaCommand(Guid MediaId) : IRequest<bool>;
