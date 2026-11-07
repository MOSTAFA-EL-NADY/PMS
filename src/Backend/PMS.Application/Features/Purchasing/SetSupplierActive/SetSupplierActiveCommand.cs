using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Purchasing.SetSupplierActive;

/// <summary>Activates or deactivates a supplier. Deactivated suppliers stay on their existing orders.</summary>
public record SetSupplierActiveCommand(Guid Id, bool IsActive) : IRequest<SupplierDto>;
