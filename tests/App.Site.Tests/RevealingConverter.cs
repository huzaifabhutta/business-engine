using System.Text.Json;
using System.Text.Json.Serialization;
using Engine.Contracts.Security;

namespace App.Site.Tests;

/// <summary>A real device sends its secrets, so the test device has to write them too.</summary>
internal sealed class RevealingConverter : JsonConverter<SecretText>
{
    public override SecretText Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => new(reader.GetString()!);

    public override void Write(Utf8JsonWriter writer, SecretText value, JsonSerializerOptions options) => writer.WriteStringValue(value.Reveal());
}
