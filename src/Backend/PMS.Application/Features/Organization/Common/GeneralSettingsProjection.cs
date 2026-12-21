using System.Linq.Expressions;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.Common;

/// <summary>Settings → General as the API sends it, from one tenant row (shared by the read and every save).</summary>
public static class GeneralSettingsProjection
{
    public static readonly Expression<Func<Tenant, GeneralSettingsDto>> ToDto = t => new GeneralSettingsDto
    {
        BusinessName = t.Name,
        ContactPhone = t.ContactPhone,
        CurrencyCode = t.CurrencyCode,
        TimeZone = t.TimeZone,
    };

    private static readonly Func<Tenant, GeneralSettingsDto> Compiled = ToDto.Compile();

    /// <summary>The same shape for a tenant already loaded (after a save).</summary>
    public static GeneralSettingsDto From(Tenant tenant) => Compiled(tenant);
}
