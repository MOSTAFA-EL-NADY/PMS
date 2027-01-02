using MediatR;
using PMS.Admin.Application.Features.Tenants.Common;
using PMS.Application.Common.Interfaces;
using PMS.Domain.Entities;

namespace PMS.Admin.Application.Features.Tenants.GetTenant;

public sealed class GetTenantQueryHandler : IRequestHandler<GetTenantQuery, TenantDetailDto>
{
    private readonly IGenericRepository<Tenant> _tenants;
    private readonly TenantFigures _figures;

    public GetTenantQueryHandler(IGenericRepository<Tenant> tenants, TenantFigures figures)
    {
        _tenants = tenants; _figures = figures;
    }

    public Task<TenantDetailDto> Handle(GetTenantQuery request, CancellationToken ct)
        => _tenants.Query().DetailAsync(request.TenantId, _figures, ct);
}
