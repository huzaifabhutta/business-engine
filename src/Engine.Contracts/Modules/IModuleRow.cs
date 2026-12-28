namespace Engine.Contracts.Modules;

/// <summary>One row of a module's own table.</summary>
public interface IModuleRow
{
    /// <summary>Reads an ID.</summary>
    /// <param name="column">The name of the column.</param>
    /// <returns>The ID.</returns>
    Guid Id(string column);

    /// <summary>Reads text.</summary>
    /// <param name="column">The name of the column.</param>
    /// <returns>The text.</returns>
    string Text(string column);

    /// <summary>Reads text that may be missing.</summary>
    /// <param name="column">The name of the column.</param>
    /// <returns>The text, or null.</returns>
    string? TextOrNull(string column);

    /// <summary>Reads a whole number, such as an amount in paisa.</summary>
    /// <param name="column">The name of the column.</param>
    /// <returns>The number.</returns>
    long Number(string column);
}
