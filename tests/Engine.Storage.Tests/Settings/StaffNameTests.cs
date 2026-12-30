using Engine.Contracts.Security;
using Engine.Contracts.Settings;
using Engine.Runtime.Settings;

namespace Engine.Storage.Tests.Settings;

public sealed class StaffNameTests(PostgresServer server)
{
    [Theory]
    [OnEachDatabase]
    public async Task Names_of_people_who_left_stay_known_until_they_come_back(DatabaseKind kind)
    {
        await using var site = await TestSite.CreateAsync(kind, server);
        await site.SetUpAsync();
        var (sana, hamza) = (site.Staff[StaffRole.Operator], site.Staff[StaffRole.Manager]);
        await site.SendAsync(new SaveStaffMember(sana, "Sana Tariq", StaffRole.Operator));
        await site.SendAsync(new RemoveStaffMember(sana));
        await site.SendAsync(new SaveSiteProfile("Other name", "Main site", "Lahore", null, "ur", 10));
        Assert.Equal(["Sana Tariq"], await FormerAsync(site));

        // Also when all settings are replaced at once.
        await site.SendAsync(new ApplySettings(Sample.Settings(site.Staff) with { Staff = [.. Sample.Settings(site.Staff).Staff.Where(s => s.Role == StaffRole.Owner)] }));
        Assert.Equal(["Hamza", "Sana Tariq"], await FormerAsync(site));

        await site.SendAsync(new SaveStaffMember(sana, "Sana", StaffRole.Manager));
        Assert.Equal(["Hamza"], await FormerAsync(site));
        site.Role = StaffRole.Operator;
        Assert.Equal([("Ayesha", site.Staff[StaffRole.Owner]), ("Sana", sana), ("Hamza", hamza)], (await site.AskAsync(new ListStaffNames())).Select(s => (s.Name, s.UserId)));
    }

    private static async Task<IEnumerable<string>> FormerAsync(TestSite site)
    {
        await using var transaction = await site.Database.BeginAsync(site.Business, site.Site, CancellationToken.None);
        return (await transaction.Settings.FindLatestAsync(CancellationToken.None))!.FormerStaff.Select(s => s.Name);
    }
}
