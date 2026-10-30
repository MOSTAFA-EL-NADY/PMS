using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.InventoryControl.AdjustStock;

public record AdjustStockCommand(AdjustStockRequest Request) : IRequest<int>;
