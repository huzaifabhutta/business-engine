namespace App.Desk.Parts;

/// <summary>How a fact stands out.</summary>
public enum FactKind
{
    /// <summary>An ordinary line.</summary>
    Plain,

    /// <summary>Small explaining words.</summary>
    Hint,

    /// <summary>Something that needs care.</summary>
    Warning,

    /// <summary>The largest words on the screen, such as the change to give back.</summary>
    Large,
}
