using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.Commands;

public record SetReorderPointCommand(SetReorderPointRequest Request) : IRequest<int>;
