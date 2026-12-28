using System.Globalization;
using Engine.Contracts.Modules;

namespace Engine.Runtime.Modules;

/// <summary>Checks the text of an attribute against its definition.</summary>
internal static class AttributeValues
{
    public static bool Fits(AttributeDefinition definition, string value) => definition.Kind switch
    {
        AttributeKind.Text => true,
        AttributeKind.Number => decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _),
        AttributeKind.Date => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
        AttributeKind.YesNo => value is "true" or "false",
        AttributeKind.Choice => definition.Choices?.Contains(value) == true,
        _ => false,
    };
}
