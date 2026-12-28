using System.Net;
using System.Text;
using System.Text.Json;
using FbLinkTool.Models;

namespace FbLinkTool.Services;

/// <summary>
/// Lightweight loopback-only HTTP server (127.0.0.1:17890) so the browser extension
/// can sync LinkEntry history directly with %AppData%\FbLinkTool\links.json when the app is running.
/// </summary>
public sealed class LocalSyncServer : IDisposable
{
    public const int DefaultPort = 17890;

    private readonly LinkStore _store;
    private readonly Action? _onSynced;
    private readonly HttpListener _listener = new();
    private readonly CancellationTokenSource _cts = new();

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = false,
    };

    public LocalSyncServer(LinkStore store, Action? onSynced = null, int port = DefaultPort)
    {
        _store = store;
        _onSynced = onSynced;
        _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
    }

    public void Start()
    {
        try
        {
            _listener.Start();
            _ = Task.Run(() => ListenLoopAsync(_cts.Token));
        }
        catch
        {
            // Port busy or listener unavailable — fail silently so desktop app still works.
        }
    }

    private async Task ListenLoopAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested && _listener.IsListening)
        {
            HttpListenerContext ctx;
            try
            {
                ctx = await _listener.GetContextAsync().WaitAsync(ct);
            }
            catch
            {
                break;
            }
            _ = Task.Run(() => HandleRequestAsync(ctx), ct);
        }
    }

    private async Task HandleRequestAsync(HttpListenerContext ctx)
    {
        var req = ctx.Request;
        var res = ctx.Response;

        res.Headers["Access-Control-Allow-Origin"] = "*";
        res.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
        res.Headers["Access-Control-Allow-Headers"] = "Content-Type";

        try
        {
            if (req.HttpMethod.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase))
            {
                res.StatusCode = 204;
                res.Close();
                return;
            }

            var path = req.Url?.AbsolutePath.TrimEnd('/').ToLowerInvariant() ?? "";

            if (req.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase) && path == "/health")
            {
                await WriteJsonAsync(res, 200, new { ok = true, app = "FbLinkTool" });
                return;
            }

            if (req.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase) && path == "/links")
            {
                var entries = _store.Load();
                await WriteJsonAsync(res, 200, new { entries });
                return;
            }

            if (req.HttpMethod.Equals("POST", StringComparison.OrdinalIgnoreCase) && path == "/links/sync")
            {
                using var reader = new StreamReader(req.InputStream, req.ContentEncoding ?? Encoding.UTF8);
                var body = await reader.ReadToEndAsync();
                var payload = JsonSerializer.Deserialize<SyncPayload>(body, JsonOpts) ?? new SyncPayload();

                var merged = MergeEntries(_store.Load(), payload.Entries ?? new(), payload.DeletedSlugs ?? new());
                _store.Save(merged);
                _onSynced?.Invoke();

                await WriteJsonAsync(res, 200, new { ok = true, entries = merged });
                return;
            }

            await WriteJsonAsync(res, 404, new { error = "Not found" });
        }
        catch (Exception ex)
        {
            try
            {
                await WriteJsonAsync(res, 400, new { error = ex.Message });
            }
            catch { }
        }
    }

    private static List<LinkEntry> MergeEntries(
        List<LinkEntry> local,
        List<LinkEntry> incoming,
        List<string> deletedSlugs)
    {
        var deletedSet = new HashSet<string>(
            deletedSlugs.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s.Trim()),
            StringComparer.OrdinalIgnoreCase);

        var map = new Dictionary<string, LinkEntry>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in local)
        {
            if (item == null || !LinkStore.IsValidSlug(item.Slug)) continue;
            if (deletedSet.Contains(item.Slug)) continue;
            map[item.Slug] = item;
        }

        foreach (var item in incoming)
        {
            if (item == null) continue;
            item.Slug = (item.Slug ?? "").Trim();
            if (!LinkStore.IsValidSlug(item.Slug) || deletedSet.Contains(item.Slug)) continue;
            if (!LinkStore.IsSafeHttpUrl(item.TargetUrl) || !LinkStore.IsSafeHttpUrl(item.PublicLink)) continue;
            if (!string.IsNullOrEmpty(item.ImageUrl) && !LinkStore.IsSafeFileName(item.ImageUrl))
                item.ImageUrl = "";

            if (map.TryGetValue(item.Slug, out var existing))
            {
                if (item.Created > existing.Created)
                    map[item.Slug] = item;
            }
            else
            {
                map[item.Slug] = item;
            }
        }

        return map.Values.OrderByDescending(e => e.Created).ToList();
    }

    private static async Task WriteJsonAsync(HttpListenerResponse res, int status, object data)
    {
        var json = JsonSerializer.Serialize(data, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        });
        var bytes = Encoding.UTF8.GetBytes(json);
        res.StatusCode = status;
        res.ContentType = "application/json; charset=utf-8";
        res.ContentLength64 = bytes.Length;
        await res.OutputStream.WriteAsync(bytes);
        res.Close();
    }

    public void Dispose()
    {
        _cts.Cancel();
        try { _listener.Stop(); } catch { }
        try { _listener.Close(); } catch { }
        _cts.Dispose();
    }

    private sealed class SyncPayload
    {
        public List<LinkEntry>? Entries { get; set; }
        public List<string>? DeletedSlugs { get; set; }
    }
}
