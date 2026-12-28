using FbLinkTool.Models;
using FbLinkTool.Services;

namespace FbLinkTool;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var urlArgs = args.Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToArray();
        if (urlArgs.Length > 0)
        {
            var rawUrl = string.Join(" ", urlArgs);
            var (exitCode, publicLink) = RunCliAsync(rawUrl).GetAwaiter().GetResult();
            if (exitCode == 0 && !string.IsNullOrEmpty(publicLink))
            {
                try { Clipboard.SetText(publicLink); } catch { }
                Console.WriteLine(publicLink);
            }
            return exitCode;
        }

        using var mutex = new Mutex(true, "FbLinkTool_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
            return 0;

        ApplicationConfiguration.Initialize();
        bool startMinimized = Array.Exists(args, a =>
            a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        Application.Run(new MainForm(startMinimized));
        return 0;
    }

    private static async Task<(int ExitCode, string? PublicLink)> RunCliAsync(string rawUrl)
    {
        var settings = SecureConfig.Load();
        bool hasConfig = settings.UseGitHub
            ? (!string.IsNullOrWhiteSpace(settings.GitHub.Token)
               && !string.IsNullOrWhiteSpace(settings.GitHub.Owner)
               && !string.IsNullOrWhiteSpace(settings.GitHub.Repo))
            : !string.IsNullOrWhiteSpace(settings.Ftp.Host);

        if (!hasConfig || !LinkStore.IsSafeHttpUrl(settings.BaseUrl))
        {
            Console.Error.WriteLine("Upload configuration is missing or invalid. Open FbLinkTool GUI to configure GitHub or FTP and BaseUrl.");
            return (2, null);
        }

        if (!UrlSanitizer.TryCleanAndValidate(rawUrl, out var cleanUrl, out var urlError))
        {
            Console.Error.WriteLine(urlError);
            return (1, null);
        }

        var (isAlive, aliveError) = await UrlSanitizer.CheckAliveAsync(cleanUrl);
        if (!isAlive)
        {
            Console.Error.WriteLine(aliveError ?? "Target URL is unreachable.");
            return (1, null);
        }

        var localDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FbLinkTool");
        var store = new LinkStore(Path.Combine(localDataDir, "links.json"));

        string slug;
        do { slug = RandomSlug(); } while (store.SlugExists(slug));

        var publicLink = $"{settings.BaseUrl.TrimEnd('/')}/{slug}/";
        var html = HtmlGenerator.BuildMinimalRedirectHtml(cleanUrl);
        var tempDir = Path.Combine(Path.GetTempPath(), "FbLinkTool_cli_" + slug);
        var htmlPath = Path.Combine(tempDir, "index.html");

        try
        {
            Directory.CreateDirectory(tempDir);
            await File.WriteAllTextAsync(htmlPath, html);

            if (settings.UseGitHub)
            {
                await GitHubUploader.UploadFileAsync(settings.GitHub, $"{slug}/index.html", htmlPath);
            }
            else
            {
                await FtpUploader.EnsureDirectoryAsync(settings.Ftp, slug);
                await FtpUploader.UploadFileAsync(settings.Ftp, $"{slug}/index.html", htmlPath);
            }

            store.Add(new LinkEntry
            {
                Slug = slug,
                TargetUrl = cleanUrl,
                Title = cleanUrl,
                Description = "",
                ImageUrl = "",
                PublicLink = publicLink,
                Tag = "",
                Created = DateTime.Now,
            });

            return (0, publicLink);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Failed to create shortlink: " + ex.Message);
            return (3, null);
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    private static string RandomSlug()
    {
        const string chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        return new string(Enumerable.Range(0, 6).Select(_ => chars[Random.Shared.Next(chars.Length)]).ToArray());
    }
}
