using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using PMS.Application.Common.Desktop;
using PMS.Application.Common.Exceptions;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Licensing;
using PMS.SharedKernel.Settings;

namespace PMS.Infrastructure.Desktop;

/// <summary>The key licenses are checked with. Tests swap in their own; the app uses the embedded one.</summary>
public interface ILicensePublicKey
{
    ECDsa Key { get; }
}

/// <summary>The seller's public key compiled into PMS (<see cref="PmsLicenseKey"/>).</summary>
public sealed class EmbeddedLicensePublicKey : ILicensePublicKey
{
    public ECDsa Key { get; } = LicenseFile.ImportPem(PmsLicenseKey.PublicPem);
}

/// <summary>
/// Desktop license: a license file for this PC (2 of its 3 parts must match), or else a trial of
/// <see cref="DesktopSettings.TrialDays"/> days from the day the shop was set up. Setting the clock
/// back doesn't restart the trial (the latest time seen is kept). The answer is cached a minute.
/// </summary>
public sealed class LicenseService : ILicenseService
{
    public const string CacheKey = "desktop-license-status";
    public const string LicenseFileName = "license.lic";
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan LastSeenStep = TimeSpan.FromHours(1);

    private readonly DesktopSettings _settings;
    private readonly ILicensePublicKey _publicKey;
    private readonly IMachineFingerprint _machine;
    private readonly DesktopConfigStore _config;
    private readonly IServiceScopeFactory _scopes;
    private readonly IMemoryCache _cache;

    public LicenseService(DesktopSettings settings, ILicensePublicKey publicKey, IMachineFingerprint machine,
        DesktopConfigStore config, IServiceScopeFactory scopes, IMemoryCache cache)
    {
        _settings = settings; _publicKey = publicKey; _machine = machine; _config = config; _scopes = scopes; _cache = cache;
    }

    private string LicensePath => Path.Combine(_settings.Folder(DesktopSettings.ConfigFolder), LicenseFileName);

    public async Task<LicenseStatusDto> GetStatusAsync(CancellationToken ct)
    {
        if (_cache.TryGetValue(CacheKey, out LicenseStatusDto? cached) && cached is not null)
            return cached;
        var status = await ComputeAsync(ct);
        _cache.Set(CacheKey, status, CacheFor);
        return status;
    }

    public async Task<LicenseStatusDto> ActivateAsync(string licenseText, CancellationToken ct)
    {
        var check = LicenseFile.Check(licenseText, _publicKey.Key);
        if (check.Outcome == LicenseCheck.WrongKey)
            throw new BusinessRuleException(ErrorCodes.License.WrongKey, "The license was not signed with the key built into this PMS, or it was changed after signing.");
        var payload = check.Payload;
        if (payload is null || payload.Edition != LicenseRules.DesktopEdition)
            throw new BusinessRuleException(ErrorCodes.License.Invalid, "Not a PMS license file.");
        if (!LicenseRules.FitsMachine(payload, _machine.Current()))
            throw new BusinessRuleException(ErrorCodes.License.OtherMachine, "The license was issued for another PC.");
        if (payload.ExpiresAt is { } expires && Now() > expires)
            throw new BusinessRuleException(ErrorCodes.License.Expired, "The license has expired.", ("expiresAt", expires));

        Directory.CreateDirectory(Path.GetDirectoryName(LicensePath)!);
        await File.WriteAllTextAsync(LicensePath, LicenseFile.Clean(licenseText)!, ct);
        _cache.Remove(CacheKey);
        return await GetStatusAsync(ct);
    }

    private async Task<LicenseStatusDto> ComputeAsync(CancellationToken ct)
    {
        var now = Now();
        var code = _machine.Current();
        var status = new LicenseStatusDto { ActivationCode = code.ToString() };

        var payload = File.Exists(LicensePath)
            ? LicenseFile.Verify(await File.ReadAllTextAsync(LicensePath, ct), _publicKey.Key)
            : null;
        if (payload is not null && payload.Edition == LicenseRules.DesktopEdition && LicenseRules.FitsMachine(payload, code))
        {
            status.Customer = payload.Customer;
            status.LicenseId = payload.LicenseId;
            status.IssuedAt = payload.IssuedAt;
            status.ExpiresAt = payload.ExpiresAt;
            status.State = payload.ExpiresAt is { } expires && now > expires ? LicenseStates.Expired : LicenseStates.Licensed;
        }
        else
        {
            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var setUpAt = await db.Tenants.AsNoTracking().OrderBy(t => t.CreatedAt).Select(t => (DateTime?)t.CreatedAt).FirstOrDefaultAsync(ct);
            // Not set up yet: the trial hasn't started.
            status.TrialEndsAt = (setUpAt ?? now).AddDays(_settings.TrialDays);
            status.State = now < status.TrialEndsAt ? LicenseStates.Trial : LicenseStates.TrialEnded;
        }

        status.CanChangeData = LicenseStates.CanChangeData(status.State);
        return status;
    }

    /// <summary>The clock, never earlier than the latest time this PC has already seen.</summary>
    private DateTime Now()
    {
        var utcNow = DateTime.UtcNow;
        var lastSeen = _config.Read(c => c.LastSeenUtc);
        if (lastSeen is null || utcNow - lastSeen.Value > LastSeenStep)
            _config.Update(c => c.LastSeenUtc = utcNow);
        return lastSeen is { } seen && seen > utcNow ? seen : utcNow;
    }
}
