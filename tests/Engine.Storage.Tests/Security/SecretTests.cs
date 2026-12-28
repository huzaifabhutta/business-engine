using System.Text.Json;
using Engine.Contracts.Security;
using Engine.Runtime.Json;
using Engine.Runtime.Security;

namespace Engine.Storage.Tests.Security;

public sealed class SecretTests
{
    [Fact]
    public void A_secret_shows_only_stars_when_it_is_written()
    {
        var command = new SignIn(new SecretText("4829"));
        Assert.DoesNotContain("4829", $"{command} {JsonSerializer.Serialize(command)} {JsonSerializer.Serialize(command, EngineJson.Options)}", StringComparison.Ordinal);
        Assert.Equal("4829", JsonSerializer.Deserialize<SignIn>("""{"pin":"4829"}""", EngineJson.Options)!.Pin.Reveal());
    }

    [Fact]
    public void Pins_are_stored_as_slow_hashes_that_differ_each_time()
    {
        var (hasher, pin) = (new PinHasher(new SystemSecretSource()), new SecretText("4829"));
        var (first, second) = (hasher.Hash(pin), hasher.Hash(pin));

        Assert.StartsWith("pbkdf2-sha256$600000$", first, StringComparison.Ordinal);
        Assert.NotEqual(first, second);
        Assert.True(PinHasher.Matches(pin, first) && PinHasher.Matches(pin, second));
        Assert.False(PinHasher.Matches(new SecretText("4820"), first));
    }
}
