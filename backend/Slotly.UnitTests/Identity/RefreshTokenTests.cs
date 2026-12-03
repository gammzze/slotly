using Slotly.Infrastructure.Identity;

namespace Slotly.UnitTests.Identity;

public class RefreshTokenTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private static RefreshToken Create(DateTimeOffset? expiresAt = null) =>
        new(Guid.NewGuid(), "hash-value", expiresAt ?? Now.AddDays(7), Now);

    [Fact]
    public void New_token_is_active()
    {
        var token = Create();

        Assert.True(token.IsActive(Now));
    }

    [Fact]
    public void Token_is_active_just_before_expiry()
    {
        var token = Create(Now.AddDays(7));

        Assert.True(token.IsActive(Now.AddDays(7).AddSeconds(-1)));
    }

    [Fact]
    public void Token_is_expired_exactly_at_expiry()
    {
        var token = Create(Now.AddDays(7));

        Assert.True(token.IsExpired(Now.AddDays(7)));
        Assert.False(token.IsActive(Now.AddDays(7)));
    }

    [Fact]
    public void Revoked_token_is_not_active()
    {
        var token = Create();

        token.Revoke(Now.AddMinutes(1));

        Assert.True(token.IsRevoked);
        Assert.False(token.IsActive(Now.AddMinutes(2)));
    }

    [Fact]
    public void Revoke_records_the_replacement_token()
    {
        var token = Create();
        var replacement = Guid.NewGuid();

        token.Revoke(Now.AddMinutes(1), replacement);

        Assert.Equal(replacement, token.ReplacedByTokenId);
    }

    [Fact]
    public void Revoking_twice_keeps_the_first_revocation()
    {
        var token = Create();
        var first = Now.AddMinutes(1);

        token.Revoke(first);
        token.Revoke(Now.AddMinutes(30), Guid.NewGuid());

        Assert.Equal(first, token.RevokedAt);
        Assert.Null(token.ReplacedByTokenId);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Empty_hash_is_rejected(string hash)
    {
        Assert.Throws<ArgumentException>(() =>
            new RefreshToken(Guid.NewGuid(), hash, Now.AddDays(7), Now));
    }

    [Fact]
    public void Expiry_in_the_past_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            new RefreshToken(Guid.NewGuid(), "hash-value", Now.AddSeconds(-1), Now));
    }
}
