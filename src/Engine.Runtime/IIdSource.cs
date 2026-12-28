namespace Engine.Runtime;

/// <summary>Gives new IDs. They are passed in, so that tests can repeat them.</summary>
public interface IIdSource
{
    /// <summary>Creates an ID that nobody else has. Later IDs sort after earlier ones.</summary>
    /// <returns>The new ID.</returns>
    Guid Create();
}
