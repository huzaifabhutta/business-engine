namespace App.DemoKit;

/// <summary>An invented business of one kind. It enters everything with the same commands that the screens send.</summary>
public interface IDemoBusiness
{
    /// <summary>Its IDs.</summary>
    DemoSite Site { get; }

    /// <summary>Works with this program from now on. It is started again once the past days are played.</summary>
    /// <param name="program">The program that runs.</param>
    void Use(DemoProgram program);

    /// <summary>Enters its settings, its staff and what it sells.</summary>
    /// <param name="cancel">Stops the work.</param>
    Task SetUpAsync(CancellationToken cancel);

    /// <summary>Plays one day.</summary>
    /// <param name="day">The business day.</param>
    /// <param name="until">Nothing after this happens. Null is a whole day with its closing.</param>
    /// <param name="cancel">Stops playing.</param>
    Task PlayDayAsync(DateOnly day, DateTimeOffset? until, CancellationToken cancel);

    /// <summary>Goes on with the last day, so that the demonstration does not begin with nothing to do.</summary>
    /// <param name="now">The real time.</param>
    /// <param name="cancel">Stops playing.</param>
    Task ContinueAsync(DateTimeOffset now, CancellationToken cancel);
}
