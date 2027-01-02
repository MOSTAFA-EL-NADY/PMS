using PMS.Application.Common.Identity;
using PMS.Application.Features.Identity.Common;
using PMS.Domain.Entities;

namespace PMS.Application.UnitTests.Identity;

/// <summary>Reset tokens: random, URL-safe, stored only as a hash, usable once until they expire.</summary>
public class PasswordResetRulesTests
{
    private static readonly DateTime Now = new(2026, 12, 19, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void NewToken_IsUrlSafe_AndNeverRepeats()
    {
        var tokens = Enumerable.Range(0, 200).Select(_ => PasswordResetRules.NewToken()).ToList();
        Assert.Equal(tokens.Count, tokens.Distinct().Count());
        Assert.All(tokens, t =>
        {
            Assert.Equal(43, t.Length);
            Assert.Matches("^[A-Za-z0-9_-]+$", t);
        });
    }

    [Fact]
    public void Hash_IsStable_HexSha256_AndNotTheToken()
    {
        var token = PasswordResetRules.NewToken();
        var hash = PasswordResetRules.Hash(token);
        Assert.Equal(hash, PasswordResetRules.Hash(token));
        Assert.Matches("^[0-9a-f]{64}$", hash);
        Assert.DoesNotContain(token, hash);
        Assert.NotEqual(hash, PasswordResetRules.Hash(token + "x"));
    }

    [Fact]
    public void ALink_IsUsableOnce_UntilItExpiresOrIsRevoked()
    {
        var link = new PasswordResetToken { ExpiresAt = Now.AddMinutes(PasswordResetRules.TokenLifetimeMinutes) };
        Assert.True(link.IsUsable(Now));
        Assert.False(link.IsUsable(link.ExpiresAt));

        link.Use(Now);
        Assert.False(link.IsUsable(Now));

        var revoked = new PasswordResetToken { ExpiresAt = Now.AddMinutes(5) };
        revoked.Revoke(Now);
        revoked.Revoke(Now.AddMinutes(1));
        Assert.False(revoked.IsUsable(Now));
        Assert.Equal(Now, revoked.RevokedAt);
    }
}
