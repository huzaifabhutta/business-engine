namespace App.Desk.Parts;

/// <summary>What a person sees at one time. A window draws it, and all rules are here.</summary>
public abstract class DeskScreen : Observable
{
    private Part? _active;

    /// <summary>What it is about.</summary>
    public abstract string Title { get; }

    /// <summary>What to read.</summary>
    public virtual IReadOnlyList<Fact> Facts => [];

    /// <summary>What keys can work on, in the order of the Tab key.</summary>
    public virtual IReadOnlyList<Part> Parts => [];

    /// <summary>What can be done.</summary>
    public virtual IReadOnlyList<DeskAction> Actions => [];

    /// <summary>The part that keys work on.</summary>
    public Part? Active
    {
        get
        {
            // Another one takes over when it is not shown any more.
            if (_active is null || !_active.IsShown || !Parts.Contains(_active)) Activate(Parts.FirstOrDefault(p => p.IsShown));
            return _active;
        }
    }

    /// <summary>Whether Escape goes back from here.</summary>
    public bool HasBack => Back is not null;

    /// <summary>Whether the names of its pages stand at the edge. Everything else then stands below each other, because a page has only a few things.</summary>
    public virtual bool HasPages => false;

    /// <summary>What Escape does, or null for nothing.</summary>
    internal virtual Func<Task>? Back => null;

    /// <summary>Begins. The screen is already shown.</summary>
    internal virtual Task OpenAsync() => Task.CompletedTask;

    /// <summary>Hears that something happened at the site.</summary>
    /// <param name="type">What, or null for anything.</param>
    internal virtual Task UpdateAsync(string? type) => Task.CompletedTask;

    /// <summary>Another screen takes its place.</summary>
    internal virtual void Close()
    {
    }

    internal void Activate(Part? part)
    {
        if (ReferenceEquals(part, _active)) return;
        if (_active is not null) _active.IsActive = false;
        _active = part;
        if (part is not null) part.IsActive = true;
        if (part is TextPart field) field.Mark();
        Changed(nameof(Active));
    }

    internal DeskStep? Press(DeskKey key) => key switch
    {
        DeskKey.Escape => Back is { } back ? new DeskStep((this, key), back) : null,
        DeskKey.Tab => DeskStep.Now(this, () => Move(1)),
        DeskKey.BackTab => DeskStep.Now(this, () => Move(-1)),
        _ => PressActive(key) ?? (Actions.FirstOrDefault(a => a.Key == key && a.IsEnabled) is { } action ? Click(action) : null) ?? PressOther(key),
    };

    /// <summary>A key that neither the active part nor an action uses.</summary>
    internal virtual DeskStep? PressOther(DeskKey key) => null;

    internal DeskStep Click(DeskAction action) => new((this, action.Key), () => action.IsEnabled ? action.RunAsync() : Task.CompletedTask);

    /// <summary>Lets the window draw everything again.</summary>
    protected void Refresh() => Changed();

    private DeskStep? PressActive(DeskKey key)
    {
        // Before anything is typed, the arrows go on in the list below the field.
        if (Active is TextPart { Text: "", List: { IsShown: true } list } && key is DeskKey.Up or DeskKey.Down && Parts.Contains(list)) Activate(list);
        return Active?.Press(key);
    }

    private void Move(int by)
    {
        Part[] shown = [.. Parts.Where(p => p.IsShown)];
        if (shown.Length > 0) Activate(shown[(Array.IndexOf(shown, Active) + by + shown.Length) % shown.Length]);
    }
}
