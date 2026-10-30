using MediatR;

namespace PMS.Application.Features.ProductManagement.SetPrimaryProductMedia;

public record SetPrimaryProductMediaCommand(Guid MediaId) : IRequest<bool>;
