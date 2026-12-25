using System.Collections.Generic;
using System.Linq;

namespace LexAudit.Application.Audit;

/// <summary>Short builders for the JSON Schemas sent to the model.</summary>
public static class JsonSchema
{
    public static readonly object Text = new { type = "string" };
    public static readonly object Flag = new { type = "boolean" };
    public static readonly object OptionalNumber = new { type = new[] { "number", "null" } };

    public static object OneOf(IEnumerable<string> values) => new Dictionary<string, object> { ["type"] = "string", ["enum"] = values.ToArray() };

    public static object List(object items) => new { type = "array", items };

    public static object Object(params (string Name, object Schema)[] properties) => new
    {
        type = "object",
        properties = properties.ToDictionary(p => p.Name, p => p.Schema),
        required = properties.Select(p => p.Name).ToArray()
    };
}
