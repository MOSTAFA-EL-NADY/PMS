using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using PMS.Hosting.Logging;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Settings;
using Serilog.Events;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Logging (docs/logging-plan.md): every request has a correlation id that is on its log lines, in
/// the X-Correlation-Id header and in error bodies as traceId; lines carry the tenant and user; expected
/// refusals are Information without a stack trace, unexpected failures Error with one; sign-in
/// failures, offline-sync rejections and browser errors are logged; and no password, token or
/// email ever reaches a log line.
/// </summary>
public class LoggingTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public LoggingTests(CustomWebApplicationFactory factory) => _factory = factory;

    private static string CorrelationIdOf(HttpResponseMessage response)
        => Assert.Single(response.Headers.GetValues(CorrelationIds.HeaderName));

    /// <summary>The request-summary line is written just after the response, so wait for it.</summary>
    private async Task<IReadOnlyList<LogEvent>> WaitForAsync(Func<LogEvent, bool> match)
    {
        for (var i = 0; i < 50; i++)
        {
            var found = _factory.Logs.All.Where(match).ToList();
            if (found.Count > 0) return found;
            await Task.Delay(100);
        }
        Assert.Fail("No matching log event was written.");
        return [];
    }

    private static bool IsRequestLine(LogEvent e) => e.MessageTemplate.Text.StartsWith("HTTP ", StringComparison.Ordinal);

    [Fact]
    public async Task EveryRequest_HasACorrelationId_OnItsSummaryLine_WithTenantAndUser()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var response = await client.GetAsync("/api/auth/me?search=not-logged");
        response.EnsureSuccessStatusCode();
        var id = CorrelationIdOf(response);
        Assert.Equal(CorrelationIds.GeneratedLength, id.Length);

        var line = Assert.Single(await WaitForAsync(e => IsRequestLine(e) && CapturedLogs.Scalar(e, LogProperties.CorrelationId) == id));
        Assert.Equal(LogEventLevel.Information, line.Level);
        Assert.Equal(auth.User.TenantId.ToString(), CapturedLogs.Scalar(line, LogProperties.TenantId));
        Assert.Equal(auth.User.Id.ToString(), CapturedLogs.Scalar(line, LogProperties.UserId));
        Assert.Equal("200", CapturedLogs.Scalar(line, "StatusCode"));
        // The path, never the query string (searches can hold names and phone numbers).
        Assert.DoesNotContain("not-logged", CapturedLogs.Text(line));
    }

    [Fact]
    public async Task ACallersSafeCorrelationId_IsKept_AndAnUnsafeOne_IsReplaced()
    {
        var client = _factory.CreateClient();

        var mine = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        mine.Headers.Add(CorrelationIds.HeaderName, "till-7_abc-123");
        Assert.Equal("till-7_abc-123", CorrelationIdOf(await client.SendAsync(mine)));

        var unsafeId = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        unsafeId.Headers.TryAddWithoutValidation(CorrelationIds.HeaderName, "bad id\twith spaces");
        var replaced = CorrelationIdOf(await client.SendAsync(unsafeId));
        Assert.Equal(CorrelationIds.GeneratedLength, replaced.Length);
    }

    [Fact]
    public async Task AnExpectedRefusal_CarriesTheTraceId_AndIsInformation_WithoutAStackTrace()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        await client.PostAsJsonAsync("/api/category", new { name = "Tops" });
        var product = new SaveProductRequest { Name = "Tee", Category = "Tops", Sku = "LOG-1", Price = 20, Cost = 8, Status = "active" };
        (await client.PostAsJsonAsync("/api/product", product)).EnsureSuccessStatusCode();

        var response = await client.PostAsJsonAsync("/api/product", product);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!;
        Assert.Equal(CorrelationIdOf(response), body.TraceId);

        var refusal = Assert.Single(await WaitForAsync(e =>
            CapturedLogs.Scalar(e, LogProperties.CorrelationId) == body.TraceId && CapturedLogs.Scalar(e, "ErrorCode") == ErrorCodes.Product.SkuTaken));
        Assert.Equal(LogEventLevel.Information, refusal.Level);
        Assert.Null(refusal.Exception);
    }

    [Fact]
    public async Task ASuccessfulResponse_HasNoTraceIdInItsBody()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var json = await client.GetStringAsync("/api/auth/me");
        Assert.DoesNotContain("traceId", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task AFailedSignIn_IsAWarning_NamingTheUser_NotTheEmail()
    {
        var (_, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var wrong = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login",
            new LoginRequest { Email = auth.User.Email, Password = "Not-The-Password-1" });
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        var id = CorrelationIdOf(wrong);

        var events = await WaitForAsync(e => CapturedLogs.Scalar(e, LogProperties.CorrelationId) == id && e.Level == LogEventLevel.Warning);
        Assert.Contains(events, e => CapturedLogs.Scalar(e, LogProperties.UserId) == auth.User.Id.ToString());
        Assert.Contains(events, e => CapturedLogs.Scalar(e, "ErrorCode") == ErrorCodes.Auth.InvalidCredentials
                                     // The test server has no client address; the property is still there.
                                     && e.Properties.ContainsKey(LogProperties.ClientIp));
        Assert.All(_factory.Logs.ForRequest(id), e => Assert.DoesNotContain(auth.User.Email, CapturedLogs.Text(e), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task NoPasswordTokenOrEmail_EverReachesALogLine()
    {
        var unique = Guid.NewGuid().ToString("N")[..8];
        var email = $"secret-{unique}@private.test";
        const string password = "Sup3r-Secret-Pass!";
        const string newPassword = "An0ther-Secret-Pass!";
        var anonymous = _factory.CreateClient();

        var registered = await anonymous.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            OrganizationName = $"Org {unique}",
            Email = email,
            Password = password,
            CurrencyCode = "USD"
        });
        registered.EnsureSuccessStatusCode();
        var jwt = (await registered.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!.Token;

        await anonymous.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = "Wrong-" + password });
        (await anonymous.PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = password })).EnsureSuccessStatusCode();
        (await anonymous.PostAsJsonAsync("/api/auth/forgot-password", new ForgotPasswordRequest { Email = email })).EnsureSuccessStatusCode();
        var resetToken = ResetTokenSentTo(email);
        (await anonymous.PostAsJsonAsync("/api/auth/reset-password", new ResetPasswordWithTokenRequest { Token = resetToken, NewPassword = newPassword }))
            .EnsureSuccessStatusCode();

        var forbidden = new[] { email, email.Split('@')[0], password, newPassword, jwt, resetToken, Uri.EscapeDataString(resetToken) };
        var lines = _factory.Logs.All.Select(CapturedLogs.Text).ToList();
        Assert.NotEmpty(lines);
        foreach (var secret in forbidden)
            Assert.DoesNotContain(lines, line => line.Contains(secret, StringComparison.OrdinalIgnoreCase));
    }

    private string ResetTokenSentTo(string email)
    {
        const string marker = CustomWebApplicationFactory.PublicUrl + "/reset-password?token=";
        var text = Directory.GetFiles(_factory.MailDirectory, "*.json")
            .Select(f => JsonDocument.Parse(File.ReadAllText(f)).RootElement)
            .Where(m => Property(m, "to") == email)
            .Select(m => Property(m, "text")!)
            .Single();
        var start = text.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        return Uri.UnescapeDataString(text[start..].Split('\n')[0].Trim());
    }

    private static string? Property(JsonElement mail, string name)
        => mail.EnumerateObject().FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)).Value is { ValueKind: JsonValueKind.String } v
            ? v.GetString() : null;

    [Fact]
    public async Task ARejectedOfflineSale_IsAWarning_WithItsCode()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var sale = new OfflineSaleRequest
        {
            Id = Guid.CreateVersion7(),
            StoreId = Guid.NewGuid(), // no such store
            TransactionDateTime = DateTime.UtcNow.AddMinutes(-5),
            Lines = { new OfflineSaleLineRequest { VariantId = Guid.NewGuid(), Quantity = 1, UnitPrice = 10 } },
            Payments = { new CheckoutPaymentRequest { Method = "cash", Amount = 10 } }
        };

        (await client.PostAsJsonAsync("/api/pos/sync", new SyncOfflineSalesRequest { Sales = [sale] })).EnsureSuccessStatusCode();

        var rejected = Assert.Single(await WaitForAsync(e => CapturedLogs.Scalar(e, "SaleId") == sale.Id.ToString()));
        Assert.Equal(LogEventLevel.Warning, rejected.Level);
        Assert.Equal(ErrorCodes.Store.NotFound, CapturedLogs.Scalar(rejected, "ErrorCode"));
        Assert.Contains(await WaitForAsync(e => e.MessageTemplate.Text.StartsWith("Offline sync:", StringComparison.Ordinal)),
            e => CapturedLogs.Scalar(e, "Rejected") == "1");
    }

    [Fact]
    public async Task BrowserErrors_AreLogged_ForSignedInUsersOnly()
    {
        var report = new ReportClientErrorsRequest
        {
            Errors = [new ClientErrorDto { Message = "Cannot read properties of undefined\nfake second line", Route = "/pos", Language = "ar", Stack = "at a\nat b", Reference = "abc123" }]
        };

        var anonymous = await _factory.CreateClient().PostAsJsonAsync("/api/client-logs", report);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var response = await client.PostAsJsonAsync("/api/client-logs", report);
        response.EnsureSuccessStatusCode();

        var logged = Assert.Single(await WaitForAsync(e => CapturedLogs.Scalar(e, "ClientReference") == "abc123"
                                                           && CapturedLogs.Scalar(e, LogProperties.UserId) == auth.User.Id.ToString()));
        Assert.Equal(LogEventLevel.Warning, logged.Level);
        Assert.Equal("/pos", CapturedLogs.Scalar(logged, "ClientRoute"));
        // A line break in the message can't fake a second log line; the stack keeps its lines.
        Assert.DoesNotContain('\n', CapturedLogs.Scalar(logged, "ClientMessage"));
        Assert.Contains('\n', CapturedLogs.Scalar(logged, "ClientStack"));
    }

    [Fact]
    public async Task ABrowserReportTooBig_IsRefused()
    {
        var (client, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var tooMany = new ReportClientErrorsRequest
        {
            Errors = Enumerable.Range(0, PMS.Application.Common.Logging.LogLimits.ClientErrorsPerBatch + 1)
                .Select(i => new ClientErrorDto { Message = $"error {i}" }).ToList()
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/client-logs", tooMany)).StatusCode);

        var tooLong = new ReportClientErrorsRequest
        {
            Errors = [new ClientErrorDto { Message = new string('x', PMS.Application.Common.Logging.LogLimits.ClientErrorMessageLength + 1) }]
        };
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/client-logs", tooLong)).StatusCode);
    }

    [Fact]
    public async Task Logs_AreWrittenToTheRollingJsonFile()
    {
        var response = await _factory.CreateClient().GetAsync("/api/auth/me");
        var id = CorrelationIdOf(response);

        for (var i = 0; i < 50; i++)
        {
            var text = string.Join('\n', Directory.Exists(_factory.LogDirectory)
                ? Directory.GetFiles(_factory.LogDirectory, "pms-*.json").Select(ReadShared)
                : []);
            if (text.Contains(id, StringComparison.Ordinal))
            {
                // Compact JSON: one event per line, with the correlation id as a property.
                Assert.Contains($"\"CorrelationId\":\"{id}\"", text);
                return;
            }
            await Task.Delay(100);
        }
        Assert.Fail("The request was not written to the log file.");
    }

    private static string ReadShared(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    [Theory]
    [InlineData(200, 100, LogEventLevel.Information)]
    [InlineData(404, 100, LogEventLevel.Information)]
    [InlineData(200, DiagnosticsSettings.DefaultSlowRequestMilliseconds + 1, LogEventLevel.Warning)]
    [InlineData(500, 10, LogEventLevel.Error)]
    public void RequestLevels_FollowStatusAndTime(int status, double elapsed, LogEventLevel expected)
        => Assert.Equal(expected, LoggingSetup.LevelFor(status, elapsed, null, new DiagnosticsSettings()));
}

/// <summary>Every signed-in request fails with an unexpected exception (to test the 500 path).</summary>
public class FailingPermissionsFactory : CustomWebApplicationFactory
{
    protected override void ConfigureTestServices(IWebHostBuilder builder)
        => builder.ConfigureTestServices(services => services.AddScoped<ICurrentUserPermissions, ThrowingPermissions>());

    private sealed class ThrowingPermissions : ICurrentUserPermissions
    {
        private static InvalidOperationException Boom() => new("Simulated failure for the logging tests.");
        public Task<CurrentUserAccess> GetAccessAsync(CancellationToken ct) => throw Boom();
        public Task<IReadOnlySet<string>> GetAsync(CancellationToken ct) => throw Boom();
        public Task<bool> HasAsync(string permission, CancellationToken ct) => throw Boom();
    }
}

public class UnexpectedFailureLoggingTests : IClassFixture<FailingPermissionsFactory>
{
    private readonly FailingPermissionsFactory _factory;

    public UnexpectedFailureLoggingTests(FailingPermissionsFactory factory) => _factory = factory;

    [Fact]
    public async Task AnUnexpectedFailure_IsAnError_WithItsStackTrace_AndTheUserGetsTheReference()
    {
        // Registration is anonymous, so it never asks for permissions; the next request does.
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        var response = await client.GetAsync("/api/auth/me");

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!;
        Assert.Equal(ErrorCodes.Common.Unexpected, Assert.Single(body.Errors!).Code);
        Assert.Equal(Assert.Single(response.Headers.GetValues(CorrelationIds.HeaderName)), body.TraceId);
        Assert.DoesNotContain("Simulated", await response.Content.ReadAsStringAsync());

        var error = _factory.Logs.All.Single(e => e.Exception is not null
                                                   && CapturedLogs.Scalar(e, LogProperties.CorrelationId) == body.TraceId);
        Assert.Equal(LogEventLevel.Error, error.Level);
        Assert.Contains("Simulated failure", error.Exception!.Message);
        Assert.Equal(auth.User.TenantId.ToString(), CapturedLogs.Scalar(error, LogProperties.TenantId));
        Assert.Equal(auth.User.Id.ToString(), CapturedLogs.Scalar(error, LogProperties.UserId));
    }
}
