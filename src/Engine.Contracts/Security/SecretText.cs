using System.Text.Json;
using System.Text.Json.Serialization;

namespace Engine.Contracts.Security;

/// <summary>A PIN, key or code. It can be read, but it shows only stars wherever it is written.</summary>
/// <param name="value">The secret.</param>
[JsonConverter(typeof(HidingConverter))]
public sealed class SecretText(string value)
{
    /// <summary>What is written instead.</summary>
    public const string Hidden = "***";

    /// <summary>The secret itself. Never put it into a message, a log or a record.</summary>
    /// <returns>The secret.</returns>
    public string Reveal() => value;

    /// <inheritdoc/>
    public override string ToString() => Hidden;

    /// <summary>Reads secrets, and never writes them.</summary>
    private sealed class HidingConverter : JsonConverter<SecretText>
    {
        public override SecretText Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            new(reader.GetString() ?? throw new JsonException("A secret is missing."));

        public override void Write(Utf8JsonWriter writer, SecretText value, JsonSerializerOptions options) => writer.WriteStringValue(Hidden);
    }
}
