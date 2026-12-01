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
        var fetchUrl = NormalizeFetchUrl(url);
        var html = await Http.GetStringAsync(fetchUrl);

        var title = GetMeta(html, "og:title") ?? GetTitle(html) ?? "";
        var description = GetMeta(html, "og:description") ?? GetMeta(html, "description") ?? "";
        var image = GetMeta(html, "og:image") ?? GetMeta(html, "og:image:secure_url") ?? "";

        if (!string.IsNullOrEmpty(image) && !image.StartsWith("http"))
        {
            var baseUri = new Uri(url);
            image = new Uri(baseUri, image).ToString();
        }

        return new OgData(HtmlDecode(title), HtmlDecode(description), image.Trim());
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

    private static string NormalizeFetchUrl(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            (uri.Host.Equals("x.com", StringComparison.OrdinalIgnoreCase) ||
             uri.Host.Equals("www.x.com", StringComparison.OrdinalIgnoreCase) ||
             uri.Host.Equals("twitter.com", StringComparison.OrdinalIgnoreCase) ||
             uri.Host.Equals("www.twitter.com", StringComparison.OrdinalIgnoreCase)))
        {
            var builder = new UriBuilder(uri) { Host = "fxtwitter.com" };
            return builder.Uri.ToString();
        }
        return url;
    }

    private static string HtmlDecode(string s) => s
        .Replace("&amp;", "&").Replace("&lt;", "<").Replace("&gt;", ">")
        .Replace("&quot;", "\"").Replace("&#39;", "'").Replace("&apos;", "'")
        .Trim();
}
