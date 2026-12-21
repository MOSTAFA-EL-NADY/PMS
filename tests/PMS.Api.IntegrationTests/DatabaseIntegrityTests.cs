using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PMS.Domain.Entities;
using PMS.Infrastructure.Persistence;
using PMS.SharedKernel.Common;
using PMS.SharedKernel.Dtos;

namespace PMS.Api.IntegrationTests;

/// <summary>
/// Tenant guarantees below the handlers: query filters on every tenant-scoped entity, the save
/// interceptor that refuses tenant-less or tenant-moving writes, and composite (TenantID, Id)
/// foreign keys that make PostgreSQL reject a row pointing at another tenant's data.
/// </summary>
public class DatabaseIntegrityTests : IClassFixture<CustomWebApplicationFactory>
{
    private const string ForeignKeyViolation = "23503";
    private const string UniqueViolation = "23505";

    private readonly CustomWebApplicationFactory _factory;

    public DatabaseIntegrityTests(CustomWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public void EveryTenantScopedEntity_HasATenantQueryFilter()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var unfiltered = db.Model.GetEntityTypes()
            .Where(e => typeof(ITenantScoped).IsAssignableFrom(e.ClrType))
            .Where(e => !e.GetDeclaredQueryFilters().Any())
            .Select(e => e.ClrType.Name)
            .ToList();

        Assert.Empty(unfiltered);
    }

    [Fact]
    public async Task AnEmailBelongsToOneAccount_AcrossEveryOrganization_EnforcedByTheDatabase()
    {
        var (_, authA) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var (_, authB) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);

        // Bypasses every application check: organization B adds a user with A's admin email.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleId = await db.Roles.IgnoreQueryFilters().Where(r => r.TenantID == authB.User.TenantId).Select(r => r.Id).FirstAsync();
        db.Users.Add(new User
        {
            TenantID = authB.User.TenantId, RoleId = roleId, Username = "نسخة", Email = authA.User.Email, PasswordHash = "x",
        });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        var pg = Assert.IsType<PostgresException>(ex.InnerException);
        Assert.Equal(UniqueViolation, pg.SqlState);
        Assert.Equal("IX_Users_Email", pg.ConstraintName);
    }

    [Fact]
    public async Task CrossTenantReference_IsRejectedByTheDatabase()
    {
        var (clientA, authA) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var (clientB, _) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        (await clientB.PostAsJsonAsync("/api/category", new { name = "Tenant B parent" })).EnsureSuccessStatusCode();
        var foreignCategoryId = (await clientB.GetFromJsonAsync<ApiResponse<PagedResult<CategoryDto>>>("/api/category"))!
            .Data!.Items.Single().Id;

        // Bypasses every application check: tenant A's row pointing at tenant B's category.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Categories.Add(new Category { TenantID = authA.User.TenantId, Name = "Smuggled child", ParentCategoryId = foreignCategoryId });

        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(ForeignKeyViolation, Assert.IsType<PostgresException>(ex.InnerException).SqlState);
    }

    [Fact]
    public async Task InsertingWithoutATenant_IsRefused()
    {
        // No HTTP request → no tenant context; nothing may be written tenant-less.
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Categories.Add(new Category { Name = "Orphan" });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.Contains("without a tenant", ex.Message);
    }

    [Fact]
    public async Task MovingARowToAnotherTenant_IsRefused()
    {
        var (clientA, authA) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        var (_, authB) = await AuthTestHelpers.RegisterAndAuthenticateAsync(_factory);
        (await clientA.PostAsJsonAsync("/api/category", new { name = "Tenant A only" })).EnsureSuccessStatusCode();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var category = await db.Categories.IgnoreQueryFilters().SingleAsync(c => c.TenantID == authA.User.TenantId);
        category.TenantID = authB.User.TenantId;

        // Refused before any SQL runs — by EF for tables whose (TenantID, Id) is an alternate key
        // (TenantID can't change as part of a key), by the save interceptor for the rest.
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
    }
}
