using System;
using System.Text.Json;
using Godot;

namespace Ravensguard.Game.Diagnostics;

/// <summary>
/// The version of this build (release spec 3.1). A release build is stamped by <c>tools/release/stamp.py</c>, which writes <c>res://build_info.json</c> (<c>version</c>, <c>commit</c>, <c>date</c>) from the
/// <c>VERSION</c> file and the git commit; a development run has no such file and reads as <see cref="DevVersion"/>. The version goes into every save header and every report.
/// </summary>
public static class BuildStamp
{
    public const string DevVersion = "0.4.0-dev";
    public const string File = "res://build_info.json";
    static (string Version, string Commit, string Date)? _stamp;

    public static string Version => Load().Version;
    /// <summary>The short git commit the build was made from, or empty (a development run reads it from the checkout instead).</summary>
    public static string Commit => Load().Commit;
    public static string Date => Load().Date;

    static (string Version, string Commit, string Date) Load()
    {
        if (_stamp is { } s) return s;
        var r = (DevVersion, "", "");
        try
        {
            if (Godot.FileAccess.FileExists(File))
            {
                using var doc = JsonDocument.Parse(Godot.FileAccess.GetFileAsString(File));
                string V(string k) => doc.RootElement.TryGetProperty(k, out var e) && e.ValueKind == JsonValueKind.String ? e.GetString() ?? "" : "";
                string v = V("version");
                if (v.Length > 0) r = (v, V("commit"), V("date"));
            }
        }
        catch (Exception) { /* an unreadable stamp is a development build */ }
        _stamp = r;
        return r;
    }
}
