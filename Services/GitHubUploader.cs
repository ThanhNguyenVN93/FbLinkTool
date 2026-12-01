using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace FbLinkTool.Services;

public class GitHubSettings
{
    public string Owner { get; set; } = "";
    public string Repo { get; set; } = "";
    public string Token { get; set; } = "";
    public string BasePath { get; set; } = "go";
}

public static class GitHubUploader
{
    private static readonly HttpClient Http = new();

    public static async Task UploadFileAsync(GitHubSettings settings, string relativePath, string localFilePath)
    {
        var bytes = await File.ReadAllBytesAsync(localFilePath);
        var base64 = Convert.ToBase64String(bytes);
        var apiUrl = BuildApiUrl(settings, relativePath);

        string? sha = await GetFileShaAsync(settings, apiUrl);

        var payload = new Dictionary<string, string>
        {
            ["message"] = $"Update {relativePath}",
            ["content"] = base64,
        };
        if (sha != null) payload["sha"] = sha;

        var json = JsonSerializer.Serialize(payload);
        var request = new HttpRequestMessage(HttpMethod.Put, apiUrl)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        SetAuthHeaders(request, settings.Token);

        var response = await Http.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync();
            throw new Exception($"GitHub API {response.StatusCode}: {body}");
        }
    }

    public static async Task DeleteDirectoryBestEffortAsync(GitHubSettings settings, string slug, IEnumerable<string> fileNames)
    {
        foreach (var name in fileNames)
        {
            var relativePath = $"{slug}/{name}";
            var apiUrl = BuildApiUrl(settings, relativePath);
            string? sha = await GetFileShaAsync(settings, apiUrl);
            if (sha == null) continue;

            var payload = new Dictionary<string, string>
            {
                ["message"] = $"Delete {relativePath}",
                ["sha"] = sha,
            };
            var json = JsonSerializer.Serialize(payload);
            var request = new HttpRequestMessage(HttpMethod.Delete, apiUrl)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
            SetAuthHeaders(request, settings.Token);

            try { await Http.SendAsync(request); } catch { }
        }
    }

    public static async Task<bool> TestConnectionAsync(GitHubSettings settings)
    {
        var url = $"https://api.github.com/repos/{settings.Owner}/{settings.Repo}";
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        SetAuthHeaders(request, settings.Token);
        var response = await Http.SendAsync(request);
        return response.IsSuccessStatusCode;
    }

    private static async Task<string?> GetFileShaAsync(GitHubSettings settings, string apiUrl)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, apiUrl);
        SetAuthHeaders(request, settings.Token);
        try
        {
            var response = await Http.SendAsync(request);
            if (!response.IsSuccessStatusCode) return null;
            var json = await response.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.GetProperty("sha").GetString();
        }
        catch { return null; }
    }

    private static string BuildApiUrl(GitHubSettings settings, string relativePath)
    {
        var basePath = settings.BasePath.Trim('/');
        var rel = relativePath.Trim('/');
        var fullPath = string.IsNullOrEmpty(basePath) ? rel : $"{basePath}/{rel}";
        return $"https://api.github.com/repos/{settings.Owner}/{settings.Repo}/contents/{fullPath}";
    }

    private static void SetAuthHeaders(HttpRequestMessage request, string token)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.UserAgent.ParseAdd("FbLinkTool/1.0");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
    }
}
