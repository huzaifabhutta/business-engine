using App.Desk.Connection;
using App.Desk.Parts;
using App.Site.Printing;

namespace App.Desk.Control;

/// <summary>
/// Asks what came out of a printer. Only a person can see that. What the printer itself reports, such as no paper, is said without asking.
/// </summary>
/// <param name="desk">The app.</param>
/// <param name="printer">The name of the printer.</param>
/// <param name="changePaper">Opens the printer, to choose the other paper.</param>
internal sealed class TestPageForm(Desk desk, string printer, Func<Task> changePaper)
{
    private readonly DeskForm _form = new(desk.Words["printers.did-print"]);
    private string? _help;
    private Fact? _problem;

    /// <summary>Shows the question.</summary>
    public void Open()
    {
        _form.Do =
        [
            new(desk.Words["printers.nothing"], DeskKey.F6, () => HelpAsync("printers.nothing-help")),
            new(desk.Words["printers.strange"], DeskKey.F7, () => HelpAsync("printers.strange-help")),
            new(desk.Words["printers.cut"], DeskKey.F8, ChangePaperAsync),
            new(desk.Words["printers.again"], DeskKey.F5, PrintAgainAsync),
            new(desk.Words["printers.looks-right"], DeskKey.Enter, EndAsync) { IsMain = true },
        ];
        Draw();
        desk.Open(_form);
        desk.Follow(WatchAsync());
    }

    private void Draw() => _form.Say(
    [
        new(string.Empty, desk.Words["printers.did-print-hint", ("name", printer)]),
        .. _problem is { } problem ? [problem] : Array.Empty<Fact>(),
        .. _help is { } help ? [new(string.Empty, desk.Words[help])] : Array.Empty<Fact>(),
    ]);

    private Task HelpAsync(string help)
    {
        _help = help;
        Draw();
        return Task.CompletedTask;
    }

    private Task EndAsync()
    {
        desk.Close(_form);
        desk.Say(desk.Words["printers.works", ("name", printer)]);
        return Task.CompletedTask;
    }

    private Task ChangePaperAsync()
    {
        desk.Close(_form);
        return changePaper();
    }

    private async Task PrintAgainAsync()
    {
        await desk.Client.SendAsync(new PrintTestPage(printer), desk.Session).ConfigureAwait(true);
        _help = null;
        Draw();
        desk.Say(desk.Words["printers.test-sent"]);
    }

    /// <summary>Looks at the printer while the question is open.</summary>
    private async Task WatchAsync()
    {
        while (desk.IsOpen(_form) && !desk.Session.IsCancellationRequested)
        {
            try
            {
                var problem = (await desk.Client.AskAsync(new ReadPrinters(), desk.Session).ConfigureAwait(true)).Printers.FirstOrDefault(p => p.Name == printer)?.Problem;
                var fact = problem is null ? null : new Fact(string.Empty, $"{printer}: {desk.Words[$"printer.{problem}"]}. {desk.Words[$"printer.{problem}.do"]}", FactKind.Warning);
                if (fact != _problem)
                {
                    _problem = fact;
                    Draw();
                }
            }
            catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
            {
                // It looks again soon.
            }

            await Task.Delay(desk.Times.Look, desk.Session).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        }
    }
}
