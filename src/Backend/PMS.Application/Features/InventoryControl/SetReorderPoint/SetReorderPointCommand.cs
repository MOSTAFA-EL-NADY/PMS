using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.SetReorderPoint;

public record SetReorderPointCommand(SetReorderPointRequest Request) : IRequest<int>;
