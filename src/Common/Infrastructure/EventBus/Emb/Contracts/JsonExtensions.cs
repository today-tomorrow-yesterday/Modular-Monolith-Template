using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ModularTemplate.Infrastructure.EventBus.EventBridge.Contracts;

public static class JsonExtensions
{
    public static string ToJson(this object o, bool pretty = true, bool camelCase = true)
    {
        var options = new JsonSerializerOptions { WriteIndented = pretty };

        if (camelCase)
        {
            options.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        }

        options.Converters.Add(new JsonTimeSpanConverter());

        return o.ToJson(options);
    }

    public static string ToJson(this object o, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(o, options);

    public static T FromJson<T>(this string data)
    {
        var options = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            PropertyNameCaseInsensitive = true
        };

        options.Converters.Add(new JsonTimeSpanConverter());

        return data.FromJson<T>(options);
    }

    public static T FromJson<T>(this string data, JsonSerializerOptions options)
    {
        var ret = JsonSerializer.Deserialize<T>(data, options);
        return ret is null ? throw new JsonException("Failed to deserialize the specified data") : ret;
    }
}

public class JsonTimeSpanConverter : JsonConverter<TimeSpan>
{
    public override TimeSpan Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetString();
        return TimeSpan.ParseExact(value!, "c", CultureInfo.InvariantCulture);
    }

    public override void Write(Utf8JsonWriter writer, TimeSpan value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString("c", CultureInfo.InvariantCulture));
}
