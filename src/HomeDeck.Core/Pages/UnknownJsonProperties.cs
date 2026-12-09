using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace HomeDeck.Core.Pages;

/// <summary>
/// Names the properties in a JSON document that reading it as a given type silently ignores, such as a
/// misspelt one. They would be lost when the document is saved again.
/// </summary>
internal static class UnknownJsonProperties
{
    private static readonly JsonSerializerOptions Options = new() { TypeInfoResolver = new DefaultJsonTypeInfoResolver() };

    /// <summary>Property names are compared ignoring case, as the file is read. Dictionary keys are never unknown.</summary>
    public static IReadOnlyList<string> Find<T>(string json)
    {
        using var document = JsonDocument.Parse(json);
        var unknown = new SortedSet<string>(StringComparer.Ordinal);
        Collect(document.RootElement, typeof(T), unknown);
        return [.. unknown];
    }

    private static void Collect(JsonElement element, Type type, SortedSet<string> unknown)
    {
        var info = Options.GetTypeInfo(type);
        if (info.Kind == JsonTypeInfoKind.Object && element.ValueKind == JsonValueKind.Object)
        {
            foreach (var member in element.EnumerateObject())
            {
                var property = info.Properties.FirstOrDefault(
                    p => string.Equals(p.Name, member.Name, StringComparison.OrdinalIgnoreCase));
                if (property is null)
                {
                    unknown.Add(member.Name);
                }
                else
                {
                    Collect(member.Value, property.PropertyType, unknown);
                }
            }
        }
        else if (info.Kind == JsonTypeInfoKind.Enumerable && element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                Collect(item, info.ElementType!, unknown);
            }
        }
    }
}
