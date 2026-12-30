namespace App.Desk.Parts;

/// <summary>One way to take a row at once, such as a size. It has a button of its own on the row.</summary>
/// <param name="Label">What it is called.</param>
/// <param name="Value">What it costs.</param>
/// <param name="IsEnabled">Whether it can be taken now.</param>
public sealed record RowChoice(string Label, string Value, bool IsEnabled)
{
    /// <summary>What it stands for.</summary>
    internal object? Subject { get; init; }
}
