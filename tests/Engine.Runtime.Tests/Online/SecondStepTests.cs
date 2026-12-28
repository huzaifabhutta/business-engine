using System.Security.Cryptography;
using Engine.Contracts.Security;
using Engine.Runtime.Online;
using Engine.Runtime.Security;

namespace Engine.Runtime.Tests.Online;

public sealed class SecondStepTests
{
    // "12345678901234567890", which the examples of RFC 6238 use.
    private static readonly SecretText Example = new("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ");

    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1_111_111_109, "081804")]
    [InlineData(1_111_111_111, "050471")]
    [InlineData(1_234_567_890, "005924")]
    [InlineData(2_000_000_000, "279037")]
    [InlineData(20_000_000_000, "353130")]
    public void The_codes_are_those_of_every_authenticator_app(long seconds, string code) =>
        Assert.Equal(code, SecondStep.Show(Example, DateTimeOffset.FromUnixTimeSeconds(seconds)));

    [Theory]
    [InlineData(-60, false)]
    [InlineData(-30, true)]
    [InlineData(0, true)]
    [InlineData(30, true)]
    [InlineData(60, false)]
    public void A_phone_may_be_half_a_minute_wrong(int seconds, bool works)
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        var code = new SecretText(SecondStep.Show(Example, now.AddSeconds(seconds)));
        Assert.Equal(works, SecondStep.Find(Example, code, now, lastStep: 0) is not null);
    }

    [Fact]
    public void A_code_works_once_and_no_older_one_works_after_it()
    {
        var now = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        SecretText At(int seconds) => new(SecondStep.Show(Example, now.AddSeconds(seconds)));

        var used = SecondStep.Find(Example, At(0), now, lastStep: 0)!.Value;
        Assert.Null(SecondStep.Find(Example, At(0), now, used));
        Assert.Null(SecondStep.Find(Example, At(-30), now, used));
        Assert.Equal(used + 1, SecondStep.Find(Example, At(30), now, used));
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("ABCDEF")]
    [InlineData("١٢٣٤٥٦")]
    public void Anything_else_is_wrong(string typed) =>
        Assert.Null(SecondStep.Find(Example, new SecretText(typed), DateTimeOffset.FromUnixTimeSeconds(59), 0));

    [Fact]
    public void Spaces_do_not_matter_because_apps_show_the_code_in_two_halves() =>
        Assert.NotNull(SecondStep.Find(Example, new SecretText("287 082"), DateTimeOffset.FromUnixTimeSeconds(59), 0));

    [Fact]
    public void Each_new_secret_is_different_and_has_160_bits()
    {
        var secrets = new Chance();
        var (first, second) = (SecondStep.CreateSecret(secrets).Reveal(), SecondStep.CreateSecret(secrets).Reveal());
        Assert.NotEqual(first, second);
        Assert.Matches("^[A-Z2-7]{32}$", first);
        Assert.Matches("^[0-9]{6}$", SecondStep.Show(new SecretText(first), DateTimeOffset.UnixEpoch));
    }

    [Fact]
    public void An_encrypted_secret_opens_only_with_the_key_for_its_person_and_unchanged()
    {
        var (secrets, user) = (new Chance(), Guid.NewGuid());
        var box = new SecretBox(LongSecret.Create(secrets), secrets);
        var stored = box.Seal(Example, user);

        Assert.Equal(Example.Reveal(), box.Open(stored, user).Reveal());
        Assert.NotEqual(stored, box.Seal(Example, user));
        Assert.ThrowsAny<CryptographicException>(() => box.Open(stored, Guid.NewGuid()));
        Assert.ThrowsAny<CryptographicException>(() => new SecretBox(LongSecret.Create(secrets), secrets).Open(stored, user));
        Assert.ThrowsAny<CryptographicException>(() => box.Open((stored[0] == '0' ? '1' : '0') + stored[1..], user));
        Assert.Throws<ArgumentException>(() => new SecretBox(new SecretText("short"), secrets));
    }

    private sealed class Chance : ISecretSource
    {
        public byte[] Create(int length) => RandomNumberGenerator.GetBytes(length);
    }
}
