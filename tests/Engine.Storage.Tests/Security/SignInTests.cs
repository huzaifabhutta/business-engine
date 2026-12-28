using Engine.Contracts.Commands;
using Engine.Contracts.Devices;
using Engine.Contracts.Security;
using Engine.Runtime.Security;

namespace Engine.Storage.Tests.Security;

public sealed class SignInTests(PostgresServer server)
{
    private static readonly SecretText Wrong = new("00000000");

    [Theory]
    [OnEachDatabase]
    public async Task The_right_pin_signs_in_on_this_device_until_the_code_ends(DatabaseKind kind)
    {
        await using var site = await OpenAsync(kind);
        var result = await SignInAsync(site, TestSite.OwnerPin);

        Assert.Equal((SignInStatus.SignedIn, site.Time.Now.AddHours(16)), (result.Status, result.Until));
        Assert.Equal(site.User, await FindUserAsync(site, result.Code!));
        Assert.Equal("staff.signed-out", await RefusalAsync(site, new SecretText(new string('0', 64))));
        Assert.Equal("device.not-recognised", await RefusalAsync(site, result.Code!, key: new SecretText(new string('x', 40))));
        Assert.Equal("device.not-recognised", await RefusalAsync(site, result.Code!, device: Guid.NewGuid()));

        site.Time.Now += TimeSpan.FromHours(16);
        Assert.Equal("staff.signed-out", await RefusalAsync(site, result.Code!));
    }

    [Theory]
    [OnEachDatabase]
    public async Task A_code_works_only_on_its_own_device_and_until_that_is_blocked(DatabaseKind kind)
    {
        await using var site = await OpenAsync(kind);
        var (counter, tablet, key) = (site.Device, Guid.NewGuid(), new SecretText(new string('t', 40)));
        site.Device = tablet;
        await site.SendAsync(new RequestDevice("Tablet", key));
        Assert.Equal("device.not-approved", await RefusalAsync(site, Wrong, key));
        site.Device = counter;
        await site.SendAsync(new ApproveDevice(tablet, null));

        site.Device = tablet;
        var code = (await SignInAsync(site, TestSite.OwnerPin)).Code!;
        Assert.Equal(site.User, await FindUserAsync(site, code, key));
        site.Device = counter;
        Assert.Equal("staff.signed-out", await RefusalAsync(site, code));

        await site.SendAsync(new BlockDevice(tablet, "Lost"));
        Assert.Equal("device.blocked", await RefusalAsync(site, code, key, tablet));
    }

    [Theory]
    [OnEachDatabase]
    public async Task Signing_out_or_a_new_pin_ends_the_code(DatabaseKind kind)
    {
        await using var site = await OpenAsync(kind);
        var first = (await SignInAsync(site, TestSite.OwnerPin)).Code!;
        await site.SendAsync(new SignOut());
        Assert.Equal("staff.signed-out", await RefusalAsync(site, first));

        var second = (await SignInAsync(site, TestSite.OwnerPin)).Code!;
        await site.SendAsync(new SetPin(site.User, new SecretText("7391")));
        Assert.Equal("staff.signed-out", await RefusalAsync(site, second));
        Assert.Equal(SignInStatus.WrongPin, (await SignInAsync(site, TestSite.OwnerPin)).Status);
        Assert.Equal(SignInStatus.SignedIn, (await SignInAsync(site, new SecretText("7391"))).Status);
    }

    [Theory]
    [OnEachDatabase]
    public async Task Five_wrong_pins_lock_for_five_minutes_even_after_a_restart(DatabaseKind kind)
    {
        await using var site = await OpenAsync(kind);
        for (var i = 0; i < 4; i++) Assert.Equal(SignInStatus.WrongPin, (await SignInAsync(site, Wrong)).Status);
        Assert.Equal(SignInStatus.SignedIn, (await SignInAsync(site, TestSite.OwnerPin)).Status);

        for (var i = 0; i < 5; i++) Assert.Equal(SignInStatus.WrongPin, (await SignInAsync(site, Wrong)).Status);
        var locked = await SignInAsync(site, TestSite.OwnerPin);
        Assert.Equal((SignInStatus.Locked, null, site.Time.Now.AddMinutes(5)), (locked.Status, locked.Code, locked.Until));

        // A program that starts again has only the database.
        var restarted = TestSite.On(site.Raw);
        restarted.Time.Now = site.Time.Now.AddMinutes(5).AddSeconds(-1);
        var context = site.Context() with { OccurredAt = restarted.Time.Now };
        Assert.Equal(SignInStatus.Locked, (await restarted.Engine.ExecuteAsync(new SignIn(TestSite.OwnerPin), context, TestContext.Current.CancellationToken)).Status);

        restarted.Time.Now += TimeSpan.FromSeconds(1);
        context = context with { CommandId = Guid.NewGuid() };
        Assert.Equal(SignInStatus.SignedIn, (await restarted.Engine.ExecuteAsync(new SignIn(TestSite.OwnerPin), context, TestContext.Current.CancellationToken)).Status);
    }

    [Fact]
    public async Task One_device_cannot_try_the_pins_of_everyone()
    {
        await using var site = await OpenAsync(DatabaseKind.Sqlite);
        foreach (var role in new[] { StaffRole.Operator, StaffRole.Manager, StaffRole.Operator, StaffRole.Manager, StaffRole.Operator })
        {
            site.Role = role;
            Assert.Equal(SignInStatus.WrongPin, (await SignInAsync(site, Wrong)).Status);
        }

        site.Role = StaffRole.Owner;
        Assert.Equal(SignInStatus.Locked, (await SignInAsync(site, TestSite.OwnerPin)).Status);
    }

    [Fact]
    public async Task One_persons_pin_cannot_be_tried_from_many_devices()
    {
        await using var site = await OpenAsync(DatabaseKind.Sqlite);
        var counter = site.Device;
        for (var i = 0; i < 5; i++)
        {
            var tablet = Guid.NewGuid();
            site.Device = tablet;
            await site.SendAsync(new RequestDevice("Tablet", new SecretText(new string('t', 40))));
            site.Device = counter;
            await site.SendAsync(new ApproveDevice(tablet, null));
            site.Device = tablet;
            Assert.Equal(SignInStatus.WrongPin, (await SignInAsync(site, Wrong)).Status);
        }

        site.Device = counter;
        Assert.Equal(SignInStatus.Locked, (await SignInAsync(site, TestSite.OwnerPin)).Status);
    }

    [Fact]
    public async Task Everyone_changes_their_own_pin_and_only_owners_change_others()
    {
        await using var site = await OpenAsync(DatabaseKind.Sqlite);
        site.Role = StaffRole.Manager;
        Assert.Equal("permission.missing", await site.RefusalAsync(new SetPin(site.Staff[StaffRole.Operator], new SecretText("7391"))));
        Assert.True(await site.SendAsync(new SetPin(site.User, new SecretText("7391"))));

        site.Role = StaffRole.Owner;
        Assert.True(await site.SendAsync(new SetPin(site.Staff[StaffRole.Operator], new SecretText("1937"))));
        Assert.Equal("staff.unknown", await site.RefusalAsync(new SetPin(Guid.NewGuid(), new SecretText("1937"))));
        site.Role = StaffRole.Operator;
        Assert.Equal(SignInStatus.SignedIn, (await SignInAsync(site, new SecretText("1937"))).Status);
    }

    [Theory]
    [OnEachDatabase]
    public async Task No_pin_key_or_code_can_be_read_in_the_database(DatabaseKind kind)
    {
        await using var site = await OpenAsync(kind);
        var pin = new SecretText("73914628");
        await site.SendAsync(new SetPin(site.User, pin));
        await SignInAsync(site, Wrong);
        var code = (await SignInAsync(site, pin)).Code!;

        var content = await site.Raw.ReadEverythingAsync();
        Assert.Contains("Ayesha", content, StringComparison.Ordinal);
        Assert.Contains("pbkdf2-sha256", content, StringComparison.Ordinal);
        foreach (var secret in new[] { pin, code, site.DeviceKey, TestSite.OwnerPin })
            Assert.DoesNotContain(secret.Reveal(), content, StringComparison.OrdinalIgnoreCase);
    }

    private static Task<SignInResult> SignInAsync(TestSite site, SecretText pin) => site.SendAsync(new SignIn(pin));

    private static Task<Guid> FindUserAsync(TestSite site, SecretText code, SecretText? key = null, Guid? device = null) =>
        new Authenticator(site.Database, site.Time).FindUserAsync(
            site.Business, site.Site, device ?? site.Device, key ?? site.DeviceKey, code, TestContext.Current.CancellationToken);

    private static async Task<string> RefusalAsync(TestSite site, SecretText code, SecretText? key = null, Guid? device = null) =>
        (await Assert.ThrowsAsync<CommandRefusedException>(() => FindUserAsync(site, code, key, device))).Code;

    private async Task<TestSite> OpenAsync(DatabaseKind kind)
    {
        var site = await TestSite.CreateAsync(kind, server);
        await site.SetUpAsync();
        return site;
    }
}
