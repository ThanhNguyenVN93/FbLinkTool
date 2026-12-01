using System.Net.Http;

namespace FbLinkTool.Services;

public static class FbScraper
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(15),
    };

    /// <summary>
    /// Calls Facebook Graph API to force re-scraping OG tags for the given URL.
    /// Requires an App Access Token in the format "AppID|AppSecret".
    /// </summary>
    public static async Task<bool> ScrapeAsync(string url, string appToken)
    {
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(appToken))
            return false;

        try
        {
            var endpoint =
                $"https://graph.facebook.com/?id={Uri.EscapeDataString(url)}&scrape=true&access_token={Uri.EscapeDataString(appToken.Trim())}";
            using var resp = await Http.PostAsync(endpoint, null);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }
}
