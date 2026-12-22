using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;
using PMS.SharedKernel.Security;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Users screen API (RBAC phase 2): adding users with a temporary password that must be changed
/// first, editing, disabling and resetting, the manager-only-manages-cashiers rule, the last
/// Admin, sessions that end when the password changes, and the list (search, filters, paging).
/// Names are Arabic to prove any script works.
/// </summary>
public class UserManagementTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string TempPassword = "Temp-1234";
    private readonly CustomWebApplicationFactory _factory;

    public UserManagementTests(CustomWebApplicationFactory factory) => _factory = factory;

    private sealed record Org(HttpClient Admin, AuthResultDto Auth, Guid StoreId);

    private async Task<Org> OrgAsync()
    {
        var (client, auth) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        return new Org(client, auth, await PosTestData.MainStoreIdAsync(client));
    }

    private static string NewEmail(string role) => $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@test.com";

    private static Task<HttpResponseMessage> CreateAsync(HttpClient client, string role, Guid? storeId, string? email = null,
        string name = "سارة أحمد", string password = TempPassword)
        => client.PostAsJsonAsync("/api/users", new CreateUserRequest
        {
            Username = name,
            Email = email ?? NewEmail(role),
            Password = password,
            Role = role,
            StoreId = storeId,
            PreferredLanguage = "ar",
        });

    private static async Task<UserSummaryDto> CreateOkAsync(HttpClient client, string role, Guid? storeId, string? email = null, string name = "سارة أحمد")
    {
        var response = await CreateAsync(client, role, storeId, email, name);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<ApiResponse<UserSummaryDto>>())!.Data!;
    }

    private async Task<(HttpResponseMessage Response, AuthResultDto? Auth)> LoginAsync(string email, string password)
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest { Email = email, Password = password });
        var auth = response.IsSuccessStatusCode ? (await response.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data : null;
        return (response, auth);
    }

    private HttpClient ClientFor(string token)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Signs a new user in and replaces the temporary password, returning a client for them.</summary>
    private async Task<HttpClient> SignedInAsync(UserSummaryDto user, string newPassword = "Mine-5678")
    {
        var (_, auth) = await LoginAsync(user.Email, TempPassword);
        var change = await ClientFor(auth!.Token).PutAsJsonAsync("/api/auth/me/password",
            new ChangePasswordRequest { CurrentPassword = TempPassword, NewPassword = newPassword });
        Assert.True(change.IsSuccessStatusCode, await change.Content.ReadAsStringAsync());
        return ClientFor((await change.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!.Token);
    }

    private static async Task<ApiError> FirstErrorAsync(HttpResponseMessage response)
        => (await response.Content.ReadFromJsonAsync<ApiResponse<object>>())!.Errors!.First();

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        Assert.True(response.StatusCode == status, $"{(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
        Assert.Equal(code, (await FirstErrorAsync(response)).Code);
    }

    private static async Task<PagedResult<UserSummaryDto>> ListAsync(HttpClient client, string query = "")
        => (await client.GetFromJsonAsync<ApiResponse<PagedResult<UserSummaryDto>>>($"/api/users?{query}"))!.Data!;

    [Fact]
    public async Task NewUser_MustReplaceTheTemporaryPassword_BeforeAnythingElse()
    {
        var org = await OrgAsync();
        var cashier = await CreateOkAsync(org.Admin, RoleCodes.Cashier, org.StoreId, name: "سارة أحمد");
        Assert.Equal(RoleCodes.Cashier, cashier.Role);
        Assert.Equal(org.StoreId, cashier.StoreId);
        Assert.True(cashier.MustChangePassword);
        Assert.Null(cashier.LastLoginAt);

        var (login, auth) = await LoginAsync(cashier.Email, TempPassword);
        Assert.True(login.IsSuccessStatusCode);
        Assert.True(auth!.User.MustChangePassword);
        Assert.Equal("ar", auth.User.PreferredLanguage);
        var temporary = ClientFor(auth.Token);

        // Only their own account works until the password is changed.
        await AssertErrorAsync(await temporary.GetAsync("/api/pos/orders"), HttpStatusCode.Forbidden, ErrorCodes.Auth.PasswordChangeRequired);
        Assert.True((await temporary.GetAsync("/api/auth/me")).IsSuccessStatusCode);

        await AssertErrorAsync(await temporary.PutAsJsonAsync("/api/auth/me/password",
            new ChangePasswordRequest { CurrentPassword = "wrong-pass", NewPassword = "Mine-5678" }), HttpStatusCode.BadRequest, ErrorCodes.Auth.WrongPassword);
        await AssertErrorAsync(await temporary.PutAsJsonAsync("/api/auth/me/password",
            new ChangePasswordRequest { CurrentPassword = TempPassword, NewPassword = TempPassword }), HttpStatusCode.BadRequest, ErrorCodes.Auth.PasswordUnchanged);

        var changed = await temporary.PutAsJsonAsync("/api/auth/me/password",
            new ChangePasswordRequest { CurrentPassword = TempPassword, NewPassword = "Mine-5678" });
        Assert.True(changed.IsSuccessStatusCode, await changed.Content.ReadAsStringAsync());
        var fresh = (await changed.Content.ReadFromJsonAsync<ApiResponse<AuthResultDto>>())!.Data!;
        Assert.False(fresh.User.MustChangePassword);
        Assert.Equal(DefaultCashierPermissions, fresh.User.Permissions.Order(StringComparer.Ordinal));

        // The session that used the temporary password is over; the new token works.
        await AssertErrorAsync(await temporary.GetAsync("/api/auth/me"), HttpStatusCode.Unauthorized, ErrorCodes.Auth.SessionChanged);
        Assert.True((await ClientFor(fresh.Token).GetAsync("/api/pos/orders")).IsSuccessStatusCode);

        var (relogin, again) = await LoginAsync(cashier.Email, "Mine-5678");
        Assert.True(relogin.IsSuccessStatusCode);
        Assert.False(again!.User.MustChangePassword);
        await AssertErrorAsync((await LoginAsync(cashier.Email, TempPassword)).Response, HttpStatusCode.BadRequest, ErrorCodes.Auth.InvalidCredentials);

        var row = (await ListAsync(org.Admin, "search=" + Uri.EscapeDataString("سارة"))).Items.Single();
        Assert.False(row.MustChangePassword);
        Assert.NotNull(row.LastLoginAt);
    }

    private static readonly IOrderedEnumerable<string> DefaultCashierPermissions =
        new[] { Permissions.Pos.Sell, Permissions.Pos.DiscountManual, Permissions.Sales.Collect, Permissions.Returns.Create, Permissions.Customers.Manage, Permissions.Inventory.View }
            .Order(StringComparer.Ordinal);

    [Fact]
    public async Task Create_ChecksTheRequestAndTheOrganization()
    {
        var org = await OrgAsync();
        var other = await OrgAsync();

        await AssertErrorAsync(await CreateAsync(org.Admin, RoleCodes.Cashier, null), HttpStatusCode.BadRequest, ErrorCodes.User.StoreRequired);
        await AssertErrorAsync(await CreateAsync(org.Admin, "Owner", null), HttpStatusCode.BadRequest, ErrorCodes.Role.NotFound);
        await AssertErrorAsync(await CreateAsync(org.Admin, RoleCodes.Cashier, org.StoreId, password: "short"), HttpStatusCode.BadRequest, "VALIDATION.MIN_LENGTH");
        // Emails are unique across organizations, because signing in finds the account by email.
        await AssertErrorAsync(await CreateAsync(org.Admin, RoleCodes.Manager, null, email: other.Auth.User.Email.ToUpperInvariant()),
            HttpStatusCode.BadRequest, ErrorCodes.User.EmailTaken);
        // Another organization's branch doesn't exist here.
        await AssertErrorAsync(await CreateAsync(org.Admin, RoleCodes.Cashier, other.StoreId), HttpStatusCode.NotFound, ErrorCodes.Store.NotFound);

        // A manager may work at every branch (no store).
        var manager = await CreateOkAsync(org.Admin, RoleCodes.Manager, null, name: "محمود علي");
        Assert.Null(manager.StoreId);
    }

    [Fact]
    public async Task SameEmailAtTheSameMoment_OnlyOneAccountGetsIt_TheOthersGetTheCode()
    {
        // Every request passes the "is it taken?" check before any of them saves: the unique index
        // on Users.Email decides, and the losers get a coded 400, never a 500.
        const int Requests = 6;
        var orgs = await Task.WhenAll(Enumerable.Range(0, Requests).Select(_ => OrgAsync()));
        var email = NewEmail(RoleCodes.Cashier);
        var responses = await Task.WhenAll(orgs.Select(o => CreateAsync(o.Admin, RoleCodes.Cashier, o.StoreId, email: email)));

        Assert.Single(responses, r => r.IsSuccessStatusCode);
        foreach (var refused in responses.Where(r => !r.IsSuccessStatusCode))
            await AssertErrorAsync(refused, HttpStatusCode.BadRequest, ErrorCodes.User.EmailTaken);

        // Registration races the same way, against that account and against each other.
        var registrations = await Task.WhenAll(Enumerable.Range(0, Requests).Select(i =>
            _factory.CreateClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest
            {
                OrganizationName = $"متجر {i} {Guid.NewGuid():N}", Email = $"  {email.ToUpperInvariant()} ",
                Password = $"Reg-{Guid.NewGuid():N}", CurrencyCode = "EGP",
            })));
        foreach (var refused in registrations)
            await AssertErrorAsync(refused, HttpStatusCode.BadRequest, ErrorCodes.Auth.EmailTaken);

        var fresh = NewEmail(RoleCodes.Admin);
        registrations = await Task.WhenAll(Enumerable.Range(0, Requests).Select(i =>
            _factory.CreateClient().PostAsJsonAsync("/api/auth/register", new RegisterRequest
            {
                OrganizationName = $"متجر {i} {Guid.NewGuid():N}", Email = fresh,
                Password = $"Reg-{Guid.NewGuid():N}", CurrencyCode = "EGP",
            })));
        Assert.Single(registrations, r => r.IsSuccessStatusCode);
        foreach (var refused in registrations.Where(r => !r.IsSuccessStatusCode))
            await AssertErrorAsync(refused, HttpStatusCode.BadRequest, ErrorCodes.Auth.EmailTaken);
    }

    [Fact]
    public async Task Manager_ManagesCashiersOnly()
    {
        var org = await OrgAsync();
        var managerUser = await CreateOkAsync(org.Admin, RoleCodes.Manager, null, name: "محمود علي");
        var manager = await SignedInAsync(managerUser);

        var cashier = await CreateOkAsync(manager, RoleCodes.Cashier, org.StoreId, name: "كريم حسن");
        await AssertErrorAsync(await CreateAsync(manager, RoleCodes.Manager, null), HttpStatusCode.Forbidden, ErrorCodes.User.RoleNotAllowed);
        await AssertErrorAsync(await CreateAsync(manager, RoleCodes.Admin, null), HttpStatusCode.Forbidden, ErrorCodes.User.RoleNotAllowed);

        // Promoting the cashier, or touching the admin, is refused.
        await AssertErrorAsync(await manager.PutAsJsonAsync($"/api/users/{cashier.Id}",
            new UpdateUserRequest { Username = "كريم", Role = RoleCodes.Manager, PreferredLanguage = "ar" }), HttpStatusCode.Forbidden, ErrorCodes.User.RoleNotAllowed);
        await AssertErrorAsync(await manager.PutAsJsonAsync($"/api/users/{org.Auth.User.Id}/active", new SetUserActiveRequest { IsActive = false }),
            HttpStatusCode.Forbidden, ErrorCodes.User.RoleNotAllowed);
        await AssertErrorAsync(await manager.PostAsJsonAsync($"/api/users/{org.Auth.User.Id}/reset-password", new ResetPasswordRequest { Password = "Other-9999" }),
            HttpStatusCode.Forbidden, ErrorCodes.User.RoleNotAllowed);

        // Within cashiers, the manager may edit, disable and reset.
        var renamed = await manager.PutAsJsonAsync($"/api/users/{cashier.Id}",
            new UpdateUserRequest { Username = "كريم حسن محمد", Role = RoleCodes.Cashier, StoreId = org.StoreId, PreferredLanguage = "en" });
        Assert.True(renamed.IsSuccessStatusCode, await renamed.Content.ReadAsStringAsync());
        Assert.True((await manager.PutAsJsonAsync($"/api/users/{cashier.Id}/active", new SetUserActiveRequest { IsActive = false })).IsSuccessStatusCode);

        var rows = (await ListAsync(manager)).Items;
        Assert.False(rows.Single(r => r.Role == RoleCodes.Admin).CanManage);
        Assert.False(rows.Single(r => r.Role == RoleCodes.Manager).CanManage);
        Assert.True(rows.Single(r => r.Id == cashier.Id).CanManage);

        var roles = (await manager.GetFromJsonAsync<ApiResponse<PagedResult<RoleDto>>>("/api/roles"))!.Data!.Items;
        Assert.Equal([RoleCodes.Admin, RoleCodes.Manager, RoleCodes.Cashier], roles.Select(r => r.Code));
        Assert.Equal([RoleCodes.Cashier], roles.Where(r => r.Assignable).Select(r => r.Code));
        Assert.Equal(DefaultCashierPermissions, roles.Single(r => r.Code == RoleCodes.Cashier).Permissions);
        Assert.Equal(Permissions.All.Count, roles.Single(r => r.Code == RoleCodes.Admin).Permissions.Count);
    }

    [Fact]
    public async Task Cashier_CannotManageUsers()
    {
        var org = await OrgAsync();
        var cashier = await SignedInAsync(await CreateOkAsync(org.Admin, RoleCodes.Cashier, org.StoreId));

        await AssertErrorAsync(await cashier.GetAsync("/api/users"), HttpStatusCode.Forbidden, ErrorCodes.Auth.Forbidden);
        await AssertErrorAsync(await cashier.GetAsync("/api/roles"), HttpStatusCode.Forbidden, ErrorCodes.Auth.Forbidden);
        await AssertErrorAsync(await CreateAsync(cashier, RoleCodes.Cashier, org.StoreId), HttpStatusCode.Forbidden, ErrorCodes.Auth.Forbidden);
    }

    [Fact]
    public async Task TheOrganization_AlwaysKeepsAnActiveAdmin()
    {
        var org = await OrgAsync();
        var adminId = org.Auth.User.Id;

        await AssertErrorAsync(await org.Admin.PutAsJsonAsync($"/api/users/{adminId}/active", new SetUserActiveRequest { IsActive = false }),
            HttpStatusCode.BadRequest, ErrorCodes.User.CannotDisableSelf);
        await AssertErrorAsync(await org.Admin.PutAsJsonAsync($"/api/users/{adminId}",
            new UpdateUserRequest { Username = "أنا", Role = RoleCodes.Manager, PreferredLanguage = "ar" }), HttpStatusCode.BadRequest, ErrorCodes.User.LastAdmin);

        // With a second Admin, the first may step down; then the second is the last one.
        var second = await CreateOkAsync(org.Admin, RoleCodes.Admin, null, name: "منى سمير");
        var stepDown = await org.Admin.PutAsJsonAsync($"/api/users/{adminId}",
            new UpdateUserRequest { Username = "أنا", Role = RoleCodes.Manager, PreferredLanguage = "ar" });
        Assert.True(stepDown.IsSuccessStatusCode, await stepDown.Content.ReadAsStringAsync());

        var secondAdmin = await SignedInAsync(second);
        await AssertErrorAsync(await secondAdmin.PutAsJsonAsync($"/api/users/{second.Id}",
            new UpdateUserRequest { Username = "منى", Role = RoleCodes.Cashier, StoreId = org.StoreId, PreferredLanguage = "ar" }),
            HttpStatusCode.BadRequest, ErrorCodes.User.LastAdmin);
    }

    [Fact]
    public async Task DisablingAUser_StopsSignInAndTheirSession_AndEnablingBringsThemBack()
    {
        var org = await OrgAsync();
        var user = await CreateOkAsync(org.Admin, RoleCodes.Cashier, org.StoreId);
        var cashier = await SignedInAsync(user);

        var disabled = await org.Admin.PutAsJsonAsync($"/api/users/{user.Id}/active", new SetUserActiveRequest { IsActive = false });
        Assert.False((await disabled.Content.ReadFromJsonAsync<ApiResponse<UserSummaryDto>>())!.Data!.IsActive);

        await AssertErrorAsync(await cashier.GetAsync("/api/pos/orders"), HttpStatusCode.Unauthorized, ErrorCodes.Auth.UserDisabled);
        await AssertErrorAsync((await LoginAsync(user.Email, "Mine-5678")).Response, HttpStatusCode.Unauthorized, ErrorCodes.Auth.UserDisabled);
        // A wrong password says nothing about the account.
        await AssertErrorAsync((await LoginAsync(user.Email, "wrong-pass")).Response, HttpStatusCode.BadRequest, ErrorCodes.Auth.InvalidCredentials);

        Assert.True((await org.Admin.PutAsJsonAsync($"/api/users/{user.Id}/active", new SetUserActiveRequest { IsActive = true })).IsSuccessStatusCode);
        Assert.True((await cashier.GetAsync("/api/pos/orders")).IsSuccessStatusCode);
    }

    [Fact]
    public async Task ResettingAPassword_EndsTheirSessions_AndAsksForANewOne()
    {
        var org = await OrgAsync();
        var user = await CreateOkAsync(org.Admin, RoleCodes.Cashier, org.StoreId);
        var cashier = await SignedInAsync(user);

        var reset = await org.Admin.PostAsJsonAsync($"/api/users/{user.Id}/reset-password", new ResetPasswordRequest { Password = "Reset-4321" });
        Assert.True((await reset.Content.ReadFromJsonAsync<ApiResponse<UserSummaryDto>>())!.Data!.MustChangePassword);

        await AssertErrorAsync(await cashier.GetAsync("/api/pos/orders"), HttpStatusCode.Unauthorized, ErrorCodes.Auth.SessionChanged);
        await AssertErrorAsync((await LoginAsync(user.Email, "Mine-5678")).Response, HttpStatusCode.BadRequest, ErrorCodes.Auth.InvalidCredentials);
        var (_, auth) = await LoginAsync(user.Email, "Reset-4321");
        Assert.True(auth!.User.MustChangePassword);
    }

    [Fact]
    public async Task List_SearchesFiltersAndPagesOnTheServer()
    {
        var org = await OrgAsync();
        await CreateOkAsync(org.Admin, RoleCodes.Cashier, org.StoreId, name: "سارة أحمد");
        await CreateOkAsync(org.Admin, RoleCodes.Cashier, org.StoreId, name: "Sam Wilson");
        var disabled = await CreateOkAsync(org.Admin, RoleCodes.Cashier, org.StoreId, name: "سامي فؤاد");
        await CreateOkAsync(org.Admin, RoleCodes.Manager, null, name: "محمود علي");
        await org.Admin.PutAsJsonAsync($"/api/users/{disabled.Id}/active", new SetUserActiveRequest { IsActive = false });

        var page = await ListAsync(org.Admin, "pageSize=2");
        Assert.Equal(5, page.TotalCount);
        Assert.Equal(2, page.Items.Count);

        Assert.Equal(3, (await ListAsync(org.Admin, "role=Cashier")).TotalCount);
        Assert.Equal(2, (await ListAsync(org.Admin, "role=Cashier&isActive=true")).TotalCount);
        Assert.Equal("سامي فؤاد", Assert.Single((await ListAsync(org.Admin, "isActive=false")).Items).Username);
        Assert.Equal("سارة أحمد", Assert.Single((await ListAsync(org.Admin, "search=" + Uri.EscapeDataString("سارة"))).Items).Username);
        Assert.Equal("Sam Wilson", Assert.Single((await ListAsync(org.Admin, "search=SAM")).Items).Username);
        Assert.Equal(org.Auth.User.Email, Assert.Single((await ListAsync(org.Admin, "role=Admin")).Items).Email);

        var mainStore = (await ListAsync(org.Admin, "role=Cashier")).Items.First();
        Assert.False(string.IsNullOrEmpty(mainStore.StoreName));

        await AssertErrorAsync(await org.Admin.GetAsync("/api/users?role=Owner"), HttpStatusCode.BadRequest, ErrorCodes.Role.NotFound);
        await AssertErrorAsync(await org.Admin.GetAsync("/api/users?pageSize=500"), HttpStatusCode.BadRequest, ErrorCodes.Validation.Between);
    }

    [Fact]
    public async Task AnotherOrganizationsUsers_AreNotFound()
    {
        var a = await OrgAsync();
        var b = await OrgAsync();
        var user = await CreateOkAsync(a.Admin, RoleCodes.Cashier, a.StoreId);

        Assert.DoesNotContain((await ListAsync(b.Admin)).Items, u => u.Id == user.Id);
        await AssertErrorAsync(await b.Admin.PutAsJsonAsync($"/api/users/{user.Id}/active", new SetUserActiveRequest { IsActive = false }),
            HttpStatusCode.NotFound, ErrorCodes.User.NotFound);
        await AssertErrorAsync(await b.Admin.PostAsJsonAsync($"/api/users/{user.Id}/reset-password", new ResetPasswordRequest { Password = "Other-9999" }),
            HttpStatusCode.NotFound, ErrorCodes.User.NotFound);
        await AssertErrorAsync(await b.Admin.PutAsJsonAsync($"/api/users/{user.Id}",
            new UpdateUserRequest { Username = "x", Role = RoleCodes.Manager, PreferredLanguage = "en" }), HttpStatusCode.NotFound, ErrorCodes.User.NotFound);
    }
}
