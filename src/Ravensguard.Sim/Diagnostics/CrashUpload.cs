using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Ravensguard.Sim.Diagnostics;

/// <summary>What the player chose for crash reports (release spec 3.3, decision D9 (c)): asked once, and changeable in Settings. <see cref="Unasked"/> sends nothing.</summary>
public enum UploadChoice { Unasked = 0, Always = 1, Never = 2 }

/// <summary>
/// The address crash reports go to (release spec 3.3). It comes from a build setting (<c>ravensguard/crash_report_url</c> in the project file) or, overriding it, a one-line config file; <b>both are empty by
/// default</b>, and an empty or unusable address means nothing is ever sent and the zip stays on the disk. The game has no address of its own: the owner of the build sets one.
/// </summary>
public static class CrashEndpoint
{
    /// <summary>The address to post to, or null when none is set. Only <c>https</c> is accepted, and <c>http</c> only for the local machine (a test server); anything else is treated as not set.</summary>
    public static Uri? Resolve(string? buildSetting, string? configFileText)
    {
        string text = FirstLine(configFileText);
        if (text.Length == 0) text = (buildSetting ?? "").Trim();
        if (text.Length == 0) return null;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var u)) return null;
        if (u.Scheme == Uri.UriSchemeHttps) return u;
        if (u.Scheme == Uri.UriSchemeHttp && u.IsLoopback) return u;
        return null;
    }

    private static string FirstLine(string? t)
    {
        foreach (var raw in (t ?? "").Split('\n'))
        {
            var l = raw.Trim();
            if (l.Length > 0 && !l.StartsWith('#')) return l;
        }
        return "";
    }
}

/// <summary>Whether a report may be sent: only with an address set and the player's "always send" on. Nothing else ever sends.</summary>
public static class CrashUploadPolicy
{
    public static bool MaySend(Uri? endpoint, UploadChoice choice) => endpoint != null && choice == UploadChoice.Always;
    /// <summary>The question is asked once, and only when it could matter: an address is set and the player has not answered.</summary>
    public static bool ShouldAsk(Uri? endpoint, UploadChoice choice) => endpoint != null && choice == UploadChoice.Unasked;
}

/// <summary>
/// The player's answer, in <c>profile/crash_upload.json</c>. Absent is <see cref="UploadChoice.Unasked"/>. The text version is kept so a changed list of what the zip holds can ask again.
/// </summary>
public sealed class UploadChoiceStore(string profileDir)
{
    public const int TextVersion = 1;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };
    private sealed record Doc(int Version, string Choice, string At);
    private string FilePath => Path.Combine(profileDir, "crash_upload.json");

    public UploadChoice Current
    {
        get
        {
            try
            {
                if (!File.Exists(FilePath)) return UploadChoice.Unasked;
                var d = JsonSerializer.Deserialize<Doc>(File.ReadAllText(FilePath), Json);
                if (d == null || d.Version != TextVersion) return UploadChoice.Unasked;
                return d.Choice switch { "always" => UploadChoice.Always, "never" => UploadChoice.Never, _ => UploadChoice.Unasked };
            }
            catch (Exception) { return UploadChoice.Unasked; }
        }
    }

    public void Set(UploadChoice c, DateTime? now = null)
    {
        Directory.CreateDirectory(profileDir);
        string choice = c switch { UploadChoice.Always => "always", UploadChoice.Never => "never", _ => "unasked" };
        File.WriteAllText(FilePath, JsonSerializer.Serialize(new Doc(TextVersion, choice, (now ?? DateTime.UtcNow).ToString("s")), Json));
    }
}

/// <summary>What the transport saw: an HTTP status (0 when the request did not complete) and a short reason without any address or path.</summary>
public readonly record struct TransportResult(int Status, string Error = "")
{
    public bool Ok => Status is >= 200 and < 300;
    /// <summary>Worth trying again: no answer, a timeout (408), too many requests (429) or a server fault (5xx). A 4xx is the server saying no, and is not retried.</summary>
    public bool Transient => Status == 0 || Status is 408 or 429 || Status >= 500;
}

/// <summary>
/// How a report reaches the address (release spec 3.3). The game's real transport is one HTTPS POST; the tests use a fake. No part of the sim or the report code knows how bytes travel.
/// </summary>
public interface ICrashTransport
{
    /// <summary>Posts <paramref name="body"/> (a report zip) to <paramref name="endpoint"/>; never throws for a network fault (it returns <see cref="TransportResult.Status"/> 0).</summary>
    Task<TransportResult> PostAsync(Uri endpoint, string reportId, string gameVersion, Stream body, long length, CancellationToken ct);
}

/// <summary>The outcome of trying one report.</summary>
public enum UploadState { Sent, Failed, Skipped }

public sealed record UploadOutcome(string Zip, UploadState State, string Reason, int Attempts = 0);

/// <summary>The limits of the upload, written in release spec 3.3 and kept here as numbers.</summary>
public static class CrashUploadLimits
{
    /// <summary>The largest zip posted. A bigger report is cut down (<see cref="ReportSlimmer"/>) and, if still over, stays local.</summary>
    public const long MaxUploadBytes = 25L * 1024 * 1024;
    /// <summary>Tries in one run for one report, with a wait before each retry.</summary>
    public const int AttemptsPerRun = 3;
    public static readonly TimeSpan[] Backoff = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(8)];
    public static readonly TimeSpan AttemptTimeout = TimeSpan.FromSeconds(60);
    /// <summary>A report whose runs all failed this many launches in a row is given up on (it stays on the disk).</summary>
    public const int MaxLaunches = 3;
    /// <summary>Older reports are not sent (the crash is not news any more).</summary>
    public const int MaxAgeDays = 14;
    /// <summary>At most this many reports are posted in one launch, the newest first.</summary>
    public const int MaxPerLaunch = 3;
}

/// <summary>Cuts a report zip down to a size by leaving out the heaviest optional files, in a fixed order (release spec 3.3).</summary>
public static class ReportSlimmer
{
    /// <summary>The files left out first to last: a full save, the autosave, the replay trace, the screenshot.</summary>
    public static readonly string[] DropOrder = ["bug.save", "autosave.bin", "replay.trace", ReplayStarts.FileName, "screenshot.png"];

    /// <summary>The path of a zip no larger than <paramref name="maxBytes"/> made from <paramref name="zipPath"/> (the same file when it already fits), or null when even the smallest form is too big.</summary>
    public static string? Fit(string zipPath, long maxBytes, string workDir)
    {
        if (new FileInfo(zipPath).Length <= maxBytes) return zipPath;
        Directory.CreateDirectory(workDir);
        var dropped = new List<string>();
        foreach (var name in DropOrder)
        {
            dropped.Add(name);
            string slim = Path.Combine(workDir, "slim-" + Path.GetFileName(zipPath));
            Write(zipPath, slim, dropped);
            if (new FileInfo(slim).Length <= maxBytes) return slim;
        }
        return null;
    }

    private static void Write(string source, string dest, List<string> dropped)
    {
        string tmp = dest + ".tmp";
        using (var src = ZipFile.OpenRead(source))
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            foreach (var e in src.Entries)
            {
                if (dropped.Contains(e.FullName)) continue;
                var ne = zip.CreateEntry(e.FullName, CompressionLevel.Optimal);
                using var i = e.Open(); using var o = ne.Open(); i.CopyTo(o);
            }
            var note = zip.CreateEntry("left_out.txt");
            using var w = new StreamWriter(note.Open());
            w.WriteLine("These files were left out to keep the upload small: " + string.Join(", ", dropped));
        }
        File.Move(tmp, dest, true);
    }
}

/// <summary>
/// Posts crash reports once the player has said yes (release spec 3.3, D9 (c)). A report is tried up to <see cref="CrashUploadLimits.AttemptsPerRun"/> times with a growing wait, a bad answer
/// from the server (4xx) is final, and after <see cref="CrashUploadLimits.MaxLaunches"/> launches of failures a report is left on the disk for good. What happened to each report is kept in
/// <c>&lt;zip&gt;.upload.json</c> beside it. A report that is not a crash or a hang (an F8 bug report) is never posted.
/// </summary>
public sealed class CrashUploader(Func<Uri?> endpoint, Func<UploadChoice> choice, ICrashTransport transport, string reportsDir, string gameVersion, Func<DateTime>? clock = null, Func<TimeSpan, CancellationToken, Task>? delay = null)
{
    private readonly Func<DateTime> _clock = clock ?? (() => DateTime.UtcNow);
    private readonly Func<TimeSpan, CancellationToken, Task> _delay = delay ?? ((t, ct) => Task.Delay(t, ct));
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    public sealed record Sidecar(int Launches, bool Sent, string SentAt, string LastError);

    public static string SidecarPath(string zip) => zip + ".upload.json";

    public static Sidecar ReadSidecar(string zip)
    {
        try { return File.Exists(SidecarPath(zip)) ? JsonSerializer.Deserialize<Sidecar>(File.ReadAllText(SidecarPath(zip)), Json) ?? new Sidecar(0, false, "", "") : new Sidecar(0, false, "", ""); }
        catch (Exception) { return new Sidecar(0, false, "", ""); }
    }

    private static void WriteSidecar(string zip, Sidecar s) { try { File.WriteAllText(SidecarPath(zip), JsonSerializer.Serialize(s, Json)); } catch (IOException) { } }

    /// <summary>The kind in the zip's <c>report.json</c> (<c>crash</c>, <c>hang</c>, <c>bug</c>, <c>feedback</c>), or empty when it is not a report zip. Reads only that one entry.</summary>
    public static string KindOf(string zip, out string id)
    {
        id = "";
        try
        {
            using var z = ZipFile.OpenRead(zip);
            var e = z.GetEntry("report.json"); if (e == null) return "";
            using var s = new StreamReader(e.Open());
            var n = JsonNode.Parse(s.ReadToEnd());
            id = (string?)n?["id"] ?? "";
            return (string?)n?["kind"] ?? "";
        }
        catch (Exception) { return ""; }
    }

    /// <summary>The zips a launch would try, newest first: crash and hang reports, not sent, not given up on, not too old, at most <see cref="CrashUploadLimits.MaxPerLaunch"/>.</summary>
    public List<string> Pending()
    {
        var l = new List<string>();
        if (!Directory.Exists(reportsDir)) return l;
        var now = _clock();
        foreach (var f in new DirectoryInfo(reportsDir).GetFiles("report-*.zip").OrderByDescending(f => f.LastWriteTimeUtc).ThenByDescending(f => f.Name, StringComparer.Ordinal))
        {
            if ((now - f.LastWriteTimeUtc).TotalDays > CrashUploadLimits.MaxAgeDays) continue;
            var sc = ReadSidecar(f.FullName);
            if (sc.Sent || sc.Launches >= CrashUploadLimits.MaxLaunches) continue;
            if (KindOf(f.FullName, out _) is not ("crash" or "hang")) continue;
            l.Add(f.FullName);
            if (l.Count == CrashUploadLimits.MaxPerLaunch) break;
        }
        return l;
    }

    /// <summary>Sends the pending crash reports when the policy allows (an address is set and the player said always). Returns what happened to each; with no permission it returns nothing and touches nothing.</summary>
    public async Task<List<UploadOutcome>> RunAsync(CancellationToken ct = default)
    {
        var results = new List<UploadOutcome>();
        var ep = endpoint();
        if (!CrashUploadPolicy.MaySend(ep, choice())) return results;
        foreach (var zip in Pending()) results.Add(await UploadAsync(ep!, zip, ct));
        return results;
    }

    /// <summary>Posts one zip: its size is fitted first, then up to three tries. The result is written beside the zip.</summary>
    public async Task<UploadOutcome> UploadAsync(Uri ep, string zip, CancellationToken ct = default)
    {
        var sc = ReadSidecar(zip);
        string kind = KindOf(zip, out string id);
        if (kind is not ("crash" or "hang")) return new UploadOutcome(zip, UploadState.Skipped, "only crash and hang reports are posted");
        string work = Path.Combine(reportsDir, ".upload-tmp");
        string? body = null;
        try
        {
            body = ReportSlimmer.Fit(zip, CrashUploadLimits.MaxUploadBytes, work);
            if (body == null)
            {
                WriteSidecar(zip, sc with { Launches = CrashUploadLimits.MaxLaunches, LastError = "too big" });
                return new UploadOutcome(zip, UploadState.Skipped, "too big to send even without its large files");
            }
            string last = "";
            int tries = 0;
            for (int i = 0; i < CrashUploadLimits.AttemptsPerRun; i++)
            {
                if (i > 0) await _delay(CrashUploadLimits.Backoff[Math.Min(i - 1, CrashUploadLimits.Backoff.Length - 1)], ct);
                tries++;
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(CrashUploadLimits.AttemptTimeout);
                TransportResult r;
                try
                {
                    await using var fs = new FileStream(body, FileMode.Open, FileAccess.Read, FileShare.Read);
                    r = await transport.PostAsync(ep, id, gameVersion, fs, fs.Length, cts.Token);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested) { r = new TransportResult(0, "timeout"); }
                catch (Exception ex) when (ex is not OperationCanceledException) { r = new TransportResult(0, ex.GetType().Name); }
                if (r.Ok)
                {
                    WriteSidecar(zip, new Sidecar(sc.Launches, true, _clock().ToString("s"), ""));
                    return new UploadOutcome(zip, UploadState.Sent, "", tries);
                }
                last = r.Status == 0 ? (r.Error.Length > 0 ? r.Error : "no answer") : "status " + r.Status;
                if (!r.Transient) { WriteSidecar(zip, new Sidecar(CrashUploadLimits.MaxLaunches, false, "", last)); return new UploadOutcome(zip, UploadState.Failed, last, tries); }
            }
            WriteSidecar(zip, new Sidecar(sc.Launches + 1, false, "", last));
            return new UploadOutcome(zip, UploadState.Failed, last, tries);
        }
        finally
        {
            try { if (body != null && body != zip && File.Exists(body)) File.Delete(body); } catch (IOException) { }
        }
    }
}
