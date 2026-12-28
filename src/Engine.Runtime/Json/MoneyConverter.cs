using System.Text.Json;
using System.Text.Json.Serialization;
using Engine.Core.Amounts;

namespace Engine.Runtime.Json;

internal sealed class MoneyConverter : JsonConverter<Money>
{
    public override Money Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        new(DecimalConverter.ReadExact(ref reader));

    public override void Write(Utf8JsonWriter writer, Money value, JsonSerializerOptions options) => writer.WriteStringValue(value.ToString());
}
