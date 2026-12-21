using FluentAssertions;
using PulseWatch.Domain.Entities;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class ApiKeyTests
{
    [Fact]
    public void ApiKey_CreateHashExpireAndRevoke_WorksCorrectly()
    {
        var now = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        var (entity, plaintext) = ApiKey.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "GitHub Actions CI",
            "read,deployments",
            expiresAtUtc: now.AddDays(30));

        plaintext.Should().StartWith("pw_live_");
        entity.KeyPrefix.Should().Be(plaintext[..16]);
        entity.KeyHash.Should().Be(ApiKey.HashKey(plaintext));
        entity.KeyHash.Should().NotBe(plaintext);

        entity.IsActiveAt(now).Should().BeTrue();
        entity.IsActiveAt(now.AddDays(31)).Should().BeFalse();

        entity.Revoke();
        entity.IsActiveAt(now).Should().BeFalse();
    }
}
