using MediatR;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.Queries;

/// <summary>
/// Stores for the current tenant, alphabetical. Defaults to active-only so that
/// store pickers (inventory, transfers, POS) never offer a deactivated store;
/// the management screen passes <c>IncludeInactive: true</c>.
/// </summary>
public record GetStoresQuery(bool IncludeInactive = false) : IRequest<List<StoreDto>>;
