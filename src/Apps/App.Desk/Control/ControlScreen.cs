using App.Desk.Parts;
using App.Desk.Words;

namespace App.Desk.Control;

/// <summary>A page of the control panel of the main computer. While it is open, it looks again and again, because the system can also stop by itself.</summary>
/// <param name="work">What the pages share.</param>
/// <param name="page">Which one it is, or belongs to.</param>
internal abstract class ControlScreen(ControlWork work, ControlPage page) : DeskScreen
{
    private readonly ControlPages _pages = new(work, page);
    private bool _isOpen = true;

    /// <inheritdoc/>
    public override string Title => Work.NameOf(page);

    /// <inheritdoc/>
    public sealed override bool HasPages => true;

    /// <inheritdoc/>
    public sealed override IReadOnlyList<Part> Parts => [.. Main, _pages.Part];

    /// <inheritdoc/>
    public sealed override IReadOnlyList<DeskAction> Actions =>
    [
        .. Own, .. _pages.Actions,
        .. Back is null ? Array.Empty<DeskAction>() : [new(Words[page == ControlPage.Overview ? "sign-in.back" : "back"], DeskKey.Escape, Back)],
    ];

    /// <summary>What the pages share.</summary>
    internal ControlWork Work { get; } = work;

    /// <summary>The app.</summary>
    protected Desk Desk => Work.Desk;

    /// <summary>The words of the person.</summary>
    protected DeskWords Words => Work.Desk.Words;

    /// <summary>What this page is about, in the order of the Tab key.</summary>
    protected abstract IReadOnlyList<Part> Main { get; }

    /// <summary>What can be done on this page.</summary>
    protected virtual IReadOnlyList<DeskAction> Own => [];

    /// <summary>Every page leads back to the first one, and that one back to whoever opened the control panel.</summary>
    internal override Func<Task>? Back => page == ControlPage.Overview ? Work.Leave : () => Work.GoAsync(ControlPage.Overview);

    /// <summary>Shows what is known now.</summary>
    public void Show()
    {
        if (!_isOpen) return;
        Fill();
        _pages.Show();
        _pages.Yield(this, Main.FirstOrDefault(p => p.IsShown));
        Refresh();
    }

    /// <inheritdoc/>
    internal override Task OpenAsync()
    {
        Show();
        Desk.Follow(LookAsync());
        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    internal override Task UpdateAsync(string? type) => type is null || type.StartsWith("device.", StringComparison.Ordinal) ? ReadAsync() : Task.CompletedTask;

    /// <inheritdoc/>
    internal override void Close() => _isOpen = false;

    /// <summary>Reads what the page shows.</summary>
    protected virtual Task ReadAsync() => Work.ReadAsync();

    /// <summary>Fills the parts with what is known now.</summary>
    protected abstract void Fill();

    private async Task LookAsync()
    {
        // When the app ends, nothing takes time any more, and this would go round for ever.
        var session = Desk.Session;
        while (_isOpen && !session.IsCancellationRequested)
        {
            await ReadAsync().ConfigureAwait(true);
            await Task.Delay(Desk.Times.Look, session).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        }
    }
}
