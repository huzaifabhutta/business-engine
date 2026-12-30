using App.Desk.Connection;
using App.Desk.Parts;
using Engine.Contracts.Security;

namespace App.Desk.Start;

/// <summary>Who works here.</summary>
internal sealed class PeopleScreen : DeskScreen
{
    private readonly Desk _desk;
    private readonly ListPart _people;
    private SiteInfo _site;
    private bool _isOpen = true;

    public PeopleScreen(Desk desk, SiteInfo site)
    {
        (_desk, _site) = (desk, site);
        _people = new ListPart(desk.Words["sign-in.who"], row => desk.GoAsync(new PinScreen(desk, _site, (StaffInfo)row.Subject!, () => desk.GoAsync(new PeopleScreen(desk, _site)))))
        {
            Shape = ListShape.Tiles,
        };
        Fill();
    }

    public override string Title => _desk.Words["sign-in.who"];

    public override IReadOnlyList<Fact> Facts => [new(string.Empty, $"{_site.BusinessName}, {_site.SiteName}")];

    public override IReadOnlyList<Part> Parts => [_people];

    public override IReadOnlyList<DeskAction> Actions => [new(_desk.Words["language"], DeskKey.F12, _desk.SwitchLanguageAsync)];

    internal override Task OpenAsync()
    {
        _desk.Follow(LookAsync(_desk.Session));
        return Task.CompletedTask;
    }

    internal override void Close() => _isOpen = false;

    /// <summary>Someone who was added a moment ago finds their name here, and someone who was removed is gone.</summary>
    private async Task LookAsync(CancellationToken cancel)
    {
        while (_isOpen && !cancel.IsCancellationRequested)
        {
            await Task.Delay(_desk.Times.Look, cancel).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
            try
            {
                if (await _desk.Client.FindSiteAsync(cancel).ConfigureAwait(true) is { IsClosing: true } && _isOpen && !_desk.Client.IsAtHome)
                {
                    _desk.LeaveSandbox();
                    return;
                }

                var site = await _desk.Client.ReadSiteAsync(_desk.Words.Language, cancel).ConfigureAwait(true);
                if (!_isOpen) return;
                _desk.ShowEnvironment();
                if (site.Staff.SequenceEqual(_site.Staff)) continue;
                _site = site;
                Fill();
                Refresh();
            }
            catch (NoConnectionException) when (_isOpen && !_desk.Client.IsAtHome)
            {
                _desk.LeaveSandbox();
                return;
            }
            catch (Exception problem) when (problem is SiteRefusedException or NoConnectionException or OperationCanceledException)
            {
                // It looks again soon. Whoever chooses a name meanwhile is told what is wrong.
            }
        }
    }

    private void Fill() => _people.Fill(_site.Staff.Where(s => s.Role != StaffRole.Technician || _desk is { IsMainComputer: true, Client.IsAtHome: true }).Select(s => new Row(s.Name) { Detail = _desk.Words[$"role.{s.Role}"], Subject = s }));
}
