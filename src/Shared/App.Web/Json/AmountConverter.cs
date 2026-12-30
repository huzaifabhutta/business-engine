using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Engine.Runtime.Json;

namespace App.Web.Json;

/// <summary>Writes amounts as text with at least two decimals, such as "1900.00", so that no program rounds them by accident.</summary>
internal sealed class AmountConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        JsonSerializer.Deserialize<decimal>(ref reader, EngineJson.Options);

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString("0.00##########################", CultureInfo.InvariantCulture));
}
