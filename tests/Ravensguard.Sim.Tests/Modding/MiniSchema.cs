using System.Text.Json.Nodes;

namespace Ravensguard.Sim.Tests.Modding;

/// <summary>
/// A small JSON Schema checker for the subset <c>SchemaExporter</c> writes (local <c>$ref</c>, <c>type</c> (one name), <c>enum</c>, <c>const</c>, <c>properties</c>, <c>required</c>,
/// <c>additionalProperties</c>, <c>items</c>, <c>anyOf</c>, <c>allOf</c>, <c>if</c>/<c>then</c>), so the tests need no package. Problems come back as <c>path: message</c>.
/// </summary>
public static class MiniSchema
{
    public static List<string> Validate(JsonNode? value, JsonObject schema)
    {
        var errors = new List<string>();
        Check(value, schema, schema, "$", errors);
        return errors;
    }

    private static bool Ok(JsonNode? v, JsonObject s, JsonObject root) { var e = new List<string>(); Check(v, s, root, "$", e); return e.Count == 0; }

    private static void Check(JsonNode? v, JsonObject s, JsonObject root, string path, List<string> errors)
    {
        if (s["$ref"] is JsonValue rv && rv.TryGetValue<string>(out var rf))
        {
            if (!rf.StartsWith("#/$defs/", StringComparison.Ordinal)) { errors.Add($"{path}: unsupported $ref {rf}"); return; }
            Check(v, (JsonObject)root["$defs"]![rf["#/$defs/".Length..]]!, root, path, errors);
            return;
        }
        if (s["anyOf"] is JsonArray any && !any.Any(a => Ok(v, (JsonObject)a!, root))) { errors.Add($"{path}: matches none of the allowed shapes"); return; }
        if (s["allOf"] is JsonArray all) foreach (var a in all) Check(v, (JsonObject)a!, root, path, errors);
        if (s["if"] is JsonObject cond && Ok(v, cond, root) && s["then"] is JsonObject then) Check(v, then, root, path, errors);
        if (s["const"] is { } c && !(v != null && v.ToJsonString() == c.ToJsonString())) errors.Add($"{path}: must be {c.ToJsonString()}");
        if (s["enum"] is JsonArray en && !en.Any(e => v != null && e!.ToJsonString() == v.ToJsonString())) errors.Add($"{path}: {v?.ToJsonString()} is not one of {en.ToJsonString()}");
        if (s["type"] is JsonValue tv && tv.TryGetValue<string>(out var t) && !TypeOk(v, t)) { errors.Add($"{path}: expected {t}, found {Describe(v)}"); return; }
        if (v is JsonObject o)
        {
            if (s["required"] is JsonArray req) foreach (var r in req) if (!o.ContainsKey(r!.GetValue<string>())) errors.Add($"{path}: missing \"{r.GetValue<string>()}\"");
            var props = s["properties"] as JsonObject;
            foreach (var (k, pv) in o)
            {
                if (props != null && props.TryGetPropertyValue(k, out var ps)) Check(pv, (JsonObject)ps!, root, path + "." + k, errors);
                else if (s["additionalProperties"] is JsonValue ap && ap.TryGetValue<bool>(out var allowed)) { if (!allowed) errors.Add($"{path}: unknown property \"{k}\""); }
                else if (s["additionalProperties"] is JsonObject aps) Check(pv, aps, root, path + "." + k, errors);
            }
        }
        if (v is JsonArray arr && s["items"] is JsonObject items)
            for (int i = 0; i < arr.Count; i++) Check(arr[i], items, root, $"{path}[{i}]", errors);
    }

    private static bool TypeOk(JsonNode? v, string t) => t switch
    {
        "object" => v is JsonObject,
        "array" => v is JsonArray,
        "string" => v is JsonValue sv && sv.TryGetValue<string>(out _),
        "boolean" => v is JsonValue bv && bv.TryGetValue<bool>(out _),
        "null" => v == null,
        "number" => v is JsonValue nv && (nv.TryGetValue<double>(out _) || nv.TryGetValue<long>(out _)),
        "integer" => v is JsonValue iv && (iv.TryGetValue<long>(out _) || iv.TryGetValue<int>(out _) || (iv.TryGetValue<double>(out var d) && d == Math.Floor(d))),
        _ => true,
    };

    private static string Describe(JsonNode? v) => v switch { null => "null", JsonObject => "an object", JsonArray => "an array", _ => v.ToJsonString() };
}
