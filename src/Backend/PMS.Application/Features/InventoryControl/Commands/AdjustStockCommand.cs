using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.Commands;

public record AdjustStockCommand(AdjustStockRequest Request) : IRequest<int>;
