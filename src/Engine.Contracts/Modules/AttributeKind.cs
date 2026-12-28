namespace Engine.Contracts.Modules;

/// <summary>What an attribute can hold.</summary>
public enum AttributeKind
{
    /// <summary>Any words.</summary>
    Text,

    /// <summary>A number.</summary>
    Number,

    /// <summary>A date without time.</summary>
    Date,

    /// <summary>Yes or no.</summary>
    YesNo,

    /// <summary>One of a fixed list.</summary>
    Choice,
}
