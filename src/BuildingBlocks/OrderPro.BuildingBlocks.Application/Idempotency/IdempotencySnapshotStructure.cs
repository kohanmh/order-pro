using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace OrderPro.BuildingBlocks.Application.Idempotency;

// A contract-local, immutable shape built from the same metadata used by System.Text.Json.
// Nullability annotations on collection members supplement STJ's property-level annotations.
internal sealed class IdempotencySnapshotStructure
{
    private readonly Shape root;
    private readonly JsonDocumentOptions documentOptions;

    internal IdempotencySnapshotStructure(JsonTypeInfo info)
    {
        root = Build(info, new Dictionary<Type, Shape>(), new NullabilityInfoContext());
        documentOptions = new JsonDocumentOptions
        {
            AllowTrailingCommas = info.Options.AllowTrailingCommas,
            CommentHandling = info.Options.ReadCommentHandling,
            MaxDepth = info.Options.MaxDepth
        };
    }

    internal string? Validate(string payload)
    {
        using var document = JsonDocument.Parse(payload, documentOptions);
        return root.Validate(document.RootElement, false, null);
    }

    internal string? ValidateValue(object? value) => root.ValidateValue(value, false, null, documentOptions.MaxDepth == 0 ? 64 : documentOptions.MaxDepth);

    private static Shape Build(JsonTypeInfo info, Dictionary<Type, Shape> shapes, NullabilityInfoContext nullability)
    {
        if (Nullable.GetUnderlyingType(info.Type) is { } underlying)
        {
            info = info.Options.GetTypeInfo(underlying);
        }
        if (shapes.TryGetValue(info.Type, out Shape? existing))
        {
            return existing;
        }
        var shape = new Shape(info.Kind, info.Options.PropertyNameCaseInsensitive);
        shapes.Add(info.Type, shape);
        foreach (JsonPropertyInfo property in info.Properties)
        {
            if (property.IsExtensionData || (property.Get is null && property.Set is null && property.AssociatedParameter is null))
            {
                continue;
            }
            JsonParameterInfo? parameter = property.AssociatedParameter;
            bool nullable = (parameter?.IsNullable ?? (property.Set is not null ? property.IsSetNullable : property.IsGetNullable))
                && (property.Get is null || property.IsGetNullable);
            bool required = property.IsRequired || (parameter is not null ? !parameter.HasDefaultValue : property.Set is not null && !nullable);
            NullabilityInfo? annotation = property.AttributeProvider switch
            {
                PropertyInfo member => nullability.Create(member),
                FieldInfo member => nullability.Create(member),
                _ => null
            };
            shape.Properties.Add(property.Name, new Member(Build(info.Options.GetTypeInfo(property.PropertyType), shapes, nullability), required, nullable, annotation, property.Get));
        }
        if (info.ElementType is { } element)
        {
            shape.Element = Build(info.Options.GetTypeInfo(element), shapes, nullability);
            shape.ElementNullable = Nullable.GetUnderlyingType(element) is not null;
        }
        return shape;
    }

    private sealed record Member(Shape Shape, bool Required, bool Nullable, NullabilityInfo? Annotation, Func<object, object?>? Get);

    private sealed class Shape(JsonTypeInfoKind kind, bool ignoreCase)
    {
        internal Dictionary<string, Member> Properties { get; } = new(ignoreCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        internal Shape? Element { get; set; }
        internal bool ElementNullable { get; set; }

        // Validate the actual DTO before serialization can omit a null-valued optional property.
        internal string? ValidateValue(object? value, bool allowsNull, NullabilityInfo? annotation, int depth)
        {
            if (value is null)
            {
                return allowsNull ? null : "snapshot_invalid_nullability";
            }
            if (depth <= 0)
            {
                return "snapshot_invalid_structure";
            }
            if (kind == JsonTypeInfoKind.Object)
            {
                foreach (Member member in Properties.Values)
                {
                    if (member.Get is not null && member.Shape.ValidateValue(member.Get(value), member.Nullable, member.Annotation, depth - 1) is { } failure)
                    {
                        return failure;
                    }
                }
            }
            else if (Element is not null)
            {
                IEnumerable? values = kind == JsonTypeInfoKind.Dictionary ? (value as IDictionary)?.Values : value as ICollection;
                if (values is not null)
                {
                    NullabilityInfo? elementAnnotation = annotation?.ElementType ?? annotation?.GenericTypeArguments.LastOrDefault();
                    bool elementNullable = ElementNullable || elementAnnotation?.ReadState == NullabilityState.Nullable;
                    foreach (object? item in values)
                    {
                        if (Element.ValidateValue(item, elementNullable, elementAnnotation, depth - 1) is { } failure)
                        {
                            return failure;
                        }
                    }
                }
            }
            return null;
        }
        internal string? Validate(JsonElement json, bool allowsNull, NullabilityInfo? annotation)
        {
            if (json.ValueKind == JsonValueKind.Null)
            {
                return allowsNull ? null : "snapshot_invalid_nullability";
            }
            if (kind == JsonTypeInfoKind.Object)
            {
                if (json.ValueKind != JsonValueKind.Object)
                {
                    return "snapshot_invalid_structure";
                }
                var seen = new HashSet<string>(Properties.Comparer);
                foreach (JsonProperty property in json.EnumerateObject())
                {
                    if (!Properties.TryGetValue(property.Name, out Member? member))
                    {
                        continue; // Keep existing STJ unknown-property compatibility.
                    }
                    if (!seen.Add(property.Name))
                    {
                        return "snapshot_invalid_structure";
                    }
                    if (member.Shape.Validate(property.Value, member.Nullable, member.Annotation) is { } failure)
                    {
                        return failure;
                    }
                }
                return Properties.Any(pair => pair.Value.Required && !seen.Contains(pair.Key)) ? "snapshot_missing_required_data" : null;
            }
            if (kind is JsonTypeInfoKind.Enumerable or JsonTypeInfoKind.Dictionary)
            {
                if (Element is null || json.ValueKind != (kind == JsonTypeInfoKind.Enumerable ? JsonValueKind.Array : JsonValueKind.Object))
                {
                    return "snapshot_invalid_structure";
                }
                NullabilityInfo? elementAnnotation = annotation?.ElementType ?? annotation?.GenericTypeArguments.LastOrDefault();
                bool elementNullable = ElementNullable || elementAnnotation?.ReadState == NullabilityState.Nullable;
                if (kind == JsonTypeInfoKind.Dictionary)
                {
                    // STJ otherwise silently uses the last occurrence of a duplicate dictionary key.
                    // A stored snapshot must have one unambiguous original value per wire key.
                    var keys = new HashSet<string>(StringComparer.Ordinal);
                    foreach (JsonProperty property in json.EnumerateObject())
                    {
                        if (!keys.Add(property.Name))
                        {
                            return "snapshot_invalid_structure";
                        }
                        if (Element.Validate(property.Value, elementNullable, elementAnnotation) is { } failure)
                        {
                            return failure;
                        }
                    }
                }
                else
                {
                    foreach (JsonElement value in json.EnumerateArray())
                    {
                        if (Element.Validate(value, elementNullable, elementAnnotation) is { } failure)
                        {
                            return failure;
                        }
                    }
                }
            }
            // Scalar wire types (including enums and custom scalar converters) remain STJ's responsibility.
            return null;
        }
    }
}
