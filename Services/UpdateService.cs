using System.IO.Compression;
using System.Net.Http.Json;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace FbLinkTool.Services;

public record ReleaseAsset(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("browser_download_url")] string DownloadUrl,
    [property: JsonPropertyName("size")] long Size);

public record ReleaseInfo(
    Version LatestVersion,
    string TagName,
    string ZipUrl,
    string Sha256Url,
    string ZipFileName);

public static class UpdateService
{
    private const string Owner = "ThanhNguyenVN93";
    private const string Repo = "FbLinkTool";
    private const string AllowedBase = $"https://github.com/{Owner}/{Repo}/releases/download/";
    private const string ApiUrl = $"https://api.github.com/repos/{Owner}/{Repo}/releases/latest";
    private const long MaxExtractBytes = 200L * 1024 * 1024;

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(30),
    };

    static UpdateService()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("FbLinkTool-Updater/1.0");
        Http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    public static Version CurrentVersion
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(1, 0, 0);
            return new Version(v.Major, v.Minor, v.Build);
        }
    }

    public static bool IsNewer(Version latest) => latest > CurrentVersion;

    public static async Task<ReleaseInfo?> GetLatestReleaseAsync(CancellationToken ct = default)
    {
        try
        {
            var root = await Http.GetFromJsonAsync<JsonElement>(ApiUrl, ct);

            if (root.TryGetProperty("draft", out var d) && d.GetBoolean()) return null;
            if (root.TryGetProperty("prerelease", out var p) && p.GetBoolean()) return null;

            var tagName = root.GetProperty("tag_name").GetString() ?? "";
            if (!TryParseVersion(tagName, out var ver)) return null;
            if (!IsNewer(ver)) return null;

            var assets = root.GetProperty("assets").EnumerateArray()
                .Select(a => new ReleaseAsset(
                    a.GetProperty("name").GetString() ?? "",
                    a.GetProperty("browser_download_url").GetString() ?? "",
                    a.GetProperty("size").GetInt64()))
                .ToList();

            var zipName = $"FbLinkTool-{tagName}-win-x64.zip";
            var zipAsset = assets.FirstOrDefault(a => a.Name == zipName);
            var sha256Asset = assets.FirstOrDefault(a => a.Name == "SHA256SUMS.txt");

            if (zipAsset == null) return null;
            if (!zipAsset.DownloadUrl.StartsWith(AllowedBase, StringComparison.Ordinal)) return null;
            if (sha256Asset != null &&
                !sha256Asset.DownloadUrl.StartsWith(AllowedBase, StringComparison.Ordinal))
                return null;

            return new ReleaseInfo(ver, tagName, zipAsset.DownloadUrl,
                sha256Asset?.DownloadUrl ?? "", zipName);
        }
        catch { return null; }
    }

    public static async Task DownloadAndApplyAsync(
        ReleaseInfo release,
        IProgress<(int Percent, string Status)> progress,
        CancellationToken ct = default)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"FbLinkTool_update_{release.TagName}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var zipPath = Path.Combine(tempDir, release.ZipFileName);

            progress.Report((5, "Downloading update..."));
            await DownloadFileAsync(release.ZipUrl, zipPath,
                new Progress<int>(p => progress.Report((5 + p * 60 / 100, "Downloading update..."))), ct);

            if (!string.IsNullOrEmpty(release.Sha256Url))
            {
                progress.Report((68, "Verifying integrity..."));
                await VerifySha256Async(zipPath, release.Sha256Url, release.ZipFileName, ct);
            }

            progress.Report((78, "Extracting..."));
            var newExePath = ExtractExe(zipPath, tempDir);

            progress.Report((94, "Applying update..."));
            ApplyUpdate(newExePath);
        }
        catch
        {
            try { Directory.Delete(tempDir, true); } catch { }
            throw;
        }
    }

    private static async Task DownloadFileAsync(
        string url, string destPath,
        IProgress<int>? progress, CancellationToken ct)
    {
        if (!url.StartsWith(AllowedBase, StringComparison.Ordinal))
            throw new InvalidOperationException("Download URL is not from the allowed source.");

        using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();

        var total = resp.Content.Headers.ContentLength ?? -1;
        await using var src = await resp.Content.ReadAsStreamAsync(ct);
        await using var dst = File.Create(destPath);
        var buf = new byte[81920];
        long downloaded = 0;
        int read;
        while ((read = await src.ReadAsync(buf, ct)) > 0)
        {
            await dst.WriteAsync(buf.AsMemory(0, read), ct);
            downloaded += read;
            if (total > 0) progress?.Report((int)(downloaded * 100 / total));
        }
    }

    private static async Task VerifySha256Async(
        string filePath, string sha256Url,
        string expectedFileName, CancellationToken ct)
    {
        if (!sha256Url.StartsWith(AllowedBase, StringComparison.Ordinal))
            throw new InvalidOperationException("SHA256SUMS URL is not from the allowed source.");

        var sumsText = await Http.GetStringAsync(sha256Url, ct);
        string? expectedHash = null;
        foreach (var line in sumsText.Split('\n',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split(new[] { ' ', '\t' }, 2, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 2 && parts[1].Trim() == expectedFileName)
            {
                expectedHash = parts[0].Trim().ToUpperInvariant();
                break;
            }
        }
        if (expectedHash == null)
            throw new Exception($"SHA256SUMS.txt has no entry for {expectedFileName}.");

        using var sha = SHA256.Create();
        await using var fs = File.OpenRead(filePath);
        var hashBytes = await sha.ComputeHashAsync(fs, ct);
        var actual = Convert.ToHexString(hashBytes).ToUpperInvariant();

        if (actual != expectedHash)
            throw new Exception($"SHA256 mismatch.\nExpected: {expectedHash}\nActual:   {actual}");
    }

    private static string ExtractExe(string zipPath, string destDir)
    {
        var destDirFull = Path.GetFullPath(destDir) + Path.DirectorySeparatorChar;
        long totalExtracted = 0;
        string? exeDestPath = null;

        using var zip = ZipFile.OpenRead(zipPath);
        foreach (var entry in zip.Entries)
        {
            // Zip-Slip guard
            var destPath = Path.GetFullPath(Path.Combine(destDir, entry.FullName));
            if (!destPath.StartsWith(destDirFull, StringComparison.OrdinalIgnoreCase))
                throw new Exception($"Zip-Slip detected in entry: {entry.FullName}");

            totalExtracted += entry.Length;
            if (totalExtracted > MaxExtractBytes)
                throw new Exception("Extracted content exceeds the 200 MB safety limit.");

            if (entry.Name.Equals("FbLinkTool.exe", StringComparison.OrdinalIgnoreCase))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                entry.ExtractToFile(destPath, overwrite: true);
                exeDestPath = destPath;
            }
        }

        if (exeDestPath == null)
            throw new Exception("FbLinkTool.exe not found inside the update archive.");

        return exeDestPath;
    }

    private static void ApplyUpdate(string newExePath)
    {
        var currentExe = Environment.ProcessPath
            ?? Path.Combine(AppContext.BaseDirectory, "FbLinkTool.exe");
        var stagingPath = currentExe + ".update";

        File.Copy(newExePath, stagingPath, overwrite: true);

        // Batch replaces exe after process exits
        var bat = Path.Combine(Path.GetTempPath(), "FbLinkTool_apply_update.bat");
        File.WriteAllText(bat, $"""
            @echo off
            timeout /t 2 /nobreak >nul
            move /y "{stagingPath}" "{currentExe}"
            if errorlevel 1 (
                echo Update failed. Please replace manually.
                pause
            ) else (
                start "" "{currentExe}"
            )
            del "%~f0"
            """);

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c \"{bat}\"",
            WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden,
            CreateNoWindow = true,
            UseShellExecute = true,
        });

        Application.Exit();
    }

    public static bool TryParseVersion(string tag, out Version version)
    {
        version = new Version(0, 0, 0);
        return Version.TryParse(tag.TrimStart('v'), out version!);
    }
}
