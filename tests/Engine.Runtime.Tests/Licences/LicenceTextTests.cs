using System.Security.Cryptography;
using System.Text;
using Engine.Core.Licences;
using Engine.Core.Refusals;
using Engine.Runtime.Licences;

namespace Engine.Runtime.Tests.Licences;

public sealed class LicenceTextTests : IDisposable
{
    private const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 10, 0, 0, TimeSpan.Zero);
    private readonly LicenceKey _service = LicenceKey.Create();
    private readonly Licence _licence = new(Guid.NewGuid(), Guid.NewGuid(), "computer", 1, Now, Now.AddDays(35));

    public void Dispose() => _service.Dispose();

    [Fact]
    public void A_signed_licence_is_accepted_at_its_own_computer_also_with_a_key_that_was_kept()
    {
        using var again = LicenceKey.Read(_service.PrivateKey);
        Assert.Equal(_service.PublicKey, again.PublicKey);
        foreach (var key in new[] { _service, again }) Assert.Equal(_licence, Guard().Check(key.Sign(_licence), _licence.BusinessId, _licence.SiteId));
    }

    [Fact]
    public void A_licence_that_was_changed_in_any_place_is_refused()
    {
        var text = _service.Sign(_licence);
        for (var i = 0; i < text.Length; i++)
        {
            // The next letter of Base64 changes only the last bit, which means nothing at the very end of a part.
            foreach (var other in new[] { text[i] == 'A' ? 'B' : 'A', Letters[(Letters.IndexOf(text[i], StringComparison.Ordinal) ^ 1) & 63] })
                Assert.Equal("licence.changed", Refusal($"{text[..i]}{other}{text[(i + 1)..]}"));
            Assert.Equal("licence.changed", Refusal(text.Insert(i, " ")));
        }

        var longer = Encoding.UTF8.GetString(Convert.FromBase64String(text.Split('.')[0])).Replace("2027", "2099", StringComparison.Ordinal);
        Assert.Contains("2099", longer, StringComparison.Ordinal);
        foreach (var wrong in new[] { $"{Convert.ToBase64String(Encoding.UTF8.GetBytes(longer))}.{text.Split('.')[1]}", string.Empty, ".", "a.b.c", "no licence" })
            Assert.Equal("licence.changed", Refusal(wrong));
    }

    [Fact]
    public void A_licence_that_somebody_else_signed_is_refused_and_two_keys_can_count_at_once()
    {
        using var other = LicenceKey.Create();
        var text = other.Sign(_licence);
        Assert.Equal("licence.changed", Refusal(text));
        Assert.Equal(_licence, new LicenceGuard([_service.PublicKey, other.PublicKey], "computer").Check(text, _licence.BusinessId, _licence.SiteId));
    }

    [Fact]
    public void A_licence_of_another_site_or_another_computer_is_refused_with_its_reason()
    {
        foreach (var other in new[] { _licence with { BusinessId = Guid.NewGuid() }, _licence with { SiteId = Guid.NewGuid() } })
            Assert.Equal("licence.other-site", Refusal(_service.Sign(other)));
        Assert.Equal("licence.other-computer", Refusal(_service.Sign(_licence with { ComputerKey = "another" })));
    }

    [Theory]
    [InlineData(27.9, LicenceState.Valid)]
    [InlineData(28, LicenceState.Ending)]
    [InlineData(34.9, LicenceState.Ending)]
    [InlineData(35, LicenceState.Ended)]
    public void The_warning_comes_seven_days_before_the_end(double day, LicenceState expected) => Assert.Equal(expected, _licence.StateAt(Now.AddDays(day)));

    [Fact]
    public void A_key_that_is_none_is_refused() => Assert.All(["", "abc", Convert.ToBase64String(new byte[40])], text => Assert.Throws<CryptographicException>(() => LicenceKey.Read(text)));

    private LicenceGuard Guard() => new([_service.PublicKey], "computer");

    private string Refusal(string text) => Assert.Throws<RefusedException>(() => Guard().Check(text, _licence.BusinessId, _licence.SiteId)).Code;
}
