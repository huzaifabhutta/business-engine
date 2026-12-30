using Engine.Runtime.Settings;

namespace Engine.Runtime.Taxes;

/// <summary>Begins the real records of a site that has only tried things out until now. They never stand in the same database as test sales.</summary>
public interface ILiveStart
{
    /// <summary>Gets the real database ready. The site changes to it by itself, right after this command.</summary>
    /// <param name="connection">The checked numbers and codes for real sales.</param>
    /// <param name="moment">The site, and the owner who wants it.</param>
    /// <param name="cancel">Stops the work. Then the site goes on testing.</param>
    /// <returns>A task that ends when nothing can stop it any more, not even a power cut.</returns>
    Task PrepareAsync(TaxSubmission connection, SiteMoment moment, CancellationToken cancel);
}
