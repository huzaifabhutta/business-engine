namespace App.Desk.Parts;

/// <summary>What a shape in a drawing is.</summary>
public enum PlanShapeKind
{
    /// <summary>The line around everything.</summary>
    Outline,

    /// <summary>A wall.</summary>
    Wall,

    /// <summary>An opening in the outline.</summary>
    Gap,

    /// <summary>A thin line, such as the way in which a door opens.</summary>
    Thin,

    /// <summary>Something large that stands still, with its name.</summary>
    Fixture,

    /// <summary>A seat.</summary>
    Seat,

    /// <summary>A broad line between rows that belong together.</summary>
    Link,
}
