using MediatR;
using PMS.Application.Common.Exceptions;
using PMS.Application.Common.Security;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Security;

namespace PMS.Application.UnitTests.Security;

public class AuthorizationBehaviorTests
{
    [RequiresPermission(Permissions.Sales.Void)]
    public record VoidLike : IRequest<int>;

    [RequiresPermission(Permissions.Purchasing.Manage)]
    [RequiresPermission(Permissions.Purchasing.Receive)]
    public record NeedsBoth : IRequest<int>;

    [RequiresPermission(Permissions.Pos.Sell, Permissions.Sales.ViewAll)]
    public record NeedsEither : IRequest<int>;

    [AnyAuthenticatedUser]
    public record AnyUser : IRequest<int>;

    [AllowAnonymousRequest]
    public record Anonymous : IRequest<int>;

    public record Undeclared : IRequest<int>;

    [AnyAuthenticatedUser]
    [AllowedWithTemporaryPassword]
    public record OwnProfile : IRequest<int>;

    private sealed class FakePermissions(params string[] granted) : ICurrentUserPermissions
    {
        public int Calls { get; private set; }
        public Exception? Throw { get; init; }
        public bool MustChangePassword { get; init; }

        public Task<CurrentUserAccess> GetAccessAsync(CancellationToken ct)
        {
            Calls++;
            if (Throw is not null) throw Throw;
            return Task.FromResult(new CurrentUserAccess(Guid.NewGuid(), Guid.NewGuid(), RoleCodes.Cashier,
                granted.ToHashSet(), MustChangePassword));
        }

        public async Task<IReadOnlySet<string>> GetAsync(CancellationToken ct) => (await GetAccessAsync(ct)).Permissions;

        public async Task<bool> HasAsync(string permission, CancellationToken ct) => (await GetAsync(ct)).Contains(permission);
    }

    private static async Task<(int Result, bool Reached)> SendAsync<T>(T request, ICurrentUserPermissions permissions)
        where T : IRequest<int>
    {
        var reached = false;
        var behavior = new AuthorizationBehavior<T, int>(permissions);
        var result = await behavior.Handle(request, _ => { reached = true; return Task.FromResult(42); }, CancellationToken.None);
        return (result, reached);
    }

    [Fact]
    public async Task MissingPermission_IsForbidden_AndTheHandlerNeverRuns()
    {
        var reached = false;
        var behavior = new AuthorizationBehavior<VoidLike, int>(new FakePermissions(Permissions.Pos.Sell));

        var ex = await Assert.ThrowsAsync<ForbiddenException>(() =>
            behavior.Handle(new VoidLike(), _ => { reached = true; return Task.FromResult(1); }, CancellationToken.None));

        Assert.False(reached);
        Assert.Equal(ErrorCodes.Auth.Forbidden, ex.Code);
        Assert.Equal(Permissions.Sales.Void, ex.Params!["permission"]);
    }

    [Fact]
    public async Task GrantedPermission_ReachesTheHandler()
        => Assert.Equal((42, true), await SendAsync(new VoidLike(), new FakePermissions(Permissions.Sales.Void)));

    [Fact]
    public async Task SeveralAttributes_AreAllRequired()
    {
        await Assert.ThrowsAsync<ForbiddenException>(() => SendAsync(new NeedsBoth(), new FakePermissions(Permissions.Purchasing.Manage)));
        Assert.True((await SendAsync(new NeedsBoth(),
            new FakePermissions(Permissions.Purchasing.Manage, Permissions.Purchasing.Receive))).Reached);
    }

    [Fact]
    public async Task OneAttribute_WithSeveralKeys_NeedsAnyOne()
    {
        Assert.True((await SendAsync(new NeedsEither(), new FakePermissions(Permissions.Sales.ViewAll))).Reached);
        await Assert.ThrowsAsync<ForbiddenException>(() => SendAsync(new NeedsEither(), new FakePermissions(Permissions.Sales.Void)));
    }

    [Fact]
    public async Task AnyAuthenticatedUser_StillChecksTheUserIsActive()
    {
        var disabled = new FakePermissions { Throw = new UnauthorizedException(ErrorCodes.Auth.UserDisabled, "disabled") };

        var ex = await Assert.ThrowsAsync<UnauthorizedException>(() => SendAsync(new AnyUser(), disabled));

        Assert.Equal(ErrorCodes.Auth.UserDisabled, ex.Code);
        Assert.True((await SendAsync(new AnyUser(), new FakePermissions())).Reached);
    }

    [Fact]
    public async Task AnonymousRequest_DoesNotLookUpAUser()
    {
        var permissions = new FakePermissions { Throw = new InvalidOperationException("must not be called") };

        Assert.True((await SendAsync(new Anonymous(), permissions)).Reached);
        Assert.Equal(0, permissions.Calls);
    }

    [Fact]
    public async Task UndeclaredRequest_IsRefused_EvenForAnAdmin()
        => await Assert.ThrowsAsync<ForbiddenException>(() =>
            SendAsync(new Undeclared(), new FakePermissions(Permissions.All.ToArray())));

    [Fact]
    public async Task TemporaryPassword_AllowsOnlyRequestsMarkedForIt()
    {
        var temporary = new FakePermissions(Permissions.Sales.Void) { MustChangePassword = true };

        var ex = await Assert.ThrowsAsync<ForbiddenException>(() => SendAsync(new VoidLike(), temporary));
        Assert.Equal(ErrorCodes.Auth.PasswordChangeRequired, ex.Code);
        await Assert.ThrowsAsync<ForbiddenException>(() => SendAsync(new AnyUser(), temporary));

        Assert.True((await SendAsync(new OwnProfile(), temporary)).Reached);
        Assert.True((await SendAsync(new AnyUser(), new FakePermissions())).Reached);
    }
}
