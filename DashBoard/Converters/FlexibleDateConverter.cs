using System;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace DashBoard.Converters
{
    /// <summary>
    /// Accepts:
    ///  - ISO 8601 (e.g. 2025-09-16T12:34:56Z)
    ///  - dd/MM/yyyy, MM/dd/yyyy, dd-MM-yyyy, yyyy-MM-dd
    ///  - epoch seconds or milliseconds (number)
    /// Writes:
    ///  - ISO 8601 "o" format (UTC)
    /// </summary>
    public class FlexibleDateConverter : JsonConverter<DateTime?>
    {
        private static readonly string[] Formats = new[]
        {
            "o",                    // round-trip ISO
            "yyyy-MM-ddTHH:mm:ss.fffffffK",
            "yyyy-MM-ddTHH:mm:ssK",
            "yyyy-MM-dd",
            "dd/MM/yyyy",
            "MM/dd/yyyy",
            "dd-MM-yyyy"
        };

        public override DateTime? ReadJson(JsonReader reader, Type objectType, DateTime? existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType == JsonToken.Null) return null;

            if (reader.TokenType == JsonToken.Date)
            {
                // already parsed by Newtonsoft
                var dt = (DateTime)reader.Value;
                return DateTime.SpecifyKind(dt, DateTimeKind.Utc);
            }

            if (reader.TokenType == JsonToken.Integer || reader.TokenType == JsonToken.Float)
            {
                // epoch seconds or ms
                var num = Convert.ToInt64(reader.Value);
                // heuristics: 13+ digits => ms
                var dt = (num > 3_000_000_000L)
                    ? DateTimeOffset.FromUnixTimeMilliseconds(num).UtcDateTime
                    : DateTimeOffset.FromUnixTimeSeconds(num).UtcDateTime;
                return dt;
            }

            if (reader.TokenType == JsonToken.String)
            {
                var s = ((string)reader.Value)?.Trim();
                if (string.IsNullOrEmpty(s)) return null;

                // Try all known formats first
                if (DateTime.TryParseExact(s, Formats, CultureInfo.InvariantCulture,
                                           DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                                           out var parsed))
                    return parsed;

                // Fallback to general parse using invariant
                if (DateTime.TryParse(s, CultureInfo.InvariantCulture,
                                      DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                                      out parsed))
                    return parsed;
            }

            // As a last resort, let JObject try to coerce then throw if still bad
            var token = JToken.Load(reader);
            throw new JsonReaderException($"Unsupported date value: {token.ToString(Formatting.None)}");
        }

        public override void WriteJson(JsonWriter writer, DateTime? value, JsonSerializer serializer)
        {
            if (value == null) { writer.WriteNull(); return; }

            // Write ISO 8601 in UTC
            writer.WriteValue(value.Value.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture));
        }
    }
}
