using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace SosuBot.Services.Ai.Tools;

/// <summary>
///     Turns an arguments record into the strict-mode JSON schema the model sees, and the model's JSON back into
///     the record. Both read the same attributes: <see cref="DescriptionAttribute" />, <see cref="RangeAttribute" />
///     and <see cref="AllowedValuesAttribute" />. Enums are snake_case strings, optional arguments are nullable.
/// </summary>
public static class AiToolArguments
{
    /// <summary>How tool arguments are read: snake_case names, enums as strings, nullability respected.</summary>
    public static readonly JsonSerializerOptions Options = CreateOptions();

    /// <summary>The strict-mode schema of <paramref name="argumentsType" />.</summary>
    public static string Schema(Type argumentsType)
    {
        var exporterOptions = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = (context, node) =>
            {
                if (node is not JsonObject property || context.PropertyInfo is not { } info)
                    return node;

                foreach (object attribute in AttributesOf(info))
                {
                    switch (attribute)
                    {
                        case DescriptionAttribute description:
                            property["description"] = description.Description;
                            break;
                        case RangeAttribute range:
                            property["minimum"] = Number(range.Minimum);
                            property["maximum"] = Number(range.Maximum);
                            break;
                        case AllowedValuesAttribute allowed:
                            property["enum"] = new JsonArray(allowed.Values.Select(value => JsonValue.Create(value?.ToString())).ToArray<JsonNode?>());
                            break;
                    }
                }

                // Strict mode wants a type next to an enum, including null for an optional one.
                if (property["enum"] is JsonArray values && property["type"] is null)
                {
                    property["type"] = values.Any(value => value is null)
                        ? new JsonArray("string", "null")
                        : "string";
                }

                return property;
            }
        };

        JsonObject schema = (JsonObject)Options.GetJsonSchemaAsNode(argumentsType, exporterOptions);
        // Strict mode: every property is required (optional ones are nullable) and nothing else is allowed.
        JsonObject properties = schema["properties"] as JsonObject ?? [];
        schema["properties"] = properties;
        schema["required"] = new JsonArray(properties.Select(property => (JsonNode)property.Key).ToArray());
        schema["additionalProperties"] = false;
        // Emoji and apostrophes as they are: escapes would cost tokens in every request.
        return schema.ToJsonString(new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    /// <summary>
    ///     Reads the model's arguments. On failure returns <c>null</c> and says in <paramref name="problem" /> what is
    ///     wrong, in words the model can act on.
    /// </summary>
    public static object? Parse(Type argumentsType, BinaryData arguments, out string? problem)
    {
        object? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize(arguments.ToMemory().Span, argumentsType, Options);
        }
        catch (JsonException exception)
        {
            problem = exception.Message;
            return null;
        }

        problem = parsed is null ? "arguments must be an object" : Validate(parsed);
        return problem is null ? parsed : null;
    }

    /// <summary>The rules of the attributes and <see cref="IValidatableArguments" />; <c>null</c> when all hold.</summary>
    public static string? Validate(object arguments)
    {
        JsonTypeInfo typeInfo = Options.GetTypeInfo(arguments.GetType());
        foreach (JsonPropertyInfo property in typeInfo.Properties)
        {
            object? value = property.Get?.Invoke(arguments);
            if (value is null)
                continue;

            foreach (object attribute in AttributesOf(property))
            {
                switch (attribute)
                {
                    case RangeAttribute range when !InRange(range, value):
                        return $"{property.Name} must be from {Text(range.Minimum)} to {Text(range.Maximum)}";
                    case AllowedValuesAttribute allowed when !allowed.Values.Contains(value):
                        return $"{property.Name} must be one of {string.Join(", ", allowed.Values)}";
                }
            }
        }

        return (arguments as IValidatableArguments)?.Validate();
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.General)
        {
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            RespectNullableAnnotations = true,
            RespectRequiredConstructorParameters = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver()
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false));
        options.MakeReadOnly();
        return options;
    }

    /// <summary>Attributes written on the record's property or on its constructor parameter.</summary>
    private static IEnumerable<object> AttributesOf(JsonPropertyInfo property) =>
        (property.AttributeProvider?.GetCustomAttributes(inherit: true) ?? [])
        .Concat(property.AssociatedParameter?.AttributeProvider?.GetCustomAttributes(inherit: true) ?? []);

    private static bool InRange(RangeAttribute range, object value)
    {
        double number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
        return number >= Convert.ToDouble(range.Minimum, CultureInfo.InvariantCulture) &&
               number <= Convert.ToDouble(range.Maximum, CultureInfo.InvariantCulture);
    }

    private static JsonNode Number(object value) =>
        value is int integer ? JsonValue.Create(integer) : JsonValue.Create(Convert.ToDouble(value, CultureInfo.InvariantCulture));

    private static string Text(object value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";
}
