using App.Desk.Parts;
using App.Site.Practice;
using Engine.Contracts.Security;

namespace App.Desk.Control;

/// <summary>The switch in the control panel that turns the sandbox on and off.</summary>
/// <param name="desk">The app.</param>
/// <param name="goLive">Leads to the steps for going live, or null if this person may not take them.</param>
/// <param name="changed">Shows afterwards how it is.</param>
internal sealed class SandboxPart(Desk desk, Func<Task>? goLive, Func<Task> changed)
{
    /// <summary>It is ready after a few seconds, also on a slow computer.</summary>
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(30);

    private const string Printing = "printing";

    private TestDatabaseInfo? _info;

    /// <summary>The list with the switch of the sandbox, and while it is on, the one for its printing.</summary>
    public ListPart Part => field ??= new ListPart(desk.Words["environment"], row => row.Subject is Printing ? SwitchPrintingAsync() : SwitchAsync());

    /// <summary>Asks how it is now.</summary>
    public async Task<TestDatabaseInfo> ReadAsync() => await desk.Client.AskAsync(new ReadTestDatabase(), desk.Session).ConfigureAwait(true);

    /// <summary>Shows how it is now.</summary>
    /// <param name="info">What the site said.</param>
    public void Show(TestDatabaseInfo info)
    {
        _info = info;
        Part.Fill(!MayUse(info) ? [] : info.State == TestDatabaseState.Open ? [Describe(info), DescribePrinting(info)] : [Describe(info)]);
    }

    private bool MayUse(TestDatabaseInfo info) =>
        info.State == TestDatabaseState.Only ? goLive is not null : desk.Person?.May(EnginePermissions.OpenTestDatabase) == true;

    private Row Describe(TestDatabaseInfo info)
    {
        var isOn = info.State is TestDatabaseState.Only or TestDatabaseState.Open or TestDatabaseState.Changing;
        return new Row(desk.Words["environment.sandbox"])
        {
            Detail = desk.Words[$"environment.{info.State}"],
            Value = desk.Words[isOn ? "environment.on" : "environment.off"],
            Switch = isOn,
            Subject = nameof(SandboxPart),
        };
    }

    private Row DescribePrinting(TestDatabaseInfo info) => new(desk.Words["environment.printing"])
    {
        Detail = desk.Words[info.Prints ? "environment.prints" : "environment.prints-nothing"],
        Value = desk.Words[info.Prints ? "environment.on" : "environment.off"],
        Switch = info.Prints,
        Subject = Printing,
    };

    private async Task SwitchPrintingAsync()
    {
        await desk.Client.SendAsync(new OpenTestDatabase(true, _info?.Prints == false), desk.Session).ConfigureAwait(true);
        await changed().ConfigureAwait(true);
    }

    private async Task SwitchAsync()
    {
        switch (_info?.State)
        {
            case TestDatabaseState.Only:
                await (goLive?.Invoke() ?? Task.CompletedTask).ConfigureAwait(true);
                break;
            case TestDatabaseState.Open:
                await desk.Client.SendAsync(new OpenTestDatabase(false), desk.Session).ConfigureAwait(true);
                await changed().ConfigureAwait(true);
                break;
            case TestDatabaseState.Closed or TestDatabaseState.Failed:
                await desk.Client.SendAsync(new OpenTestDatabase(true), desk.Session).ConfigureAwait(true);
                await EnterAsync().ConfigureAwait(true);
                break;
        }
    }

    /// <summary>Whoever turned it on wants to work in it, so this window changes to it as soon as it is ready.</summary>
    private async Task EnterAsync()
    {
        var started = desk.Time.GetTimestamp();
        var info = await ReadAsync().ConfigureAwait(true);
        while (info.State == TestDatabaseState.Changing && desk.Time.GetElapsedTime(started) < LongestWait)
        {
            Show(info);
            await Task.Delay(desk.Times.Again, desk.Session).ConfigureAwait(true);
            info = await ReadAsync().ConfigureAwait(true);
        }

        await desk.Client.FindSiteAsync(desk.Session).ConfigureAwait(true);
        if (info.State == TestDatabaseState.Open) await desk.ChangeEnvironmentAsync().ConfigureAwait(true);
        else await changed().ConfigureAwait(true);
    }
}
