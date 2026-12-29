namespace App.Desk.Parts;

/// <summary>What a key or a click does.</summary>
/// <param name="Source">What does it. The same one does not start again while it is still at work.</param>
/// <param name="Run">Does it.</param>
internal sealed record DeskStep(object Source, Func<Task> Run)
{
    /// <summary>Something that is done at once.</summary>
    public static DeskStep Now(object source, Action run) => new(source, () =>
    {
        run();
        return Task.CompletedTask;
    });
}
