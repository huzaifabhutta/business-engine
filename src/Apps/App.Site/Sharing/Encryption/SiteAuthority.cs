using System.Formats.Asn1;
using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using App.Updates;
using Engine.Contracts.Security;

namespace App.Site.Sharing.Encryption;

/// <summary>
/// The certificate authority of this shop. Tablets that trust it can connect to the main computer with encryption, without internet. It
/// can only vouch for addresses inside a building, so nobody can imitate a bank with it, even if its key is stolen.
/// </summary>
internal sealed class SiteAuthority : IDisposable
{
    private const int NumberBytes = 16;

    /// <summary>Longer than any tablet lasts. A new authority would mean a visit to each one.</summary>
    private const int YearsOfAuthority = 20;

    /// <summary>
    /// Together with <see cref="BeforeNow"/>, it stays below the 47 days that browsers allow from 2029 on. They say that this is only for
    /// public authorities, but some have refused others too. As it is renewed by itself, a short one costs nothing.
    /// </summary>
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    /// <summary>The clocks of tablets and of old computers are often wrong.</summary>
    private static readonly TimeSpan BeforeNow = TimeSpan.FromDays(15);

    private static readonly Oid ForServers = new("1.3.6.1.5.5.7.3.1");

    /// <summary>The networks of buildings, and this computer itself.</summary>
    private static readonly IPNetwork[] Reach =
    [
        IPNetwork.Parse("10.0.0.0/8"), IPNetwork.Parse("172.16.0.0/12"), IPNetwork.Parse("192.168.0.0/16"), IPNetwork.Parse("127.0.0.0/8"), IPNetwork.Parse("::1/128"),
    ];

    // They stay apart. Together, the system would put the key into a store of its own.
    private readonly X509Certificate2 _certificate;
    private readonly ECDsa _key;

    private SiteAuthority(X509Certificate2 certificate, ECDsa key) => (_certificate, _key) = (certificate, key);

    /// <summary>What tablets install. It holds no secret.</summary>
    public byte[] File => _certificate.RawData;

    /// <summary>How the settings of a tablet call it.</summary>
    public string Name => _certificate.GetNameInfo(X509NameType.SimpleName, forIssuer: false);

    /// <summary>
    /// The beginning of its SHA-256, which people compare on two screens. With 80 bits, nobody finds another certificate that begins in the
    /// same way.
    /// </summary>
    public string Fingerprint => string.Join(' ', _certificate.GetCertHashString(HashAlgorithmName.SHA256)[..20].Chunk(4).Select(c => new string(c)));

    /// <summary>Makes a new one.</summary>
    /// <param name="now">The time.</param>
    public static SiteAuthority Create(DateTimeOffset now)
    {
        var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);

        // Two shops of one owner can be on the same tablet, so each has a name of its own there.
        var name = Convert.ToHexString(SHA256.HashData(key.ExportSubjectPublicKeyInfo()))[..4];
        var request = new CertificateRequest($"CN={ThisProgram.Product} {name}", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, true, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([ForServers], false));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        request.CertificateExtensions.Add(CreateLimits());
        return new SiteAuthority(
            request.Create(request.SubjectName, X509SignatureGenerator.CreateForECDsa(key), now - BeforeNow, now.AddYears(YearsOfAuthority), CreateNumber()), key);
    }

    /// <summary>Reads one that <see cref="Write"/> stored.</summary>
    /// <param name="stored">The text.</param>
    /// <exception cref="CryptographicException">It is damaged.</exception>
    public static SiteAuthority Read(SecretText stored)
    {
        var certificate = X509Certificate2.CreateFromPem(stored.Reveal());
        var key = ECDsa.Create();
        try
        {
            key.ImportFromPem(stored.Reveal());
        }
        catch (ArgumentException problem)
        {
            throw new CryptographicException("There is no key with it.", problem);
        }

        return new SiteAuthority(certificate, key);
    }

    /// <summary>The certificate with its key, to be kept as a secret.</summary>
    public SecretText Write() => new($"{_certificate.ExportCertificatePem()}\n{_key.ExportPkcs8PrivateKeyPem()}");

    /// <summary>Whether a tablet accepts a certificate of this authority for an address.</summary>
    /// <param name="address">The address.</param>
    public static bool Reaches(IPAddress address) => Reach.Any(n => n.Contains(address));

    /// <summary>Makes a certificate for the main computer, with a key of its own.</summary>
    /// <param name="addresses">All its addresses in the building.</param>
    /// <param name="now">The time.</param>
    public X509Certificate2 Issue(IEnumerable<IPAddress> addresses, DateTimeOffset now)
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var names = new SubjectAlternativeNameBuilder();
        foreach (var address in addresses) names.AddIpAddress(address);

        // Some programs also hold this name against the limits of the authority, so it is one of those that are allowed.
        var request = new CertificateRequest("CN=main-computer.local", key, HashAlgorithmName.SHA256);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([ForServers], false));
        request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));
        request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(_certificate, true, false));
        request.CertificateExtensions.Add(names.Build(critical: false));
        using var signed = request.Create(_certificate.SubjectName, X509SignatureGenerator.CreateForECDsa(_key), now - BeforeNow, now + Lifetime, CreateNumber());
        var complete = signed.CopyWithPrivateKey(key);
        if (!OperatingSystem.IsWindows()) return complete;

        // Windows cannot use a key for connections that it never stored. It removes this one again together with the certificate.
        using (complete) return X509CertificateLoader.LoadPkcs12(complete.Export(X509ContentType.Pkcs12), null);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _certificate.Dispose();
        _key.Dispose();
    }

    /// <summary>A number that no other certificate has. It is positive, and never begins with a zero.</summary>
    private static byte[] CreateNumber()
    {
        var number = RandomNumberGenerator.GetBytes(NumberBytes);
        number[0] = (byte)((number[0] & 0x7F) | 0x40);
        return number;
    }

    /// <summary>Which addresses and names it can vouch for (RFC 5280, section 4.2.1.10). As both kinds are listed, all others are forbidden.</summary>
    private static X509Extension CreateLimits()
    {
        var writer = new AsnWriter(AsnEncodingRules.DER);
        using (writer.PushSequence())
        using (writer.PushSequence(new Asn1Tag(TagClass.ContextSpecific, 0)))
        {
            foreach (var network in Reach)
            {
                var address = network.BaseAddress.GetAddressBytes();
                using (writer.PushSequence()) writer.WriteOctetString([.. address, .. CreateMask(address.Length, network.PrefixLength)], new Asn1Tag(TagClass.ContextSpecific, 7));
            }

            // Names that end in ".local" are only ever looked up inside a building.
            using (writer.PushSequence()) writer.WriteCharacterString(UniversalTagNumber.IA5String, "local", new Asn1Tag(TagClass.ContextSpecific, 2));
        }

        return new X509Extension("2.5.29.30", writer.Encode(), critical: true);
    }

    private static IEnumerable<byte> CreateMask(int bytes, int bits) => Enumerable.Range(0, bytes).Select(i => (byte)(0xFF00 >> Math.Clamp(bits - (i * 8), 0, 8)));
}
