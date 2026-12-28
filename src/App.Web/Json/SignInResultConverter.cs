using System.Text.Json;
using System.Text.Json.Serialization;
using Engine.Contracts.Security;
using Engine.Runtime.Json;

namespace App.Web.Json;

/// <summary>
/// The only place where a secret is written. The device needs its code once, in the answer to the sign-in.
/// The engine keeps no code, so a repeated command gets none, and the person signs in again.
/// </summary>
internal sealed class SignInResultConverter : JsonConverter<SignInResult>
{
    public override SignInResult? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize<SignInResult>(ref reader, EngineJson.Options);

    public override void Write(Utf8JsonWriter writer, SignInResult value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        writer.WriteString("status", value.Status.ToString());
        writer.WriteString("code", value.Code?.Reveal() is { } code && code != SecretText.Hidden ? code : null);
        writer.WritePropertyName("until");
        JsonSerializer.Serialize(writer, value.Until, options);
        writer.WriteEndObject();
    }
}
