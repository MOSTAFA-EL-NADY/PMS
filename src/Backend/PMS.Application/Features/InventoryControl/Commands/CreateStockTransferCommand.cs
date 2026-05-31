using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.Commands;

public record CreateStockTransferCommand(CreateTransferRequest Request) : IRequest<Guid>;
