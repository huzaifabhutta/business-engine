using Engine.Contracts.Catalog;

namespace App.Desk.Parts;

/// <summary>One row of a list.</summary>
/// <param name="Title">The largest words.</param>
public sealed record Row(string Title)
{
    /// <summary>Before the title, such as how many.</summary>
    public string? Count { get; init; }

    /// <summary>The same name in the second language of the business.</summary>
    public string? SecondTitle { get; init; }

    /// <summary>The colour of the group that it belongs to.</summary>
    public GroupColor? Color { get; init; }

    /// <summary>More about it.</summary>
    public string? Detail { get; init; }

    /// <summary>What stands between the title and the value in a wide row.</summary>
    public string? Middle { get; init; }

    /// <summary>At the end of the row, such as an amount.</summary>
    public string? Value { get; init; }

    /// <summary>Something that stands out, such as "not saved".</summary>
    public string? Badge { get; init; }

    /// <summary>The heading above it. Rows with the same one stand together.</summary>
    public string? Group { get; init; }

    /// <summary>Whether it is in use or switched on.</summary>
    public bool IsOn { get; init; }

    /// <summary>Whether a switch at its end is on. Null if it has none.</summary>
    public bool? Switch { get; init; }

    /// <summary>What somebody should see from far away.</summary>
    public RowTone Tone { get; init; }

    /// <summary>Where it stands in the drawing of its group. Null in other lists, or if it found no place there.</summary>
    public RowSpot? Spot { get; init; }

    /// <summary>Ways to take it at once, without a question. Empty if there is only one.</summary>
    public IReadOnlyList<RowChoice> Choices { get; init; } = [];

    /// <summary>How many of it somebody took already.</summary>
    public string? Taken { get; init; }

    /// <summary>What it is worth, if it is a banknote.</summary>
    public decimal? Worth { get; init; }

    /// <summary>The key that also does what a press on it does, if there is one.</summary>
    public DeskKey? Key { get; init; }

    /// <summary>Whether it stands back, because something else was chosen or has to be done first.</summary>
    public bool IsFaint { get; init; }

    /// <summary>What it stands for, so that it stays chosen when the list is made again.</summary>
    internal object? Subject { get; init; }
}
