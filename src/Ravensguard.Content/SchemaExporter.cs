using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Ravensguard.Content;

/// <summary>
/// P8-MD-1 (modding 3.1): the JSON Schemas for editors, made from the same record types the loader reads (so they cannot drift from it). One schema per content type
/// (<c>content/&lt;type&gt;.schema.json</c>), <c>content.schema.json</c> for a whole content file (an array of definitions of any type, plus <c>patch</c> and <c>migration</c>) and
/// <c>mod.schema.json</c> for <c>mod.json</c>. The shapes follow the loader's settings: snake_case names, snake_case enum names, unknown properties refused, <c>required</c> members required.
/// </summary>
public static class SchemaExporter
{
    private const string Draft = "https://json-schema.org/draft/2020-12/schema";

    /// <summary>Every schema file by relative path, in a stable order.</summary>
    public static SortedDictionary<string, JsonObject> Build(ContentTypeRegistry? registry = null)
    {
        registry ??= ContentTypeRegistry.Default;
        var files = new SortedDictionary<string, JsonObject>(StringComparer.Ordinal);
        var names = registry.Names.Order(StringComparer.Ordinal).ToList();

        // content.schema.json: one file holds every definition shape, picked by "type"
        var defs = new JsonObject();
        var gen = new Generator(defs);
        var allOf = new JsonArray();
        foreach (var name in names)
        {
            registry.TryGetType(name, out var clr);
            string defName = gen.DefFor(clr, name);
            allOf.Add(new JsonObject
            {
                ["if"] = new JsonObject { ["properties"] = new JsonObject { ["type"] = new JsonObject { ["const"] = name } }, ["required"] = new JsonArray("type") },
                ["then"] = new JsonObject { ["$ref"] = "#/$defs/" + defName },
            });
        }
        defs["patch"] = PatchSchema();
        defs["migration"] = MigrationSchema();
        allOf.Add(Cond("patch")); allOf.Add(Cond("migration"));
        var knownTypes = new JsonArray([.. names.Concat(["patch", "migration"]).Select(n => (JsonNode)JsonValue.Create(n)!)]);
        var item = new JsonObject
        {
            ["type"] = "object",
            ["required"] = new JsonArray("type"),
            ["properties"] = new JsonObject { ["type"] = new JsonObject { ["enum"] = knownTypes } },
            ["allOf"] = allOf,
        };
        files["content.schema.json"] = new JsonObject
        {
            ["$schema"] = Draft,
            ["title"] = "Ravensguard content file",
            ["description"] = "A content file is a JSON array of definitions (comments and trailing commas are allowed). Each has a \"type\".",
            ["type"] = "array",
            ["items"] = item,
            ["$defs"] = defs,
        };

        // one schema per type, for editors that map a folder to a type
        foreach (var name in names)
        {
            registry.TryGetType(name, out var clr);
            var d = new JsonObject();
            var g = new Generator(d);
            string root = g.DefFor(clr, name);
            var schema = new JsonObject { ["$schema"] = Draft, ["title"] = name, ["$ref"] = "#/$defs/" + root, ["$defs"] = d };
            files[$"types/{name}.schema.json"] = schema;
        }
        files["types/patch.schema.json"] = WrapSingle("patch", PatchSchema());
        files["types/migration.schema.json"] = WrapSingle("migration", MigrationSchema());
        files["mod.schema.json"] = ModSchema();
        return files;

        JsonObject Cond(string t) => new()
        {
            ["if"] = new JsonObject { ["properties"] = new JsonObject { ["type"] = new JsonObject { ["const"] = t } }, ["required"] = new JsonArray("type") },
            ["then"] = new JsonObject { ["$ref"] = "#/$defs/" + t },
        };
        static JsonObject WrapSingle(string n, JsonObject def) => new()
        {
            ["$schema"] = Draft, ["title"] = n, ["$ref"] = "#/$defs/" + n, ["$defs"] = new JsonObject { [n] = def },
        };
    }

    /// <summary>Writes every schema under <paramref name="dir"/>; returns the files written (relative, in order).</summary>
    public static IReadOnlyList<string> Export(string dir, ContentTypeRegistry? registry = null)
    {
        var written = new List<string>();
        foreach (var (rel, node) in Build(registry))
        {
            var path = Path.Combine(dir, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
            written.Add(rel);
        }
        return written;
    }

    private static JsonObject PatchSchema() => new()
    {
        ["type"] = "object",
        ["description"] = "Sets whole top-level properties of an existing definition (its value replaces the old one). It cannot change \"id\" or \"type\".",
        ["required"] = new JsonArray("type", "target_type", "target_id", "set"),
        ["additionalProperties"] = false,
        ["properties"] = new JsonObject
        {
            ["type"] = new JsonObject { ["const"] = "patch" },
            ["target_type"] = new JsonObject { ["type"] = "string" },
            ["target_id"] = new JsonObject { ["type"] = "string" },
            ["set"] = new JsonObject { ["type"] = "object" },
        },
    };

    private static JsonObject MigrationSchema() => new()
    {
        ["type"] = "object",
        ["description"] = "Says that an old id is now another id of the same type, so a save or a mod that still names the old one finds the new.",
        ["required"] = new JsonArray("type", "target_type", "from", "to"),
        ["additionalProperties"] = false,
        ["properties"] = new JsonObject
        {
            ["type"] = new JsonObject { ["const"] = "migration" },
            ["target_type"] = new JsonObject { ["type"] = "string" },
            ["from"] = new JsonObject { ["type"] = "string" },
            ["to"] = new JsonObject { ["type"] = "string" },
        },
    };

    private static JsonObject ModSchema() => new()
    {
        ["$schema"] = Draft,
        ["title"] = "Ravensguard mod.json",
        ["type"] = "object",
        ["required"] = new JsonArray("id"),
        ["additionalProperties"] = false,
        ["properties"] = new JsonObject
        {
            ["id"] = new JsonObject { ["type"] = "string", ["minLength"] = 1 },
            ["name"] = new JsonObject { ["type"] = "string" },
            ["version"] = new JsonObject { ["type"] = "string" },
            ["load_after"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } },
            ["dependencies"] = new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } },
        },
    };

    private sealed class Generator(JsonObject defs)
    {
        private readonly Dictionary<Type, string> _names = [];
        private readonly HashSet<string> _used = new(StringComparer.Ordinal) { "patch", "migration" };

        public string DefFor(Type t, string? preferred = null)
        {
            if (_names.TryGetValue(t, out var n)) return n;
            n = preferred ?? t.Name;
            while (!_used.Add(n)) n += "_";
            _names[t] = n;
            defs[n] = new JsonObject(); // placeholder so a recursive type finds its name
            defs[n] = ObjectSchema(t, preferred);
            return n;
        }

        private JsonObject ObjectSchema(Type t, string? typeName)
        {
            var props = new JsonObject();
            var required = new List<string>();
            if (typeName != null) { props["type"] = new JsonObject { ["const"] = typeName }; required.Add("type"); }
            var ctorRequired = CtorRequired(t);
            foreach (var p in t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || p.GetSetMethod() == null) continue;
                if (p.GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>() != null) continue;
                if (p.Name == "EqualityContract") continue;
                var json = p.GetCustomAttribute<System.Text.Json.Serialization.JsonPropertyNameAttribute>()?.Name ?? JsonNamingPolicy.SnakeCaseLower.ConvertName(p.Name);
                var s = SchemaOf(p.PropertyType, IsNullable(p));
                props[json] = s;
                if (p.GetCustomAttribute<RequiredMemberAttribute>() != null || ctorRequired.Contains(p.Name)) required.Add(json);
            }
            var o = new JsonObject { ["type"] = "object", ["properties"] = props, ["additionalProperties"] = false };
            if (required.Count > 0) o["required"] = new JsonArray([.. required.Select(r => (JsonNode)JsonValue.Create(r)!)]);
            return o;
        }

        private static HashSet<string> CtorRequired(Type t)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            if (t.GetConstructor(Type.EmptyTypes) != null) return set;
            var ctors = t.GetConstructors(BindingFlags.Public | BindingFlags.Instance).Where(c => c.GetParameters().Length > 0).ToList();
            var ctor = ctors.OrderByDescending(c => c.GetParameters().Length).FirstOrDefault();
            if (ctor == null) return set;
            foreach (var par in ctor.GetParameters())
                if (!par.HasDefaultValue && par.Name != null) set.Add(char.ToUpperInvariant(par.Name[0]) + par.Name[1..]);
            return set;
        }

        private static bool IsNullable(PropertyInfo p)
        {
            if (Nullable.GetUnderlyingType(p.PropertyType) != null) return true;
            if (p.PropertyType.IsValueType) return false;
            return new NullabilityInfoContext().Create(p).WriteState == NullabilityState.Nullable;
        }

        public JsonObject SchemaOf(Type t, bool nullable = false)
        {
            var under = Nullable.GetUnderlyingType(t);
            if (under != null) { t = under; nullable = true; }
            var s = Core(t);
            if (!nullable) return s;
            return new JsonObject { ["anyOf"] = new JsonArray(s, new JsonObject { ["type"] = "null" }) };
        }

        private JsonObject Core(Type t)
        {
            if (t == typeof(string)) return new() { ["type"] = "string" };
            if (t == typeof(bool)) return new() { ["type"] = "boolean" };
            if (t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte) || t == typeof(sbyte) || t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort))
                return new() { ["type"] = "integer" };
            if (t == typeof(double) || t == typeof(float) || t == typeof(decimal)) return new() { ["type"] = "number" };
            if (t.IsEnum)
            {
                var names = Enum.GetNames(t).Select(n => JsonNamingPolicy.SnakeCaseLower.ConvertName(n)).Distinct().ToList();
                return new() { ["type"] = "string", ["enum"] = new JsonArray([.. names.Select(n => (JsonNode)JsonValue.Create(n)!)]) };
            }
            if (t == typeof(object) || typeof(JsonNode).IsAssignableFrom(t) || t == typeof(JsonElement)) return new();
            if (t.IsArray) return new() { ["type"] = "array", ["items"] = SchemaOf(t.GetElementType()!) };
            if (t.IsGenericType)
            {
                var def = t.GetGenericTypeDefinition();
                var args = t.GetGenericArguments();
                if (def == typeof(Dictionary<,>) || def == typeof(IDictionary<,>) || def == typeof(IReadOnlyDictionary<,>) || def == typeof(SortedDictionary<,>))
                    return new() { ["type"] = "object", ["additionalProperties"] = SchemaOf(args[1]) };
                if (typeof(IEnumerable).IsAssignableFrom(t) && args.Length == 1)
                    return new() { ["type"] = "array", ["items"] = SchemaOf(args[0]) };
            }
            if (typeof(IEnumerable).IsAssignableFrom(t)) return new() { ["type"] = "array" };
            return new() { ["$ref"] = "#/$defs/" + DefFor(t) };
        }
    }
}
