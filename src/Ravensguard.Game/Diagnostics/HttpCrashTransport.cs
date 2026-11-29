using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Ravensguard.Sim.Diagnostics;

namespace Ravensguard.Game.Diagnostics;

/// <summary>
/// The one place in the game that touches the network (release spec 3.3, D9 (c); the TR-8 test names this file and no other). It posts a crash report zip to the address the build owner set, once the player has said yes,
/// and does nothing else: no cookies, no credentials, no redirect to another host, nothing read from the answer but the status. The address and the player's answer are checked before it is ever called
/// (<see cref="CrashUploadPolicy"/>), and the tests use a fake in its place.
/// </summary>
public sealed class HttpCrashTransport : ICrashTransport
{
    static readonly HttpClient Client = Make();

    static HttpClient Make()
    {
        var h = new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false, UseProxy = true, ConnectTimeout = TimeSpan.FromSeconds(15) };
        return new HttpClient(h) { Timeout = Timeout.InfiniteTimeSpan };       // the uploader's own per-try timeout cancels it
    }

    public async Task<TransportResult> PostAsync(Uri endpoint, string reportId, string gameVersion, Stream body, long length, CancellationToken ct)
    {
        try
        {
            using var content = new StreamContent(body);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
            content.Headers.ContentLength = length;
            using var req = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = content };
            req.Headers.TryAddWithoutValidation("X-Report-Id", reportId);
            req.Headers.TryAddWithoutValidation("X-Game-Version", gameVersion);
            req.Headers.UserAgent.ParseAdd("RavensguardCrashReport/1");
            using var res = await Client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            return new TransportResult((int)res.StatusCode);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { return new TransportResult(0, ex.GetType().Name); }       // the type only: a message can hold an address or a path
    }
}
