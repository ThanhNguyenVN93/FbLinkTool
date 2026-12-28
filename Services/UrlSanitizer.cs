using System.Net;
using System.Text.RegularExpressions;

namespace FbLinkTool.Services;

public static partial class UrlSanitizer
{
    private static readonly HttpClient AliveHttp = CreateAliveClient();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    private static HttpClient CreateAliveClient()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        };
        var client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(4),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0");
        return client;
    }

    /// <summary>
    /// Strips all whitespace from a raw URL string and validates that it is an
    /// http:// or https:// URL with a valid host (localhost or domain with TLD).
    /// </summary>
    public static bool TryCleanAndValidate(string? raw, out string cleanUrl, out string error)
    {
        cleanUrl = WhitespaceRegex().Replace(raw ?? "", "");
        error = "";

        if (cleanUrl.Length == 0)
        {
            error = "URL trống / URL is empty.";
            return false;
        }

        if (!Uri.TryCreate(cleanUrl, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            error = "URL không hợp lệ (cần http:// hoặc https://).";
            return false;
        }

        var host = uri.Host ?? "";
        bool isLocal = host.Equals("localhost", StringComparison.OrdinalIgnoreCase);
        if (!isLocal && (!host.Contains('.') || host.StartsWith('.') || host.EndsWith('.') || host.Contains("..")))
        {
            error = "URL không hợp lệ (tên miền thiếu phần mở rộng, ví dụ .com).";
            return false;
        }

        return true;
    }

    /// <summary>
    /// Verifies DNS resolution and performs an HTTP HEAD check (4s timeout).
    /// Rejects 404/410 and unreachable hosts; treats other HTTP statuses (401/403/405/etc.) as alive.
    /// </summary>
    public static async Task<(bool IsAlive, string? Error)> CheckAliveAsync(string url, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            return (false, "URL không hợp lệ.");

        try
        {
            var addrs = await Dns.GetHostAddressesAsync(uri.Host, ct);
            if (addrs == null || addrs.Length == 0)
                return (false, "Tên miền không tồn tại (DNS lỗi).");
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return (false, "Tên miền không tồn tại hoặc không phân giải được DNS.");
        }

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Head, uri);
            using var resp = await AliveHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            int code = (int)resp.StatusCode;
            if (code is 404 or 410)
                return (false, $"Link không tồn tại (HTTP {code}).");

            return (true, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (TaskCanceledException)
        {
            return (false, "Trang web không phản hồi (timeout).");
        }
        catch (HttpRequestException)
        {
            return (false, "Trang web không phản hồi hoặc không thể kết nối.");
        }
        catch
        {
            return (false, "Không thể kết nối tới trang web.");
        }
    }
}
