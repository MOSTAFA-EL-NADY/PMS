using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PMS.Api.Controllers;
using PMS.Api.Desktop;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Licensing;
using Xunit;

namespace PMS.Api.IntegrationTests;

/// <summary>Shared steps of the desktop edition tests.</summary>
internal static class Desktop
{
    public const string OwnerPassword = "Password1!";

    public static async Task WithAsync<T>(Func<T, Task> test) where T : DesktopWebApplicationFactory, new()
    {
        var factory = await DesktopWebApplicationFactory.StartAsync<T>();
        try { await test(factory); }
        finally { await ((IAsyncLifetime)factory).DisposeAsync(); }
    }

    /// <summary>First-run setup (the register screen), signed in as the owner.</summary>
    public static async Task<(HttpClient Client, AuthResultDto Auth, string Email)> SetUpAsync(DesktopWebApplicationFactory factory, string shopName = "محل الأمل")
    {
        var client = factory.CreateClient();
        var email = $"owner-{Guid.NewGuid():N}"[..14] + "@shop.test";
        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            OrganizationName = shopName, Email = email, Password = OwnerPassword, CurrencyCode = "EGP", TimeZone = "Africa/Cairo",
        });
        response.EnsureSuccessStatusCode();
        var auth = (await response.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.Token);
        return (client, auth, email);
    }

    public static async Task<T> DataAsync<T>(HttpResponseMessage response)
    {
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<ApiResponse<T>>())!.Data!;
    }

    public static async Task<ApiError> FailsAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
        Assert.Equal(code, error.Code);
        return error;
    }

    public static string LicenseFor(string activationCode, DateTime? expiresAt = null)
    {
        Assert.True(ActivationCode.TryParse(activationCode, out var code));
        return LicenseFile.Sign(new LicensePayload
        {
            LicenseId = LicenseFile.NewLicenseId(),
            Customer = "محل الأمل",
            Machine = code!.ComponentHashes,
            IssuedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt,
        }, TestLicenseKey.Private);
    }
}

/// <summary>The web edition never shows the desktop module.</summary>
public class DesktopEndpointsOnTheWebTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public DesktopEndpointsOnTheWebTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Status_SaysWeb_AndNeverAsksForSetup()
    {
        var status = await Desktop.DataAsync<DesktopStatusDto>(await _factory.CreateClient().GetAsync("/api/desktop/status"));
        Assert.Equal("Web", status.Edition);
        Assert.False(status.SetupRequired);
        Assert.Equal(LicenseStates.NotNeeded, status.LicenseState);
    }

    [Fact]
    public async Task DesktopOnlyEndpoints_Answer404_OnTheWeb()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        foreach (var path in new[] { "/api/desktop/backups", "/api/desktop/license", "/api/desktop/recovery-key", "/api/desktop/backup-settings" })
            await Desktop.FailsAsync(await client.GetAsync(path), HttpStatusCode.NotFound, ErrorCodes.Desktop.NotAvailable);
        await Desktop.FailsAsync(await client.PostAsync("/api/desktop/backups", null), HttpStatusCode.NotFound, ErrorCodes.Desktop.NotAvailable);
        await Desktop.FailsAsync(await client.PostAsJsonAsync("/api/desktop/recover-password",
            new RecoverPasswordRequest { Email = "a@b.test", RecoveryKey = "x", NewPassword = "Password1!" }),
            HttpStatusCode.NotFound, ErrorCodes.Desktop.NotAvailable);
    }

    [Fact]
    public async Task Health_AnswersWithoutSignIn()
        => Assert.Equal(HttpStatusCode.OK, (await _factory.CreateClient().GetAsync("/health")).StatusCode);
}

/// <summary>The desktop edition: one shop per PC, set up once, served from the same origin.</summary>
public class DesktopSetupTests
{
    [Fact]
    public Task Setup_RunsOnce_ThenRegistrationIsClosed() => Desktop.WithAsync<DesktopWebApplicationFactory>(async factory =>
    {
        var anonymous = factory.CreateClient();
        var before = await Desktop.DataAsync<DesktopStatusDto>(await anonymous.GetAsync("/api/desktop/status"));
        Assert.Equal("Desktop", before.Edition);
        Assert.True(before.SetupRequired);
        Assert.Equal(LicenseStates.Trial, before.LicenseState);

        var (_, auth, _) = await Desktop.SetUpAsync(factory);
        Assert.Equal("محل الأمل", auth.User.TenantName);

        var after = await Desktop.DataAsync<DesktopStatusDto>(await anonymous.GetAsync("/api/desktop/status"));
        Assert.False(after.SetupRequired);

        await Desktop.FailsAsync(await anonymous.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            OrganizationName = "Second shop", Email = "second@shop.test", Password = Desktop.OwnerPassword, CurrencyCode = "EGP",
        }), HttpStatusCode.BadRequest, ErrorCodes.Desktop.SetupAlreadyDone);
    });

    [Fact]
    public Task Subscriptions_AreWebOnly() => Desktop.WithAsync<DesktopWebApplicationFactory>(async factory =>
    {
        var (client, auth, _) = await Desktop.SetUpAsync(factory);
        // No trial, no subscription and no lock: the desktop's license is a signed file.
        Assert.Null(auth.User.Subscription);
        Assert.Null((await client.GetFromJsonAsync<ApiResponse<UserDto>>("/api/auth/me"))!.Data!.Subscription);
        await Desktop.FailsAsync(await client.GetAsync("/api/subscription"), HttpStatusCode.NotFound, ErrorCodes.Subscription.NotAvailable);
        await Desktop.FailsAsync(await factory.CreateClient().GetAsync("/api/public/support"), HttpStatusCode.NotFound, ErrorCodes.Subscription.NotAvailable);
        await Desktop.FailsAsync(await factory.CreateClient().GetAsync("/api/public/plans"), HttpStatusCode.NotFound, ErrorCodes.Subscription.NotAvailable);
    });

    [Fact]
    public Task ForgotPassword_IsRefused_TheRecoveryKeySetsANewOne() => Desktop.WithAsync<DesktopWebApplicationFactory>(async factory =>
    {
        var (client, _, email) = await Desktop.SetUpAsync(factory);
        var anonymous = factory.CreateClient();

        await Desktop.FailsAsync(await anonymous.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { Email = email }),
            HttpStatusCode.BadRequest, ErrorCodes.Desktop.EmailResetUnavailable);

        var key = (await Desktop.DataAsync<RecoveryKeyDto>(await client.GetAsync("/api/desktop/recovery-key"))).Key;
        Assert.Matches("^([A-Z0-9]{4}-){7}[A-Z0-9]{4}$", key);
        // Same key every time it's shown.
        Assert.Equal(key, (await Desktop.DataAsync<RecoveryKeyDto>(await client.GetAsync("/api/desktop/recovery-key"))).Key);

        await Desktop.FailsAsync(await anonymous.PostAsJsonAsync("/api/desktop/recover-password",
            new RecoverPasswordRequest { Email = email, RecoveryKey = "AAAA-BBBB-CCCC-DDDD-EEEE-FFFF-GGGG-HHHH", NewPassword = "NewPassword2!" }),
            HttpStatusCode.BadRequest, ErrorCodes.Desktop.InvalidRecoveryKey);
        await Desktop.FailsAsync(await anonymous.PostAsJsonAsync("/api/desktop/recover-password",
            new RecoverPasswordRequest { Email = "someone-else@shop.test", RecoveryKey = key, NewPassword = "NewPassword2!" }),
            HttpStatusCode.BadRequest, ErrorCodes.Desktop.InvalidRecoveryKey);

        // Typed in lower case without dashes still works.
        var typed = key.Replace("-", string.Empty).ToLowerInvariant();
        Assert.True((await anonymous.PostAsJsonAsync("/api/desktop/recover-password",
            new RecoverPasswordRequest { Email = email, RecoveryKey = typed, NewPassword = "NewPassword2!" })).IsSuccessStatusCode);

        // The old session ended; the new password signs in.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/me")).StatusCode);
        Assert.True((await anonymous.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = "NewPassword2!" })).IsSuccessStatusCode);
    });

    [Fact]
    public Task TheApp_IsServedFromTheSameOrigin_WithAStrictContentSecurityPolicy() => Desktop.WithAsync<DesktopWebApplicationFactory>(async factory =>
    {
        var client = factory.CreateClient();
        foreach (var path in new[] { "/", "/pos", "/settings/backups" })
        {
            var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains(DesktopWebApplicationFactory.IndexMarker, await response.Content.ReadAsStringAsync());
            Assert.Equal(DesktopWeb.ContentSecurityPolicy, response.Headers.GetValues("Content-Security-Policy").Single());
        }
        Assert.Equal("console.log('pms');", await client.GetStringAsync("/app.js"));

        // An unknown API path is a 404, never the app's page.
        var api = await client.GetAsync("/api/no-such-endpoint");
        Assert.Equal(HttpStatusCode.NotFound, api.StatusCode);
        Assert.DoesNotContain(DesktopWebApplicationFactory.IndexMarker, await api.Content.ReadAsStringAsync());
    });

    [Fact]
    public Task OnlyTheOwner_ReachesBackupsLicenseAndLogs() => Desktop.WithAsync<DesktopWebApplicationFactory>(async factory =>
    {
        var (owner, _, _) = await Desktop.SetUpAsync(factory);
        var stores = await Desktop.DataAsync<PagedResult<StoreDto>>(await owner.GetAsync("/api/store"));
        await Desktop.DataAsync<UserSummaryDto>(await owner.PostAsJsonAsync("/api/users", new CreateUserRequest
        {
            Username = "كاشير", Email = "cashier@shop.test", Password = "Temporary1!", Role = "Cashier", StoreId = stores.Items[0].Id,
        }));
        var cashier = factory.CreateClient();
        var first = await Desktop.DataAsync<AuthResultDto>(await cashier.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = "cashier@shop.test", Password = "Temporary1!" }));
        cashier.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", first.Token);
        var changed = await Desktop.DataAsync<AuthResultDto>(await cashier.PutAsJsonAsync("/api/auth/me/password",
            new ChangePasswordRequest { CurrentPassword = "Temporary1!", NewPassword = "Cashier22!" }));
        cashier.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", changed.Token);

        foreach (var path in new[] { "/api/desktop/backups", "/api/desktop/license", "/api/desktop/recovery-key", "/api/desktop/logs/export" })
            await Desktop.FailsAsync(await cashier.GetAsync(path), HttpStatusCode.Forbidden, ErrorCodes.Auth.Forbidden);
    });
}

/// <summary>The license: trial, a signed file for this PC, and what stops when the trial is over.</summary>
public class DesktopLicenseTests
{
    [Fact]
    public Task ALicenseForThisPc_IsAccepted_OthersAreRefused() => Desktop.WithAsync<DesktopWebApplicationFactory>(async factory =>
    {
        var (owner, _, _) = await Desktop.SetUpAsync(factory);
        var trial = await Desktop.DataAsync<LicenseStatusDto>(await owner.GetAsync("/api/desktop/license"));
        Assert.Equal(LicenseStates.Trial, trial.State);
        Assert.True(trial.TrialEndsAt > DateTime.UtcNow.AddDays(13));
        Assert.StartsWith(ActivationCode.Prefix + "-", trial.ActivationCode);

        // Another PC: none of the three parts match.
        var otherPc = ActivationCode.FromComponents(["other-guid", "other-board", "other-disk"]).ToString();
        await Desktop.FailsAsync(await owner.PostAsJsonAsync("/api/desktop/license", new ActivateLicenseRequest { License = Desktop.LicenseFor(otherPc) }),
            HttpStatusCode.BadRequest, ErrorCodes.License.OtherMachine);

        // Changed after signing.
        var genuine = Desktop.LicenseFor(trial.ActivationCode);
        var tampered = genuine[..20] + (genuine[20] == 'A' ? 'B' : 'A') + genuine[21..]; // one letter of the payload
        await Desktop.FailsAsync(await owner.PostAsJsonAsync("/api/desktop/license", new ActivateLicenseRequest { License = tampered }),
            HttpStatusCode.BadRequest, ErrorCodes.License.WrongKey);
        // Signed with another private key (a key pair made after PMS was built).
        using (var otherSeller = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256))
        {
            var foreign = LicenseFile.Sign(new LicensePayload
            {
                LicenseId = LicenseFile.NewLicenseId(), Customer = "محل الأمل",
                Machine = ActivationCode.TryParse(trial.ActivationCode, out var code) ? code!.ComponentHashes : [],
                IssuedAt = DateTime.UtcNow,
            }, otherSeller);
            await Desktop.FailsAsync(await owner.PostAsJsonAsync("/api/desktop/license", new ActivateLicenseRequest { License = foreign }),
                HttpStatusCode.BadRequest, ErrorCodes.License.WrongKey);
        }
        await Desktop.FailsAsync(await owner.PostAsJsonAsync("/api/desktop/license", new ActivateLicenseRequest { License = "this is not a license" }),
            HttpStatusCode.BadRequest, ErrorCodes.License.Invalid);

        await Desktop.FailsAsync(await owner.PostAsJsonAsync("/api/desktop/license",
            new ActivateLicenseRequest { License = Desktop.LicenseFor(trial.ActivationCode, DateTime.UtcNow.AddDays(-1)) }),
            HttpStatusCode.BadRequest, ErrorCodes.License.Expired);

        // As Notepad saves it: a byte-order mark, the text wrapped, Windows line ends.
        var asSaved = "\uFEFF" + genuine[..100] + "\r\n" + genuine[100..] + "\r\n";
        var licensed = await Desktop.DataAsync<LicenseStatusDto>(await owner.PostAsJsonAsync("/api/desktop/license",
            new ActivateLicenseRequest { License = asSaved }));
        Assert.Equal(LicenseStates.Licensed, licensed.State);
        Assert.Equal("محل الأمل", licensed.Customer);
        Assert.Null(licensed.ExpiresAt);
    });

    [Fact]
    public Task WhenTheTrialIsOver_ChangesStop_ButReadingAndTheLicenseStillWork() => Desktop.WithAsync<TrialOverDesktopFactory>(async factory =>
    {
        var (owner, _, _) = await Desktop.SetUpAsync(factory);
        var status = await Desktop.DataAsync<LicenseStatusDto>(await owner.GetAsync("/api/desktop/license"));
        Assert.Equal(LicenseStates.TrialEnded, status.State);
        Assert.False(status.CanChangeData);

        await Desktop.FailsAsync(await owner.PostAsJsonAsync("/api/category", new { name = "عصائر" }),
            HttpStatusCode.Forbidden, ErrorCodes.License.Required);
        // Reading still works, and so do the settings that keep the data safe.
        Assert.True((await owner.GetAsync("/api/category")).IsSuccessStatusCode);
        Assert.True((await owner.PutAsJsonAsync("/api/desktop/backup-settings", new UpdateBackupSettingsRequest { AutomaticDaily = true })).IsSuccessStatusCode);

        var licensed = await Desktop.DataAsync<LicenseStatusDto>(await owner.PostAsJsonAsync("/api/desktop/license",
            new ActivateLicenseRequest { License = Desktop.LicenseFor(status.ActivationCode) }));
        Assert.True(licensed.CanChangeData);
        Assert.True((await owner.PostAsJsonAsync("/api/category", new { name = "عصائر" })).IsSuccessStatusCode);
    });
}

/// <summary>
/// Backups need pg_dump/pg_restore of the same major version as the test server
/// (<c>PMS_TEST_PG_BIN</c>); CI's desktop job runs them (<c>--filter Category=DesktopTools</c>).
/// </summary>
[Trait("Category", "DesktopTools")]
public class DesktopBackupTests
{
    [Fact]
    public Task ABackup_PutsTheShopBack_WithArabicData() => Desktop.WithAsync<DesktopWebApplicationFactory>(async factory =>
    {
        var (owner, _, email) = await Desktop.SetUpAsync(factory);
        Assert.True((await owner.PostAsJsonAsync("/api/category", new { name = "عصائر طازجة" })).IsSuccessStatusCode);

        var backup = await Desktop.DataAsync<BackupDto>(await owner.PostAsync("/api/desktop/backups", null));
        Assert.Equal(BackupKinds.Manual, backup.Kind);
        Assert.True(backup.SizeBytes > 0);
        var list = await Desktop.DataAsync<PagedResult<BackupDto>>(await owner.GetAsync("/api/desktop/backups"));
        Assert.Equal(backup.Name, Assert.Single(list.Items).Name);

        // After the backup: one more category, which the restore takes away again.
        Assert.True((await owner.PostAsJsonAsync("/api/category", new { name = "Later" })).IsSuccessStatusCode);
        Assert.True((await owner.PostAsync($"/api/desktop/backups/{backup.Name}/restore", null)).IsSuccessStatusCode);

        var login = await Desktop.DataAsync<AuthResultDto>(await factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = email, Password = Desktop.OwnerPassword }));
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        var categories = await Desktop.DataAsync<PagedResult<CategoryDto>>(await client.GetAsync("/api/category?pageSize=200"));
        Assert.Contains(categories.Items, c => c.Name == "عصائر طازجة");
        Assert.DoesNotContain(categories.Items, c => c.Name == "Later");

        // The restore backed up what it replaced.
        var after = await Desktop.DataAsync<PagedResult<BackupDto>>(await client.GetAsync("/api/desktop/backups"));
        Assert.Contains(after.Items, b => b.Kind == BackupKinds.BeforeRestore);
    });

    [Fact]
    public Task ABackupFile_OpensOnlyWithItsRecoveryKey_AndBringsTheShopToANewPc() => Desktop.WithAsync<DesktopWebApplicationFactory>(async oldPc =>
    {
        var (owner, _, email) = await Desktop.SetUpAsync(oldPc, "Old PC shop");
        Assert.True((await owner.PostAsJsonAsync("/api/category", new { name = "مشروبات" })).IsSuccessStatusCode);
        var key = (await Desktop.DataAsync<RecoveryKeyDto>(await owner.GetAsync("/api/desktop/recovery-key"))).Key;
        var backup = await Desktop.DataAsync<BackupDto>(await owner.PostAsync("/api/desktop/backups", null));
        var bytes = await File.ReadAllBytesAsync(Path.Combine(oldPc.DataRoot, "backups", backup.Name));

        await Desktop.WithAsync<DesktopWebApplicationFactory>(async newPc =>
        {
            var anonymous = newPc.CreateClient();
            await Desktop.FailsAsync(await anonymous.PostAsync("/api/desktop/setup/restore", Upload(bytes, "WRONG-KEY-0000")),
                HttpStatusCode.BadRequest, ErrorCodes.Desktop.InvalidRecoveryKey);
            await Desktop.FailsAsync(await anonymous.PostAsync("/api/desktop/setup/restore", Upload("not a backup"u8.ToArray(), key)),
                HttpStatusCode.BadRequest, ErrorCodes.Desktop.BackupInvalid);

            Assert.True((await anonymous.PostAsync("/api/desktop/setup/restore", Upload(bytes, key))).IsSuccessStatusCode);
            var status = await Desktop.DataAsync<DesktopStatusDto>(await anonymous.GetAsync("/api/desktop/status"));
            Assert.False(status.SetupRequired);

            // The owner signs in on the new PC, the data is there, and the old key is now this PC's key.
            var login = await Desktop.DataAsync<AuthResultDto>(await anonymous.PostAsJsonAsync("/api/auth/login",
                new LoginRequest { Email = email, Password = Desktop.OwnerPassword }));
            Assert.Equal("Old PC shop", login.User.TenantName);
            var client = newPc.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
            Assert.Equal(key, (await Desktop.DataAsync<RecoveryKeyDto>(await client.GetAsync("/api/desktop/recovery-key"))).Key);
            var categories = await Desktop.DataAsync<PagedResult<CategoryDto>>(await client.GetAsync("/api/category?pageSize=200"));
            Assert.Contains(categories.Items, c => c.Name == "مشروبات");

            // Setup is done: a second restore at setup is refused.
            await Desktop.FailsAsync(await anonymous.PostAsync("/api/desktop/setup/restore", Upload(bytes, key)),
                HttpStatusCode.BadRequest, ErrorCodes.Desktop.SetupAlreadyDone);
        });
    });

    [Fact]
    public Task TheSupportLogs_DownloadAsAZip() => Desktop.WithAsync<DesktopWebApplicationFactory>(async factory =>
    {
        var (owner, _, _) = await Desktop.SetUpAsync(factory);
        var response = await owner.GetAsync("/api/desktop/logs/export");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/zip", response.Content.Headers.ContentType?.MediaType);
        using var zip = new ZipArchive(await response.Content.ReadAsStreamAsync());
        Assert.NotEmpty(zip.Entries);
        Assert.All(zip.Entries, e => Assert.StartsWith("pms-", e.Name));
    });

    private static MultipartFormDataContent Upload(byte[] file, string recoveryKey) => new()
    {
        { new ByteArrayContent(file), DesktopController.BackupField, "shop.pmsbak" },
        { new StringContent(recoveryKey), DesktopController.RecoveryKeyField },
    };
}
