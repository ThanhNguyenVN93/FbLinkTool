using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace FbLinkTool.Services;

public record OgData(string Title, string Description, string ImageUrl);

public static class OgFetcher
{
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = true })
    {
        Timeout = TimeSpan.FromSeconds(15),
    };

    static OgFetcher()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)");
    }

    public static async Task<OgData> FetchAsync(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var inputUri) ||
            (inputUri.Scheme != Uri.UriSchemeHttp && inputUri.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("URL must use http:// or https://.", nameof(url));
        }

        var fetchUrl = NormalizeFetchUrl(url);
        var html = await Http.GetStringAsync(fetchUrl);

        var title = GetMeta(html, "og:title") ?? GetTitle(html) ?? "";
        var description = GetMeta(html, "og:description") ?? GetMeta(html, "description") ?? "";
        var image = HtmlDecode(GetMeta(html, "og:image") ?? GetMeta(html, "og:image:secure_url") ?? "");

        if (!string.IsNullOrEmpty(image))
        {
            if (Uri.TryCreate(image, UriKind.Absolute, out var absImg) &&
                (absImg.Scheme == Uri.UriSchemeHttp || absImg.Scheme == Uri.UriSchemeHttps))
            {
                image = absImg.ToString();
            }
            else if (Uri.TryCreate(fetchUrl, UriKind.Absolute, out var baseUri) &&
                     Uri.TryCreate(baseUri, image, out var relImg) &&
                     (relImg.Scheme == Uri.UriSchemeHttp || relImg.Scheme == Uri.UriSchemeHttps))
            {
                image = relImg.ToString();
            }
            else
            {
                image = "";
            }
        }

        var ytId = ExtractYouTubeId(url);
        if (!string.IsNullOrEmpty(ytId))
        {
            image = $"https://img.youtube.com/vi/{ytId}/maxresdefault.jpg";
        }

        return new OgData(HtmlDecode(title), HtmlDecode(description), image);
    }

    private static string? GetMeta(string html, string property)
    {
        var m = Regex.Match(html,
            $@"<meta[^>]+property=[""']{Regex.Escape(property)}[""'][^>]+content=[""']([^""']*)[""']",
            RegexOptions.IgnoreCase);
        if (m.Success) return m.Groups[1].Value;

        m = Regex.Match(html,
            $@"<meta[^>]+name=[""']{Regex.Escape(property)}[""'][^>]+content=[""']([^""']*)[""']",
            RegexOptions.IgnoreCase);
        if (m.Success) return m.Groups[1].Value;

        m = Regex.Match(html,
            $@"<meta[^>]+content=[""']([^""']*)[""'][^>]+property=[""']{Regex.Escape(property)}[""']",
            RegexOptions.IgnoreCase);
        if (m.Success) return m.Groups[1].Value;

        m = Regex.Match(html,
            $@"<meta[^>]+content=[""']([^""']*)[""'][^>]+name=[""']{Regex.Escape(property)}[""']",
            RegexOptions.IgnoreCase);
        if (m.Success) return m.Groups[1].Value;

        return null;
    }

    private static string? GetTitle(string html)
    {
        var m = Regex.Match(html, @"<title[^>]*>([^<]+)</title>", RegexOptions.IgnoreCase);
        return m.Success ? m.Groups[1].Value : null;
    }

    private static string? ExtractYouTubeId(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return null;

        var host = uri.Host.ToLowerInvariant();
        if (host == "youtu.be" || host == "www.youtu.be")
        {
            var seg = uri.AbsolutePath.Trim('/').Split('/')[0];
            var m = Regex.Match(seg, @"^([a-zA-Z0-9_-]{11})$");
            return m.Success ? m.Groups[1].Value : null;
        }
        if (host == "youtube.com" || host.EndsWith(".youtube.com", StringComparison.Ordinal))
        {
            var m = Regex.Match(uri.Query, @"[?&]v=([a-zA-Z0-9_-]{11})(?:&|$)");
            if (m.Success) return m.Groups[1].Value;
            m = Regex.Match(uri.AbsolutePath, @"^/(?:shorts|embed)/([a-zA-Z0-9_-]{11})(?:/|$)");
            if (m.Success) return m.Groups[1].Value;
        }
        return null;
    }

    private static string NormalizeFetchUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return url;
        var host = uri.Host.ToLowerInvariant();
        if (host is "x.com" or "www.x.com" or "twitter.com" or "www.twitter.com")
            return new UriBuilder(uri) { Host = "fxtwitter.com" }.Uri.ToString();
        if (host is "tiktok.com" or "www.tiktok.com" or "vm.tiktok.com")
            return new UriBuilder(uri) { Host = "vxtiktok.com" }.Uri.ToString();
        if (host is "threads.net" or "www.threads.net" or "threads.com" or "www.threads.com")
            return new UriBuilder(uri) { Host = "vxthreads.net" }.Uri.ToString();
        if (host is "instagram.com" or "www.instagram.com")
            return new UriBuilder(uri) { Host = "ddinstagram.com" }.Uri.ToString();
        return url;
    }

    private static string HtmlDecode(string s) => WebUtility.HtmlDecode(s ?? "").Trim();
}
