using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using App.Site.Sharing.Encryption;
using App.Site.Tests.Secrets;

namespace App.Site.Tests.Sharing;

public sealed class SiteAuthorityTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UtcNow;

    // A Mac needs half a second for each key that belongs to a certificate.
    private static readonly SiteAuthority Authority = SiteAuthority.Create(Now);
    private static readonly SiteAuthority Stranger = SiteAuthority.Create(Now);

    [Theory]
    [InlineData("192.168.1.20")]
    [InlineData("10.200.0.4")]
    [InlineData("172.16.0.9")]
    [InlineData("172.31.255.1")]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    public void A_device_that_trusts_it_accepts_the_main_computer_at_private_addresses(string address)
    {
        using var certificate = Authority.Issue([IPAddress.Parse(address)], Now);
        Assert.True(SiteAuthority.Reaches(IPAddress.Parse(address)));
        Assert.True(IsAccepted(certificate, Authority, out var why), why);
        Assert.True(certificate.MatchesHostname(address));
        Assert.True(certificate.HasPrivateKey);

        Assert.False(IsAccepted(certificate, Stranger, out _));
    }

    [Theory]
    [InlineData("39.40.1.2")]
    [InlineData("8.8.8.8")]
    [InlineData("172.32.0.9")]
    [InlineData("192.169.0.1")]
    [InlineData("11.0.0.1")]
    [InlineData("2001:4860:4860::8888")]
    [InlineData("fd00::1")]
    public void Not_even_a_thief_can_use_it_for_an_address_in_the_internet(string address)
    {
        Assert.False(SiteAuthority.Reaches(IPAddress.Parse(address)));
        using var forged = Forge(names => names.AddIpAddress(IPAddress.Parse(address)));
        Assert.False(IsAccepted(forged, Authority, out _));
    }

    [Theory]
    [InlineData("mybank.com", false)]
    [InlineData("www.local.com", false)]
    [InlineData("notlocal", false)]
    [InlineData("counter.local", true)]
    public void Not_even_a_thief_can_use_it_for_a_name_in_the_internet(string name, bool isAccepted)
    {
        using var forged = Forge(names => names.AddDnsName(name));
        Assert.Equal(isAccepted, IsAccepted(forged, Authority, out _));
    }

    [Fact]
    public void It_lasts_longer_than_tablets_and_its_certificates_are_short_enough_for_every_one()
    {
        using var certificate = Authority.Issue([IPAddress.Loopback], Now);
        using var installed = X509CertificateLoader.LoadCertificate(Authority.File);
        Assert.False(installed.HasPrivateKey);

        // One common program checks this name too, and would refuse any other.
        Assert.EndsWith(".local", certificate.Subject, StringComparison.Ordinal);
        Assert.True(installed.NotAfter > Now.AddYears(19).UtcDateTime);

        // Browsers allow 47 days from 2029 on. Clocks that are two weeks wrong do no harm.
        Assert.True(certificate.NotAfter - certificate.NotBefore < TimeSpan.FromDays(47));
        Assert.InRange(Now, certificate.NotBefore.AddDays(14), certificate.NotAfter.AddDays(-29));
        Assert.Matches("^([0-9A-F]{4} ){4}[0-9A-F]{4}$", Authority.Fingerprint);
        Assert.StartsWith(Authority.Fingerprint.Replace(" ", string.Empty, StringComparison.Ordinal), Convert.ToHexString(SHA256.HashData(Authority.File)), StringComparison.Ordinal);
    }

    [Fact]
    public void It_stays_the_same_on_its_computer_and_another_computer_makes_its_own()
    {
        var folder = Directory.CreateTempSubdirectory("engine-authority");
        var protection = new ComputerProtection();
        byte[] first;
        using (var data = DataFolder.Open(folder.FullName, protection))
        {
            using var authority = data.ReadAuthority(Now);
            first = authority.File;
        }

        // Nothing readable is on the disk, from the very beginning.
        Assert.All(folder.GetFiles("*", SearchOption.AllDirectories), f => Assert.DoesNotContain("PRIVATE KEY", File.ReadAllText(f.FullName), StringComparison.Ordinal));

        using (var data = DataFolder.Open(folder.FullName, protection))
        {
            using var authority = data.ReadAuthority(Now.AddYears(3));
            Assert.Equal(first, authority.File);
        }

        using (var data = DataFolder.Open(folder.FullName, new ComputerProtection()))
        {
            using var other = data.ReadAuthority(Now);
            Assert.NotEqual(first, other.File);
            using var again = data.ReadAuthority(Now);
            Assert.Equal(other.File, again.File);
        }

        folder.Delete(recursive: true);
    }

    [Theory]
    [InlineData("")]
    [InlineData("nothing useful")]
    [InlineData("only the first half")]
    [InlineData("-----BEGIN CERTIFICATE-----\nAAAA\n-----END CERTIFICATE-----")]
    public void A_damaged_file_does_not_stop_the_shop(string text)
    {
        var folder = Directory.CreateTempSubdirectory("engine-authority");
        if (text == "only the first half") text = Authority.Write().Reveal().Split("-----BEGIN PRIVATE")[0];
        File.WriteAllText(Path.Combine(folder.FullName, "tablet-authority"), text);
        using (var data = DataFolder.Open(folder.FullName))
        {
            using var authority = data.ReadAuthority(Now);
            Assert.Equal(authority.Write().Reveal(), File.ReadAllText(Path.Combine(folder.FullName, "tablet-authority")).Trim());
        }

        folder.Delete(recursive: true);
    }

    /// <summary>The thief has the file with the key, and signs whatever they like.</summary>
    private static X509Certificate2 Forge(Action<SubjectAlternativeNameBuilder> add)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var request = new CertificateRequest("CN=main-computer.local", key, HashAlgorithmName.SHA256);
        var names = new SubjectAlternativeNameBuilder();
        add(names);
        request.CertificateExtensions.Add(names.Build());
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([new Oid("1.3.6.1.5.5.7.3.1")], false));
        using var stolen = ECDsa.Create();
        stolen.ImportFromPem(Authority.Write().Reveal());
        using var authority = X509CertificateLoader.LoadCertificate(Authority.File);
        return request.Create(authority.SubjectName, X509SignatureGenerator.CreateForECDsa(stolen), Now.AddDays(-1), Now.AddDays(90), [1, 2, 3]);
    }

    private static bool IsAccepted(X509Certificate2 certificate, SiteAuthority authority, out string why)
    {
        using var trusted = X509CertificateLoader.LoadCertificate(authority.File);
        using var chain = new X509Chain
        {
            ChainPolicy =
            {
                TrustMode = X509ChainTrustMode.CustomRootTrust, CustomTrustStore = { trusted }, RevocationMode = X509RevocationMode.NoCheck, DisableCertificateDownloads = true,
                ApplicationPolicy = { new Oid("1.3.6.1.5.5.7.3.1") },
            },
        };
        var isAccepted = chain.Build(certificate);
        why = string.Join(", ", chain.ChainStatus.Select(s => $"{s.Status} {s.StatusInformation}"));
        return isAccepted;
    }
}
