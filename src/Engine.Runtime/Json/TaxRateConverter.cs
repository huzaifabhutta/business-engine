using System.Text.Json;
using System.Text.Json.Serialization;
using Engine.Core.Taxes;

namespace Engine.Runtime.Json;

internal sealed class TaxRateConverter : JsonConverter<TaxRate>
{
    public override TaxRate Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        new(DecimalConverter.ReadExact(ref reader));

    public override void Write(Utf8JsonWriter writer, TaxRate value, JsonSerializerOptions options) =>
        DecimalConverter.WriteExact(writer, value.Percent);
}
