using System.Text.Json.Serialization;

namespace App.Site.Health;

/// <summary>What must work on the main computer, in the order in which one depends on the other.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SitePart>))]
public enum SitePart
{
    /// <summary>The program itself, with its records.</summary>
    Server,

    /// <summary>The way in for tablets and phones.</summary>
    Sharing,

    /// <summary>All printers.</summary>
    Printers,

    /// <summary>The connection to the tax authority.</summary>
    Tax,

    /// <summary>The copy of all records on the internet.</summary>
    OnlineCopy,

    /// <summary>The backup of each night.</summary>
    Backup,

    /// <summary>The licence of this computer.</summary>
    Licence,
}
