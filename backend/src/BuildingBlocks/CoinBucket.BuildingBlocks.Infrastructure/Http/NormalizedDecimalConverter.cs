using System.Text.Json;
using System.Text.Json.Serialization;

namespace CoinBucket.BuildingBlocks.Infrastructure.Http;

/// <summary>
/// Writes decimals without the trailing zeros that numeric(38,18) columns carry (0.470000000000000000 → 0.47).
/// The value is unchanged; only the scale is normalized.
/// </summary>
public sealed class NormalizedDecimalConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetDecimal();

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value / 1.0000000000000000000000000000m);
}
