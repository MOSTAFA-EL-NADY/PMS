using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// "Forgot password" end to end, with emails written to the factory's mail folder: the link resets
/// the password once, ends older sessions, works only while it is the newest and unexpired, and the
/// request answers the same whether or not the account exists.
/// </summary>
public class PasswordResetTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string NewPassword = "Brand-New-5678";
    private readonly CustomWebApplicationFactory _factory;

    public PasswordResetTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Mail(string To, string Subject, string Language, string Text, string Html, DateTime SentAt);

    private IReadOnlyList<Mail> MailsTo(string email)
    {
        if (!Directory.Exists(_factory.MailDirectory)) return [];
        return Directory.GetFiles(_factory.MailDirectory, "*.json").Order()
            .Select(f => JsonSerializer.Deserialize<Mail>(File.ReadAllText(f), new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!)
            .Where(m => m.To == email)
            .OrderBy(m => m.SentAt)
            .ToList();
    }

    /// <summary>The token in the newest email's link.</summary>
    private string TokenFrom(Mail mail)
    {
        var start = mail.Text.IndexOf(CustomWebApplicationFactory.PublicUrl + "/reset-password?token=", StringComparison.Ordinal);
        Assert.True(start >= 0, mail.Text);
        var token = mail.Text[(start + (CustomWebApplicationFactory.PublicUrl + "/reset-password?token=").Length)..].Split('\n')[0].Trim();
        return Uri.UnescapeDataString(token);
    }

    /// <summary>A throwaway temporary password, generated per run (never a real credential).</summary>
    private static string TemporaryPassword() => $"Temp-{Guid.NewGuid():N}";

    private Task<HttpResponseMessage> ForgotAsync(string email)
        => _factory.CreateClient().PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { Email = email });

    private Task<HttpResponseMessage> ResetAsync(string token, string password = NewPassword)
        => _factory.CreateClient().PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordWithTokenRequest { Token = token, NewPassword = password });

    private Task<HttpResponseMessage> LoginAsync(string email, string password)
        => _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = password });

    private static async Task<ApiError> FailsAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.Equal(status, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();
        Assert.Equal(code, error.Code);
        return error;
    }

    private async Task SetAsync(string email, Action<PMS.Domain.Entities.User> change)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        change(await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Email == email));
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task ForgotPassword_EmailsALink_ThatResetsThePasswordOnce_AndEndsOldSessions()
    {
        var (owner, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var email = auth.User.Email;

        // The email typed with other casing and spaces still finds the account.
        var forgot = await ForgotAsync("  " + email.ToUpperInvariant() + " ");
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);
        var mail = Assert.Single(MailsTo(email));
        Assert.Equal("Reset your password", mail.Subject);
        Assert.Contains("30 minutes", mail.Text);
        var token = TokenFrom(mail);
        Assert.Contains(Uri.EscapeDataString(token), mail.Html);

        Assert.Equal(HttpStatusCode.OK, (await ResetAsync(token)).StatusCode);

        // The new password signs in, the old one doesn't, and the token from before is ended.
        Assert.True((await LoginAsync(email, NewPassword)).IsSuccessStatusCode);
        await FailsAsync(await LoginAsync(email, "Password1!"), HttpStatusCode.BadRequest, ErrorCodes.Auth.InvalidCredentials);
        await FailsAsync(await owner.GetAsync("/api/auth/me"), HttpStatusCode.Unauthorized, ErrorCodes.Auth.SessionChanged);

        // Once only.
        await FailsAsync(await ResetAsync(token, "Another-9999"), HttpStatusCode.BadRequest, ErrorCodes.Auth.ResetTokenInvalid);
    }

    [Fact]
    public async Task AnEmailedLink_StopsWorking_WhenThePasswordIsChangedOrAnAdminSetsATemporaryOne()
    {
        var (owner, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        // The owner asks for a link, then changes the password in the app: the link is ended.
        Assert.Equal(HttpStatusCode.OK, (await ForgotAsync(auth.User.Email)).StatusCode);
        var ownersLink = TokenFrom(MailsTo(auth.User.Email).Last());
        (await owner.PutAsJsonAsync("/api/auth/me/password",
            new ChangePasswordRequest { CurrentPassword = "Password1!", NewPassword = NewPassword })).EnsureSuccessStatusCode();
        await FailsAsync(await ResetAsync(ownersLink, "Another-9999"), HttpStatusCode.BadRequest, ErrorCodes.Auth.ResetTokenInvalid);

        // A cashier asks for a link, then the owner gives them a temporary password: the link is ended.
        var admin = await LoginAsync(auth.User.Email, NewPassword);
        var token = (await admin.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!.Token;
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        var email = $"cashier-{Guid.NewGuid():N}@test.com";
        var created = await client.PostAsJsonAsync("/api/users", new CreateUserRequest
        {
            Username = "كاشير", Email = email, Password = TemporaryPassword(), Role = "Cashier",
            StoreId = (await PosTestData.MainStoreIdAsync(client)),
        });
        Assert.True(created.IsSuccessStatusCode, await created.Content.ReadAsStringAsync());
        var cashier = (await created.Content.ReadFromJsonAsync<ApiResponse<UserSummaryDto>>())!.Data!;
        Assert.Equal(HttpStatusCode.OK, (await ForgotAsync(email)).StatusCode);
        var cashiersLink = TokenFrom(MailsTo(email).Last());
        (await client.PostAsJsonAsync($"/api/users/{cashier.Id}/reset-password", new ResetPasswordRequest { Password = TemporaryPassword() }))
            .EnsureSuccessStatusCode();
        await FailsAsync(await ResetAsync(cashiersLink), HttpStatusCode.BadRequest, ErrorCodes.Auth.ResetTokenInvalid);
    }

    [Fact]
    public async Task ForgotPassword_AnswersTheSame_ForAnUnknownOrDisabledAccount_AndSendsNothing()
    {
        var unknown = $"nobody-{Guid.NewGuid():N}@test.com";
        var forUnknown = await ForgotAsync(unknown);
        Assert.Equal(HttpStatusCode.OK, forUnknown.StatusCode);
        Assert.Empty(MailsTo(unknown));

        var (_, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await SetAsync(auth.User.Email, u => u.IsActive = false);
        var forDisabled = await ForgotAsync(auth.User.Email);
        Assert.Equal(HttpStatusCode.OK, forDisabled.StatusCode);
        Assert.Empty(MailsTo(auth.User.Email));
        Assert.Equal(await forUnknown.Content.ReadAsStringAsync(), await forDisabled.Content.ReadAsStringAsync());

        await FailsAsync(await ForgotAsync("not-an-email"), HttpStatusCode.BadRequest, ErrorCodes.Validation.Email);
    }

    [Fact]
    public async Task OnlyTheNewestUnexpiredLink_Works()
    {
        var (_, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var email = auth.User.Email;
        await ForgotAsync(email);
        await ForgotAsync(email);
        var mails = MailsTo(email);
        Assert.Equal(2, mails.Count);
        var (older, newer) = (TokenFrom(mails[0]), TokenFrom(mails[1]));

        await FailsAsync(await ResetAsync(older), HttpStatusCode.BadRequest, ErrorCodes.Auth.ResetTokenInvalid);
        await FailsAsync(await ResetAsync("made-up-token"), HttpStatusCode.BadRequest, ErrorCodes.Auth.ResetTokenInvalid);

        // An expired link is refused the same way.
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var link = await db.PasswordResetTokens.IgnoreQueryFilters().SingleAsync(t => t.UserId == auth.User.Id && t.RevokedAt == null);
            link.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }
        await FailsAsync(await ResetAsync(newer), HttpStatusCode.BadRequest, ErrorCodes.Auth.ResetTokenInvalid);
        Assert.True((await LoginAsync(email, "Password1!")).IsSuccessStatusCode);
    }

    [Fact]
    public async Task ALinkStopsWorking_WhenTheUserIsDisabledMeanwhile()
    {
        var (_, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await ForgotAsync(auth.User.Email);
        var token = TokenFrom(MailsTo(auth.User.Email).Single());
        await SetAsync(auth.User.Email, u => u.IsActive = false);
        await FailsAsync(await ResetAsync(token), HttpStatusCode.BadRequest, ErrorCodes.Auth.ResetTokenInvalid);
    }

    [Fact]
    public async Task AUser_GetsAtMostThreeLinksAnHour()
    {
        var (_, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.OK, (await ForgotAsync(auth.User.Email)).StatusCode);
        Assert.Equal(3, MailsTo(auth.User.Email).Count);
    }

    [Fact]
    public async Task AnArabicUser_GetsTheEmailInArabic_AndATemporaryPasswordIsCleared()
    {
        var (_, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await SetAsync(auth.User.Email, u => { u.PreferredLanguage = SupportedLanguages.Arabic; u.MustChangePassword = true; });
        await ForgotAsync(auth.User.Email);
        var mail = MailsTo(auth.User.Email).Single();
        Assert.Equal(SupportedLanguages.Arabic, mail.Language);
        Assert.Equal("إعادة تعيين كلمة المرور", mail.Subject);
        Assert.Contains("dir=\"rtl\"", mail.Html);

        Assert.Equal(HttpStatusCode.OK, (await ResetAsync(TokenFrom(mail))).StatusCode);
        var login = await (await LoginAsync(auth.User.Email, NewPassword)).Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>();
        Assert.False(login!.Data!.User.MustChangePassword);
    }

    [Fact]
    public async Task ResetPassword_ChecksTheNewPassword()
    {
        var (_, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await ForgotAsync(auth.User.Email);
        var token = TokenFrom(MailsTo(auth.User.Email).Single());
        await FailsAsync(await ResetAsync(token, "short"), HttpStatusCode.BadRequest, ErrorCodes.Validation.MinLength);
        // A refused password doesn't use up the link.
        Assert.Equal(HttpStatusCode.OK, (await ResetAsync(token)).StatusCode);
    }
}

/// <summary>A factory whose sign-in limit is low enough to reach in a test.</summary>
public class LowRateLimitFactory : CustomWebApplicationFactory
{
    public const int Limit = 3;
    protected override int AuthPermitLimit => Limit;
}

/// <summary>Login, registration and the reset endpoints share one per-address limit: past it, 429 with a coded error.</summary>
public class AuthRateLimitTests : IClassFixture<LowRateLimitFactory>
{
    private readonly LowRateLimitFactory _factory;

    public AuthRateLimitTests(LowRateLimitFactory factory) => _factory = factory;

    [Fact]
    public async Task TooManySignInRequests_Get429_WithACode()
    {
        var client = _factory.CreateClient();
        for (var i = 0; i < LowRateLimitFactory.Limit; i++)
        {
            var allowed = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = "a@test.com", Password = "wrong-password" });
            Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
        }

        var refused = await client.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { Email = "a@test.com" });
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.True(refused.Headers.Contains("Retry-After"));
        var error = (await refused.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.Single();
        Assert.Equal(ErrorCodes.Common.TooManyRequests, error.Code);
        Assert.True(error.Params!.ContainsKey("seconds"));
    }
}
