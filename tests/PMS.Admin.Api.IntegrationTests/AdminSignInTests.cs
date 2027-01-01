using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using PMS.Domain.Entities;
using PMS.Domain.Platform;

namespace PMS.Admin.Api.IntegrationTests;

/// <summary>Signing in to the admin API: password, then the authenticator code; set up the first time.</summary>
public class AdminSignInTests : IClassFixture<AdminApiFactory>
{
    private readonly AdminApiFactory _factory;

    public AdminSignInTests(AdminApiFactory factory) => _factory = factory;

    [Fact]
    public async Task FirstSignIn_SetsUpTwoFactor_ThenOpensTheSession()
    {
        var email = await _factory.CreateAdminAsync();
        var step = await AdminApi.LoginAsync(_factory.CreateClient(), email, AdminApiFactory.Password);
        Assert.Equal("totpSetup", step.Next);

        // The step token opens nothing but the setup.
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.ClientWith(step.StepToken).GetAsync("/api/auth/me")).StatusCode);
        var verify = await _factory.ClientWith(step.StepToken).PostAsJsonAsync("/api/auth/totp", new { code = "123456" });
        Assert.Equal(HttpStatusCode.Unauthorized, verify.StatusCode);

        var setup = await AdminApi.DataAsync<TotpSetup>(await _factory.ClientWith(step.StepToken).PostAsync("/api/auth/totp/setup", null));
        Assert.StartsWith("data:image/png;base64,", setup.QrCode);
        Assert.Equal("PMS Admin", setup.Issuer);

        var wrong = await _factory.ClientWith(step.StepToken).PostAsJsonAsync("/api/auth/totp/setup/confirm", new { code = "000000" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal("PLATFORM.TOTP_INVALID", await AdminApi.ErrorCodeAsync(wrong));

        // Typed the way the app shows it, with a space in the middle.
        var code = _factory.CodeFor(setup.ManualKey);
        var session = await AdminApi.DataAsync<Session>(await _factory.ClientWith(step.StepToken)
            .PostAsJsonAsync("/api/auth/totp/setup/confirm", new { code = code[..3] + " " + code[3..] }));
        var me = await AdminApi.DataAsync<Profile>(await _factory.ClientWith(session.Token).GetAsync("/api/auth/me"));
        Assert.Equal(email, me.Email);
        Assert.Equal("أدمن المنصة", me.Name);

        await _factory.WithDbAsync(async db =>
        {
            var admin = await db.PlatformAdmins.SingleAsync(a => a.Email == email);
            // Kept encrypted, never as the key the app was given.
            Assert.NotNull(admin.TotpSecret);
            Assert.DoesNotContain(setup.ManualKey.Replace(" ", string.Empty), admin.TotpSecret);
            Assert.Null(admin.PendingTotpSecret);
            var actions = await db.PlatformAuditLog.Where(e => e.TargetId == admin.Id).Select(e => e.Action).ToListAsync();
            Assert.Contains(PlatformAuditActions.AdminCreated, actions);
            Assert.Contains(PlatformAuditActions.TotpEnabled, actions);
            Assert.Contains(PlatformAuditActions.SignedIn, actions);
        });
    }

    [Fact]
    public async Task LaterSignIns_AskForTheCode_AndEachCodeWorksOnce()
    {
        var (_, key, email) = await _factory.SignInFirstTimeAsync();

        var step = await AdminApi.LoginAsync(_factory.CreateClient(), email, AdminApiFactory.Password);
        Assert.Equal("totpVerify", step.Next);
        // A verify token can't start another setup.
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await _factory.ClientWith(step.StepToken).PostAsync("/api/auth/totp/setup", null)).StatusCode);

        // The code that finished the setup was already used.
        var reused = await _factory.ClientWith(step.StepToken).PostAsJsonAsync("/api/auth/totp", new { code = _factory.CodeFor(key) });
        Assert.Equal("PLATFORM.TOTP_INVALID", await AdminApi.ErrorCodeAsync(reused));

        _factory.NextCodeWindow();
        var code = _factory.CodeFor(key);
        var session = await AdminApi.DataAsync<Session>(await _factory.ClientWith(step.StepToken).PostAsJsonAsync("/api/auth/totp", new { code }));
        Assert.Equal(HttpStatusCode.OK, (await _factory.ClientWith(session.Token).GetAsync("/api/auth/me")).StatusCode);

        // The same code once more, with a fresh password step: refused.
        var again = await AdminApi.LoginAsync(_factory.CreateClient(), email, AdminApiFactory.Password);
        var replay = await _factory.ClientWith(again.StepToken).PostAsJsonAsync("/api/auth/totp", new { code });
        Assert.Equal("PLATFORM.TOTP_INVALID", await AdminApi.ErrorCodeAsync(replay));
    }

    [Fact]
    public async Task WrongPasswords_PauseSignIn_AndTheRightOneSaysSo()
    {
        var email = await _factory.CreateAdminAsync();
        for (var i = 0; i < 5; i++)
        {
            var wrong = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = "not-it-at-all" });
            Assert.Equal("AUTH.INVALID_CREDENTIALS", await AdminApi.ErrorCodeAsync(wrong));
        }

        var locked = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = AdminApiFactory.Password });
        Assert.Equal(HttpStatusCode.BadRequest, locked.StatusCode);
        Assert.Equal("PLATFORM.ACCOUNT_LOCKED", await AdminApi.ErrorCodeAsync(locked));

        _factory.Clock.Advance(TimeSpan.FromMinutes(16));
        var step = await AdminApi.LoginAsync(_factory.CreateClient(), email, AdminApiFactory.Password);
        Assert.Equal("totpSetup", step.Next);
    }

    [Fact]
    public async Task WrongCodes_PauseSignIn_Too()
    {
        var (_, key, email) = await _factory.SignInFirstTimeAsync();
        var step = await AdminApi.LoginAsync(_factory.CreateClient(), email, AdminApiFactory.Password);
        var wrongCode = _factory.CodeFor(key) == "111111" ? "222222" : "111111";
        for (var i = 0; i < 5; i++)
            await _factory.ClientWith(step.StepToken).PostAsJsonAsync("/api/auth/totp", new { code = wrongCode });

        _factory.NextCodeWindow();
        var right = await _factory.ClientWith(step.StepToken).PostAsJsonAsync("/api/auth/totp", new { code = _factory.CodeFor(key) });
        Assert.Equal("PLATFORM.ACCOUNT_LOCKED", await AdminApi.ErrorCodeAsync(right));
    }

    [Fact]
    public async Task UnknownEmail_GetsTheSameAnswerAsAWrongPassword_AndTheEmailIsNeverLogged()
    {
        var email = $"nobody-{Guid.NewGuid():N}@pms.test";
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = "whatever-1" });
        Assert.Equal("AUTH.INVALID_CREDENTIALS", await AdminApi.ErrorCodeAsync(response));

        var (_, _, admin) = await _factory.SignInFirstTimeAsync();
        var text = string.Join("\n", _factory.Logs.All.Select(CapturedLogs.Text));
        Assert.DoesNotContain(email, text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(admin, text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(AdminApiFactory.Password, text);
    }

    [Fact]
    public async Task ATokenFromAnotherKey_IsRefused()
    {
        var (token, _, _) = await _factory.SignInFirstTimeAsync();
        var handler = new JwtSecurityTokenHandler();
        var original = handler.ReadJwtToken(token);

        // Same claims, same issuer: signed with the shops' key instead of the admin's.
        var forged = new JwtSecurityToken(original.Issuer, original.Audiences.First(), original.Claims.Where(c => c.Type is not ("exp" or "aud" or "iss")),
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(AdminApiFactory.OtherKey)), SecurityAlgorithms.HmacSha256));
        var response = await _factory.ClientWith(handler.WriteToken(forged)).GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

        // A shop user's token (tenant claim, the shops' issuer) from another key: refused too.
        var shop = new JwtSecurityToken("PMS", "PMS", [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()), new Claim("tenantId", Guid.NewGuid().ToString())],
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(AdminApiFactory.OtherKey)), SecurityAlgorithms.HmacSha256));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.ClientWith(handler.WriteToken(shop)).GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task ChangingThePassword_EndsOtherSessions()
    {
        var (token, _, email) = await _factory.SignInFirstTimeAsync();

        var wrong = await _factory.ClientWith(token).PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = "not-the-one", newPassword = "Brand-New-2" });
        Assert.Equal("AUTH.WRONG_PASSWORD", await AdminApi.ErrorCodeAsync(wrong));

        var same = await _factory.ClientWith(token).PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = AdminApiFactory.Password, newPassword = AdminApiFactory.Password });
        Assert.Equal("AUTH.PASSWORD_UNCHANGED", await AdminApi.ErrorCodeAsync(same));

        var session = await AdminApi.DataAsync<Session>(await _factory.ClientWith(token).PostAsJsonAsync("/api/auth/change-password",
            new { currentPassword = AdminApiFactory.Password, newPassword = "Brand-New-2" }));

        var old = await _factory.ClientWith(token).GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, old.StatusCode);
        Assert.Equal("AUTH.SESSION_CHANGED", await AdminApi.ErrorCodeAsync(old));
        Assert.Equal(HttpStatusCode.OK, (await _factory.ClientWith(session.Token).GetAsync("/api/auth/me")).StatusCode);
        await AdminApi.LoginAsync(_factory.CreateClient(), email, "Brand-New-2");
    }

    [Fact]
    public async Task ADisabledAdmin_IsSignedOut_AndCantSignIn()
    {
        var (token, _, email) = await _factory.SignInFirstTimeAsync();
        await _factory.WithDbAsync(db => db.PlatformAdmins.Where(a => a.Email == email)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.IsActive, false)));

        var me = await _factory.ClientWith(token).GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);
        Assert.Equal("AUTH.USER_DISABLED", await AdminApi.ErrorCodeAsync(me));
        var login = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password = AdminApiFactory.Password });
        Assert.Equal("AUTH.USER_DISABLED", await AdminApi.ErrorCodeAsync(login));
    }

    [Fact]
    public async Task NoToken_IsRefused() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/auth/me")).StatusCode);
}
