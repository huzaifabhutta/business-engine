namespace App.Desk.Connection;

/// <summary>What this computer remembers for the app. It is kept as a secret, because the key of the device is in it.</summary>
public interface IDeskStore
{
    /// <summary>Reads something.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The text, or null if there is none.</returns>
    string? Read(string name);

    /// <summary>Keeps something, also when the program ends right after it.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="text">The text.</param>
    void Write(string name, string text);
}
