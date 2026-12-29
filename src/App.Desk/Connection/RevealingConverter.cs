using System.Text.Json;
using System.Text.Json.Serialization;
using Engine.Contracts.Security;

namespace App.Desk.Connection;

/// <summary>A PIN and a key have to reach the site, although they are hidden everywhere else.</summary>
internal sealed class RevealingConverter : JsonConverter<SecretText>
{
    public override SecretText Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        new(reader.GetString() ?? throw new JsonException("A secret is missing."));

    public override void Write(Utf8JsonWriter writer, SecretText value, JsonSerializerOptions options) => writer.WriteStringValue(value.Reveal());
}
