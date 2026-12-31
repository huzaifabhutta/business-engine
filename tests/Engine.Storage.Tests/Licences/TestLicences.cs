using Engine.Core.Licences;
using Engine.Runtime.Licences;
using Engine.Storage.Tests.Sales;

namespace Engine.Storage.Tests.Licences;

/// <summary>An online service that signs licences, and the computer of a site that asks for one.</summary>
internal sealed class TestLicences : IDisposable
{
    private readonly LicenceKey _service = LicenceKey.Create();
    private readonly LicenceKey _computer = LicenceKey.Create();
    private long _number;

    public LicenceGuard Guard => new([_service.PublicKey], _computer.PublicKey);

    /// <summary>The same program on another computer. All files were copied, but nobody can read the key there.</summary>
    public LicenceGuard GuardOfCopy()
    {
        using var other = LicenceKey.Create();
        return new LicenceGuard([_service.PublicKey], other.PublicKey);
    }

    /// <summary>A site that sells for real, and asks for a licence from now on.</summary>
    public async Task<Till> OpenAsync(PostgresServer server, DatabaseKind kind = DatabaseKind.Sqlite)
    {
        var till = await Till.OpenAsync(kind, server);
        await till.Site.BecomeLiveAsync(null);
        till.Site.Licences = Guard;
        till.Site.Use();
        return till;
    }

    public Licence For(TestSite site, int days = 35) => new(site.Business, site.Site, _computer.PublicKey, ++_number, site.Time.Now, site.Time.Now.AddDays(days));

    public string Sign(Licence licence) => _service.Sign(licence);

    public Task<bool> RenewAsync(TestSite site, int days = 35) => site.SendAsync(new ReceiveLicence(Sign(For(site, days))));

    public void Dispose()
    {
        _service.Dispose();
        _computer.Dispose();
    }
}
