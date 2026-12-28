using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace FbLinkTool.Services;

public class AppSettings
{
    public string BaseUrl { get; set; } = "https://nguyenthanhdev.com/go";
    public FtpSettings Ftp { get; set; } = new();
    public string EncryptedFtpPassword { get; set; } = "";
    public GitHubSettings GitHub { get; set; } = new();
    public string EncryptedGitHubToken { get; set; } = "";
    public string EncryptedFbAppToken { get; set; } = "";
    [System.Text.Json.Serialization.JsonIgnore]
    public string FbAppToken { get; set; } = "";
    public string AnalyticsId { get; set; } = "";
    public DateTime? GitHubTokenExpiry { get; set; }
    public bool UseGitHub { get; set; } = false;
    // null = first run (will default to true), false = user explicitly disabled
    public bool? StartWithWindows { get; set; } = null;
    public bool StartMinimized { get; set; } = true;
    public bool IsDarkMode { get; set; } = false;
    public string Language { get; set; } = "vi";
    public bool QuickRedirect { get; set; } = false;
}

/// <summary>
/// Luu cau hinh (bao gom mat khau FTP) vao %AppData%, mat khau duoc ma hoa
/// bang DPAPI (CurrentUser) - chi tai khoan Windows hien tai tren chinh may
/// nay moi giai ma duoc, khong luu plaintext ra dia.
/// </summary>
public static class SecureConfig
{
    private static readonly string ConfigPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "FbLinkTool", "settings.json");

    public static AppSettings Load()
    {
        if (!File.Exists(ConfigPath))
        {
            return new AppSettings();
        }

        AppSettings settings;
        try
        {
            var json = File.ReadAllText(ConfigPath);
            settings = JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }

        if (!string.IsNullOrEmpty(settings.EncryptedFtpPassword))
        {
            try
            {
                var encryptedBytes = Convert.FromBase64String(settings.EncryptedFtpPassword);
                var plainBytes = ProtectedData.Unprotect(encryptedBytes, null, DataProtectionScope.CurrentUser);
                settings.Ftp.Password = Encoding.UTF8.GetString(plainBytes);
            }
            catch
            {
                settings.Ftp.Password = "";
            }
        }

        if (!string.IsNullOrEmpty(settings.EncryptedGitHubToken))
        {
            try
            {
                var encryptedBytes = Convert.FromBase64String(settings.EncryptedGitHubToken);
                var plainBytes = ProtectedData.Unprotect(encryptedBytes, null, DataProtectionScope.CurrentUser);
                settings.GitHub.Token = Encoding.UTF8.GetString(plainBytes);
            }
            catch
            {
                settings.GitHub.Token = "";
            }
        }

        if (!string.IsNullOrEmpty(settings.EncryptedFbAppToken))
        {
            try
            {
                var encryptedBytes = Convert.FromBase64String(settings.EncryptedFbAppToken);
                var plainBytes = ProtectedData.Unprotect(encryptedBytes, null, DataProtectionScope.CurrentUser);
                settings.FbAppToken = Encoding.UTF8.GetString(plainBytes);
            }
            catch
            {
                settings.FbAppToken = "";
            }
        }

        return settings;
    }

    public static void Save(AppSettings settings)
    {
        var toSave = new AppSettings
        {
            BaseUrl = settings.BaseUrl,
            AnalyticsId = settings.AnalyticsId,
            GitHubTokenExpiry = settings.GitHubTokenExpiry,
            UseGitHub = settings.UseGitHub,
            Ftp = new FtpSettings
            {
                Host = settings.Ftp.Host,
                Username = settings.Ftp.Username,
                RemoteBaseDir = settings.Ftp.RemoteBaseDir,
                UseSsl = settings.Ftp.UseSsl,
                Password = "",
            },
            GitHub = new GitHubSettings
            {
                Owner = settings.GitHub.Owner,
                Repo = settings.GitHub.Repo,
                BasePath = settings.GitHub.BasePath,
                Token = "",
            },
            StartWithWindows = settings.StartWithWindows,
            StartMinimized = settings.StartMinimized,
            IsDarkMode = settings.IsDarkMode,
            Language = settings.Language,
            QuickRedirect = settings.QuickRedirect,
        };

        if (!string.IsNullOrEmpty(settings.Ftp.Password))
        {
            var plainBytes = Encoding.UTF8.GetBytes(settings.Ftp.Password);
            var encryptedBytes = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);
            toSave.EncryptedFtpPassword = Convert.ToBase64String(encryptedBytes);
        }

        if (!string.IsNullOrEmpty(settings.GitHub.Token))
        {
            var plainBytes = Encoding.UTF8.GetBytes(settings.GitHub.Token);
            var encryptedBytes = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);
            toSave.EncryptedGitHubToken = Convert.ToBase64String(encryptedBytes);
        }

        if (!string.IsNullOrEmpty(settings.FbAppToken))
        {
            var plainBytes = Encoding.UTF8.GetBytes(settings.FbAppToken);
            var encryptedBytes = ProtectedData.Protect(plainBytes, null, DataProtectionScope.CurrentUser);
            toSave.EncryptedFbAppToken = Convert.ToBase64String(encryptedBytes);
        }

        var dir = Path.GetDirectoryName(ConfigPath)!;
        Directory.CreateDirectory(dir);
        File.WriteAllText(ConfigPath, JsonSerializer.Serialize(toSave, new JsonSerializerOptions { WriteIndented = true }));
    }
}
