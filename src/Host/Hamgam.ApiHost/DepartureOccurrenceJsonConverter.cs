using System.Text.Json;
using System.Text.Json.Serialization;

namespace Hamgam.ApiHost.G12;

public sealed class DepartureOccurrenceJsonConverter : JsonConverter<DateTimeOffset>
{
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String || !reader.TryGetDateTimeOffset(out var value))
            throw new JsonException("Invalid occurrence.");
        var text = reader.GetString()!;
        if (!text.EndsWith('Z') && (text.Length < 6 || text[^6] is not ('+' or '-') || text[^3] != ':'))
            throw new JsonException("Occurrence requires an explicit offset.");
        return value;
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value);
}
