using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using App.Web.Json;

namespace App.Cloud.Tests.Online;

/// <summary>Makes up a content that every command and query can read, so that a refusal has nothing to do with its form.</summary>
internal static class AnyContent
{
    /// <summary>Fills in whatever is needed.</summary>
    /// <param name="type">The command or query.</param>
    /// <param name="known">Values to use for properties of these names, instead of made up ones.</param>
    public static JsonNode Of(Type type, IReadOnlyDictionary<string, object>? known = null)
    {
        var content = Make(type, known ?? new Dictionary<string, object>())!;
        Assert.NotNull(content.Deserialize(type, ApiJson.Options));
        return content;
    }

    private static JsonNode? Make(Type type, IReadOnlyDictionary<string, object> known)
    {
        if (Nullable.GetUnderlyingType(type) is not null) return null;
        if (type.IsEnum) return JsonValue.Create(Enum.GetNames(type)[0]);
        if (type == typeof(Guid)) return JsonValue.Create(Guid.NewGuid());
        if (type == typeof(bool)) return JsonValue.Create(false);
        if (type == typeof(decimal)) return JsonValue.Create("1");
        if (type == typeof(char)) return JsonValue.Create(";");
        if (type.IsPrimitive) return JsonValue.Create(1);
        if (type == typeof(DateOnly)) return JsonValue.Create("2026-12-28");
        if (type == typeof(DateTimeOffset)) return JsonValue.Create("2026-12-28T10:00:00Z");
        if (type == typeof(TimeSpan) || type == typeof(TimeOnly)) return JsonValue.Create("10:00:00");
        var info = ApiJson.Options.GetTypeInfo(type);
        if (info.Kind is JsonTypeInfoKind.Enumerable) return new JsonArray();
        if (info.Kind is JsonTypeInfoKind.None) return JsonValue.Create("1");
        var content = new JsonObject();
        if (info.Kind is JsonTypeInfoKind.Dictionary) return content;
        foreach (var property in info.Properties.Where(p => p.IsRequired || p.AssociatedParameter is not null))
            content[property.Name] = known.TryGetValue(property.Name, out var value) ? JsonSerializer.SerializeToNode(value, ApiJson.Options) : Make(property.PropertyType, known);
        return content;
    }
}
