using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MovieReservationSystem.Api.Configuration;

/// <summary>Database DateTime values are UTC. Wire instants always carry Z.
/// Requests must specify an offset; silently guessing a browser timezone is unsafe.</summary>
public sealed class UtcDateTimeConverter : JsonConverter<DateTime>
{
    public override DateTime Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var value = reader.GetString() ?? throw new JsonException("Timestamp is required.");
        if (!(value.EndsWith('Z') || (value.Length >= 6 && value[^3] == ':' && value[^6] is '+' or '-')))
            throw new JsonException("Timestamp must include Z or a UTC offset.");
        if (!DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            throw new JsonException("Invalid timestamp.");
        return parsed.UtcDateTime;
    }
    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
        writer.WriteStringValue(DateTime.SpecifyKind(value, DateTimeKind.Utc));
}
