namespace App.Desk.Parts;

/// <summary>One row of a list.</summary>
/// <param name="Title">The largest words.</param>
public sealed record Row(string Title)
{
    /// <summary>Before the title, such as how many.</summary>
    public string? Count { get; init; }

    /// <summary>More about it.</summary>
    public string? Detail { get; init; }

    /// <summary>At the end of the row, such as an amount.</summary>
    public string? Value { get; init; }

    /// <summary>Something that stands out, such as "not saved".</summary>
    public string? Badge { get; init; }

    /// <summary>The heading above it. Rows with the same one stand together.</summary>
    public string? Group { get; init; }

    /// <summary>Whether it is in use or switched on.</summary>
    public bool IsOn { get; init; }

    /// <summary>What it stands for, so that it stays chosen when the list is made again.</summary>
    internal object? Subject { get; init; }
}
