using Engine.Contracts.Cash;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;
using Engine.Runtime.Online;
using Engine.Runtime.Settings;

namespace Engine.Storage.Tests.Online;

public sealed class OnlineAccountTests(PostgresServer server)
{
    private static readonly SecretText Wrong = new("not the password");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_owner_joins_with_a_link_and_signs_in_with_password_and_second_step()
    {
        await using var site = (await OnlineSite.OpenAsync(server)).Site;
        var online = new OnlineSite(site);
        var joined = await online.JoinAsync();
        Assert.Equal((SignInStatus.SignedIn, site.Time.Now.AddDays(30)), (joined.Status, joined.Until));

        Assert.Equal(online.Address, await online.Reader.FindAddressAsync(" Ayesha@Example.com ", Cancel));
        Assert.Null(await online.Reader.FindAddressAsync("ayesha@example.co", Cancel));
        var signedIn = await online.SignInAsync();
        Assert.Equal(SignInStatus.SignedIn, signedIn.Status);
        Assert.Equal(site.User, (await online.FindSessionAsync(signedIn.Code!)).UserId);

        site.Time.Now += TimeSpan.FromDays(30);
        Assert.Equal("staff.signed-out", await SignedOutAsync(online, signedIn.Code!));
    }

    [Fact]
    public async Task A_link_works_once_for_a_week_and_only_for_its_person()
    {
        await using var site = (await OnlineSite.OpenAsync(server)).Site;
        var online = new OnlineSite(site);
        var old = await online.InviteAsync();
        var invitation = await online.InviteAsync();
        JoinOnline Join(SecretText code) => new(code, OnlineSite.Name, OnlineSite.Password, online.NextCode());

        Assert.Equal("online.invitation-ended", await online.RefusalAsync(Join(old.Code)));
        Assert.Equal("online.invitation-ended", await online.RefusalAsync(Join(new SecretText(new string('0', 64)))));
        site.Role = StaffRole.Manager;
        Assert.Equal("online.invitation-ended", await online.RefusalAsync(Join(invitation.Code)));
        site.Role = StaffRole.Owner;

        var start = site.Time.Now;
        site.Time.Now += TimeSpan.FromDays(7);
        Assert.Equal("online.invitation-ended", await online.RefusalAsync(Join(invitation.Code)));
        site.Time.Now = start;
        Assert.Equal(SignInStatus.SignedIn, (await online.SendAsync(Join(invitation.Code))).Status);
        Assert.Equal("online.invitation-ended", await online.RefusalAsync(Join(invitation.Code)));
    }

    [Fact]
    public async Task Joining_needs_a_good_name_and_password_and_a_working_app()
    {
        await using var site = (await OnlineSite.OpenAsync(server)).Site;
        var online = new OnlineSite(site);
        var code = (await online.InviteAsync()).Code;
        Task<string> TryAsync(string name, string password, SecretText? step = null) =>
            online.RefusalAsync(new JoinOnline(code, name, new SecretText(password), step ?? online.NextCode()));

        Assert.Equal("online.name-invalid", await TryAsync("ab", "correct horse battery"));
        Assert.Equal("online.name-invalid", await TryAsync("two words", "correct horse battery"));
        Assert.Equal("password.weak", await TryAsync(OnlineSite.Name, "ninechars"));
        Assert.Equal("password.weak", await TryAsync(OnlineSite.Name, "ababababababab"));
        Assert.Equal("password.weak", await TryAsync(OnlineSite.Name, OnlineSite.Name.ToUpperInvariant()));
        Assert.Equal("online.second-step-wrong", await TryAsync(OnlineSite.Name, "correct horse battery", new SecretText("000000")));

        // After all that, the link still works.
        Assert.Equal(SignInStatus.SignedIn, (await online.SendAsync(new JoinOnline(code, OnlineSite.Name, OnlineSite.Password, online.NextCode()))).Status);
    }

    [Fact]
    public async Task A_name_belongs_to_one_person_in_all_businesses()
    {
        await using var site = (await OnlineSite.OpenAsync(server)).Site;
        await new OnlineSite(site).JoinAsync();

        site.SwitchTo(Guid.NewGuid());
        await site.SetUpAsync();
        var second = new OnlineSite(site);
        var code = (await second.InviteAsync()).Code;
        Assert.Equal("online.name-taken", await second.RefusalAsync(new JoinOnline(code, "AYESHA@example.com", OnlineSite.Password, second.NextCode())));
    }

    [Fact]
    public async Task A_wrong_password_a_wrong_code_and_a_used_code_get_the_same_answer()
    {
        await using var site = (await OnlineSite.OpenAsync(server)).Site;
        var online = new OnlineSite(site);
        await online.JoinAsync();
        var used = online.NextCode();
        Assert.Equal(SignInStatus.SignedIn, (await online.SignInAsync(code: used)).Status);

        var wrong = new SignInResult(SignInStatus.WrongPin, null, null);
        Assert.Equal(wrong, await online.SignInAsync(code: used));
        Assert.Equal(wrong, await online.SignInAsync(Wrong));
        Assert.Equal(wrong, await online.SignInAsync(code: new SecretText("000000")));

        // Somebody without an account.
        site.Role = StaffRole.Manager;
        Assert.Equal(wrong, await online.SignInAsync());
    }

    [Fact]
    public async Task Five_wrong_attempts_lock_the_account_for_five_minutes()
    {
        await using var site = (await OnlineSite.OpenAsync(server)).Site;
        var online = new OnlineSite(site);
        await online.JoinAsync();
        for (var i = 0; i < 5; i++) Assert.Equal(SignInStatus.WrongPin, (await online.SignInAsync(Wrong)).Status);

        var locked = site.Time.Now;
        Assert.Equal((SignInStatus.Locked, locked.AddMinutes(5)), (await online.SignInAsync() is var result ? (result.Status, result.Until) : default));
        site.Time.Now = locked.AddMinutes(5);
        Assert.Equal(SignInStatus.SignedIn, (await online.SignInAsync()).Status);
    }

    [Fact]
    public async Task Whoever_is_no_owner_any_more_is_refused_at_once()
    {
        await using var site = (await OnlineSite.OpenAsync(server)).Site;
        var online = new OnlineSite(site);
        await online.JoinAsync();
        await online.AskAsync(new ReadOpenDay());

        var other = Guid.NewGuid();
        var settings = Sample.Settings(site.Staff);
        await site.SendAsync(new ApplySettings(settings with { Staff = [.. settings.Staff, new StaffMember(other, "Bilal", StaffRole.Owner)] }));
        await using (var transaction = await site.Database.BeginAsync(site.Business, site.Site, Cancel))
        {
            await transaction.Settings.AddAsync(
                settings with { Staff = [new StaffMember(site.User, "Ayesha", StaffRole.Manager), new StaffMember(other, "Bilal", StaffRole.Owner)] }, Cancel);
            await transaction.CommitAsync();
        }

        Assert.Equal("online.owners-only", (await Assert.ThrowsAsync<CommandRefusedException>(() => online.AskAsync(new ReadOpenDay()))).Code);
        Assert.Equal("online.owners-only", await online.RefusalAsync(new SignOut()));
        Assert.Equal("online.owners-only", (await Assert.ThrowsAsync<CommandRefusedException>(() => online.SignInAsync())).Code);
        Assert.Equal("online.owners-only", await online.RefusalAsync(new InviteFirstOwner(site.User)));
    }

    [Fact]
    public async Task Signing_out_ends_one_browser_and_a_new_link_ends_all()
    {
        await using var site = (await OnlineSite.OpenAsync(server)).Site;
        var online = new OnlineSite(site);
        await online.JoinAsync();
        var (phone, laptop) = (Guid.NewGuid(), Guid.NewGuid());
        var onPhone = (await online.SendAsync(new SignInOnline(OnlineSite.Password, online.NextCode()), phone)).Code!;
        var onLaptop = (await online.SendAsync(new SignInOnline(OnlineSite.Password, online.NextCode()), laptop)).Code!;

        await online.SendAsync(new SignOut(), phone);
        Assert.Equal("staff.signed-out", await SignedOutAsync(online, onPhone));
        Assert.Equal(laptop, (await online.FindSessionAsync(onLaptop)).DeviceId);

        await online.SendAsync(new InviteOwner(site.User));
        Assert.Equal("staff.signed-out", await SignedOutAsync(online, onLaptop));
        Assert.Equal("online.owners-only", await online.RefusalAsync(new InviteOwner(site.Staff[StaffRole.Manager])));
    }

    [Fact]
    public async Task The_database_holds_no_password_no_code_and_no_readable_secret()
    {
        await using var site = (await OnlineSite.OpenAsync(server)).Site;
        var online = new OnlineSite(site);
        var id = Guid.NewGuid();
        var invitation = await online.InviteAsync();
        await online.SendAsync(new JoinOnline(invitation.Code, OnlineSite.Name, OnlineSite.Password, online.NextCode()));
        var command = new SignInOnline(OnlineSite.Password, online.NextCode());
        var signedIn = await online.SendAsync(command, commandId: id);

        var everything = await site.Raw.ReadEverythingAsync();
        Assert.Contains(OnlineSite.Name, everything, StringComparison.Ordinal);
        foreach (var secret in new[] { invitation.Code, OnlineSite.Password, online.Secret, signedIn.Code! })
            Assert.DoesNotContain(secret.Reveal(), everything, StringComparison.Ordinal);

        // A repeated message does not show the code again either.
        Assert.Equal(SecretText.Hidden, (await online.SendAsync(command, commandId: id)).Code!.Reveal());
    }

    private static async Task<string> SignedOutAsync(OnlineSite online, SecretText code) =>
        (await Assert.ThrowsAsync<CommandRefusedException>(() => online.FindSessionAsync(code))).Code;
}
