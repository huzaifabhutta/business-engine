using System.Text.Json.Serialization;

namespace App.Site.Health;

/// <summary>How much someone should care about a part.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PartLevel>))]
public enum PartLevel
{
    /// <summary>It works.</summary>
    Good,

    /// <summary>The business does not use it, or nobody can know at present.</summary>
    Off,

    /// <summary>Work goes on, but someone should do something soon.</summary>
    Warning,

    /// <summary>Something that people need does not work now.</summary>
    Problem,
}
