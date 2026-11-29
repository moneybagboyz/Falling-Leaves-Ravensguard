using Ravensguard.Content;

namespace Ravensguard.WorldTool;

/// <summary>P8-MD-1 (modding 3.1): the commands a modder runs: <c>export-schemas &lt;dir&gt;</c>, <c>validate-mod &lt;dir&gt; [--with &lt;dir&gt;]...</c> and <c>vocabulary</c>.</summary>
public static class ModCommands
{
    public static bool Handles(string[] args) => args.Length > 0 && Name(args[0]) is "export-schemas" or "validate-mod" or "vocabulary";

    private static string Name(string a) => a.TrimStart('-');

    public static int Run(string[] args, TextWriter? output = null, TextWriter? error = null)
    {
        var o = output ?? Console.Out; var e = error ?? Console.Error;
        switch (Name(args[0]))
        {
            case "export-schemas":
            {
                if (args.Length < 2) { e.WriteLine("usage: export-schemas <dir>   (writes the JSON Schemas for editors)"); return 2; }
                var files = SchemaExporter.Export(args[1]);
                o.WriteLine($"wrote {files.Count} schema files to {Path.GetFullPath(args[1])} (point an editor's JSON schema setting at content.schema.json and mod.schema.json)");
                return 0;
            }
            case "vocabulary":
                o.Write(VocabularyDoc.Markdown());
                return 0;
            case "validate-mod":
            {
                if (args.Length < 2) { e.WriteLine("usage: validate-mod <mod dir> [--with <other mod dir>]...   (loads the base game, the other mods, then this mod)"); return 2; }
                var others = new List<string>();
                for (int i = 2; i + 1 < args.Length; i += 2)
                {
                    if (args[i] != "--with") { e.WriteLine($"unknown option {args[i]}"); return 2; }
                    others.Add(args[i + 1]);
                }
                string baseDir = BaseContent.Require();
                var v = ModValidator.Validate(baseDir, args[1], others);
                (v.Ok ? o : e).WriteLine(v.ToText());
                return v.Ok ? 0 : 1;
            }
        }
        return 2;
    }
}
