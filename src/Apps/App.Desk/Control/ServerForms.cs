using App.Desk.Connection;
using App.Desk.Dialogs;
using App.Desk.Parts;
using App.Site.Backups;
using App.Site.Printing;
using Engine.Contracts.Commands;
using Engine.Contracts.Security;

namespace App.Desk.Control;

/// <summary>Asks before the server stops or something is sent to it from the control panel, because everyone in the building depends on it.</summary>
/// <param name="desk">The app.</param>
/// <param name="control">Starts and stops the server.</param>
/// <param name="change">Does it, and shows meanwhile that something happens.</param>
internal sealed class ServerForms(Desk desk, ISiteControl control, Func<Func<Task>, Task> change)
{
    /// <summary>Longer than a server that works needs to name the staff.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);

    /// <summary>Whether somebody may stop what everyone works with. A technician does not know whether that is a good moment.</summary>
    private static bool MayInterrupt(StaffInfo someone) => someone.Role != StaffRole.Technician && someone.May(EnginePermissions.ManageDevices);

    /// <summary>Stops it, with the PIN of a manager.</summary>
    public async Task AskToStopAsync()
    {
        var staff = await FindStaffAsync().ConfigureAwait(true);
        var helper = staff.Count == 0 ? null : new Helper(desk, staff, desk.Person, MayInterrupt);
        var form = new DeskForm(desk.Words["desk.control.stop"], [.. helper?.Parts ?? []]);
        form.Say(new Fact(string.Empty, desk.Words["desk.control.stop-hint"], FactKind.Warning), new(string.Empty, desk.Words["desk.control.stop-instead"]));
        form.Do =
        [
            new(desk.Words["desk.control.stop"], DeskKey.Enter, StopAsync, () => helper?.IsReady != false) { IsDanger = true },
            new(desk.Words["desk.control.restart"], DeskKey.F8, () => RestartAsync(form)),
        ];
        foreach (var field in form.Parts.OfType<TextPart>()) field.Typed = form.Update;
        desk.Open(form);

        async Task StopAsync()
        {
            // First the PIN, and then the server. Afterwards, nobody could be signed out any more.
            if (helper is not null && !await helper.DoAsync(form, _ => Task.CompletedTask).ConfigureAwait(true)) return;
            desk.Close(form);
            await change(control.StopAsync).ConfigureAwait(true);
        }
    }

    /// <summary>Stops it and starts it again. That takes a moment and loses nothing, so everyone at this computer may do it.</summary>
    public Task AskToRestartAsync()
    {
        var form = new DeskForm(desk.Words["desk.control.restart"]);
        form.Say(new Fact(string.Empty, desk.Words["desk.control.restart-hint"]));
        form.Do = [new(desk.Words["desk.control.restart"], DeskKey.Enter, () => RestartAsync(form)) { IsMain = true }];
        desk.Open(form);
        return Task.CompletedTask;
    }

    /// <summary>Makes a backup before the night, for example before work on the computer.</summary>
    public Task AskToBackUpAsync()
    {
        var form = new DeskForm(desk.Words["desk.control.back-up"]);
        form.Say(new Fact(string.Empty, desk.Words["desk.control.back-up-hint"]));
        form.Do = [new(desk.Words["desk.control.back-up"], DeskKey.Enter, () => SendAsync(form, new MakeBackup(), desk.Words["desk.control.back-up-started"])) { IsMain = true }];
        desk.Open(form);
        return Task.CompletedTask;
    }

    /// <summary>Prints a test page, to see whether a printer works.</summary>
    /// <param name="printer">Its name.</param>
    public Task AskToPrintAsync(string printer)
    {
        var form = new DeskForm($"{desk.Words["printers.test"]}: {printer}");
        form.Do = [new(desk.Words["printers.test"], DeskKey.Enter, () => SendAsync(form, new PrintTestPage(printer), desk.Words["printers.test-sent"])) { IsMain = true }];
        desk.Open(form);
        return Task.CompletedTask;
    }

    private async Task SendAsync(DeskForm form, ICommand<bool> command, string answer)
    {
        await desk.Client.SendAsync(command, desk.Session).ConfigureAwait(true);
        desk.Close(form);
        desk.Say(answer);
    }

    private Task RestartAsync(DeskForm form)
    {
        desk.Close(form);
        return change(async () =>
        {
            await control.StopAsync().ConfigureAwait(true);

            // Also if somebody signs out meanwhile. A server that was only stopped would be the worst end.
            await control.StartAsync(CancellationToken.None).ConfigureAwait(true);
        });
    }

    /// <summary>A server that is not set up or does not answer knows no manager. Then nobody can be asked, and it may be stopped all the same.</summary>
    private async Task<IReadOnlyList<StaffInfo>> FindStaffAsync()
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(desk.Session);
        limit.CancelAfter(Patience);
        try
        {
            return (await desk.Client.ReadSiteAsync(desk.Words.Language, limit.Token).ConfigureAwait(true)).Staff;
        }
        catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException || (problem is OperationCanceledException && !desk.Session.IsCancellationRequested))
        {
            return [];
        }
    }
}
