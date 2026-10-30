using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.CreateStockTransfer;

public record CreateStockTransferCommand(CreateTransferRequest Request) : IRequest<Guid>;
