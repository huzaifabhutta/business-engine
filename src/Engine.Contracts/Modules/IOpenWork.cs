namespace Engine.Contracts.Modules;

/// <summary>Says what of a part or module is still going on. It can be switched off only when nothing is.</summary>
public interface IOpenWork
{
    /// <summary>Looks for it.</summary>
    /// <param name="context">The site, and the module's own tables.</param>
    /// <param name="cancel">Set when the time limit for modules has passed.</param>
    /// <returns>What people call each of them, such as the name of a place.</returns>
    Task<IReadOnlyList<string>> FindAsync(ModuleContext context, CancellationToken cancel);
}
