using Microsoft.EntityFrameworkCore;
using PMS.Domain.Entities;
using PMS.SharedKernel.Dtos;

namespace PMS.Application.Features.Organization.Common;

internal static class ReceiptSettingsQueries
{
    /// <summary>The current tenant's receipt settings, or the defaults if never saved.</summary>
    public static async Task<ReceiptSettings> GetOrDefaultAsync(this IQueryable<ReceiptSettings> settings, CancellationToken ct)
        => await settings.AsNoTracking().FirstOrDefaultAsync(ct) ?? ReceiptSettings.Defaults();

    public static ReceiptSettingsDto ToDto(this ReceiptSettings s, string? businessPhone) => new()
    {
        HeaderNote = s.HeaderNote,
        FooterMessage = s.FooterMessage,
        ShowStoreAddress = s.ShowStoreAddress,
        ShowBusinessPhone = s.ShowBusinessPhone,
        ShowPoints = s.ShowPoints,
        BusinessPhone = businessPhone,
    };
}
