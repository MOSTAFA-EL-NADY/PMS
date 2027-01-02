using Microsoft.EntityFrameworkCore;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Subscriptions.Common;

/// <summary>PMS support's details from the platform settings (empty until the admin fills them).</summary>
public static class SupportInfoReader
{
    public static async Task<SupportInfoDto> ReadAsync(IQueryable<PlatformSettings> settings, CancellationToken ct)
        => await settings
               .Select(s => new SupportInfoDto { Phone = s.SupportPhone, WhatsApp = s.SupportWhatsApp, Email = s.SupportEmail })
               .FirstOrDefaultAsync(ct)
           ?? new SupportInfoDto();
}
