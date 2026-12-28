namespace Engine.Core.Taxes;

/// <summary>Whether sales are real.</summary>
public enum OperatingMode
{
    /// <summary>For trying things out. Nothing is a real invoice.</summary>
    Test,

    /// <summary>Real sales.</summary>
    Live,
}
