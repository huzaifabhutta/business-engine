using System.Net;

namespace App.Site.Sharing;

/// <summary>
/// One address of this computer in the building. It has two doors: at the open one, there is only the certificate for tablets. Everything
/// else is behind the encrypted one.
/// </summary>
/// <param name="Host">The address, as it stands in a link.</param>
/// <param name="OpenPort">Where a tablet begins. It is the port that the main computer uses for itself.</param>
internal sealed record SharedAddress(string Host, int OpenPort)
{
    /// <summary>From the usual 5080 to 5443. The setup lets both through the firewall.</summary>
    private const int Distance = 363;

    public int EncryptedPort => OpenPort + Distance <= IPEndPoint.MaxPort ? OpenPort + Distance : OpenPort - Distance;

    public string Open => $"http://{Host}:{OpenPort}";

    public string Encrypted => $"https://{Host}:{EncryptedPort}";

    public IPAddress Address => IPAddress.Parse(Host);
}
