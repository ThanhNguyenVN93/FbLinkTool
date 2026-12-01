using System.Net;

namespace FbLinkTool.Services;

public class FtpSettings
{
    public string Host { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string RemoteBaseDir { get; set; } = "/go";
    public bool UseSsl { get; set; } = true;
}

/// <summary>
/// Upload file len host qua FTP/FTPS (FtpWebRequest co san trong .NET,
/// khong can them thu vien ngoai). Moi slug la mot thu muc rieng tren host
/// chua index.html + file anh, vi du: /go/abc123/index.html.
/// </summary>
public static class FtpUploader
{
    public static async Task EnsureDirectoryAsync(FtpSettings settings, string relativeDir)
    {
        var url = BuildUrl(settings, relativeDir);
        var request = CreateRequest(settings, url, WebRequestMethods.Ftp.MakeDirectory);
        try
        {
            using var response = (FtpWebResponse)await request.GetResponseAsync();
        }
        catch (WebException ex) when (ex.Response is FtpWebResponse resp &&
                                       resp.StatusCode == FtpStatusCode.ActionNotTakenFileUnavailable)
        {
            // Thu muc da ton tai - bo qua.
        }
    }

    public static async Task UploadFileAsync(FtpSettings settings, string relativePath, string localFilePath)
    {
        var url = BuildUrl(settings, relativePath);
        var request = CreateRequest(settings, url, WebRequestMethods.Ftp.UploadFile);

        var fileBytes = await File.ReadAllBytesAsync(localFilePath);
        request.ContentLength = fileBytes.Length;

        using (var requestStream = await request.GetRequestStreamAsync())
        {
            await requestStream.WriteAsync(fileBytes);
        }

        using var response = (FtpWebResponse)await request.GetResponseAsync();
    }

    public static async Task DeleteDirectoryBestEffortAsync(FtpSettings settings, string relativeDir, IEnumerable<string> fileNames)
    {
        foreach (var name in fileNames)
        {
            try
            {
                var fileUrl = BuildUrl(settings, $"{relativeDir}/{name}");
                var delRequest = CreateRequest(settings, fileUrl, WebRequestMethods.Ftp.DeleteFile);
                using var resp = (FtpWebResponse)await delRequest.GetResponseAsync();
            }
            catch
            {
                // best effort - bo qua loi xoa tung file
            }
        }

        try
        {
            var dirUrl = BuildUrl(settings, relativeDir);
            var rmRequest = CreateRequest(settings, dirUrl, WebRequestMethods.Ftp.RemoveDirectory);
            using var resp = (FtpWebResponse)await rmRequest.GetResponseAsync();
        }
        catch
        {
            // best effort
        }
    }

    private static string BuildUrl(FtpSettings settings, string relativePath)
    {
        var baseDir = settings.RemoteBaseDir.Trim('/');
        var rel = relativePath.Trim('/');
        var path = string.IsNullOrEmpty(baseDir) ? rel : $"{baseDir}/{rel}";
        return $"ftp://{settings.Host.TrimEnd('/')}/{path}";
    }

    private static FtpWebRequest CreateRequest(FtpSettings settings, string url, string method)
    {
        // HttpClient does not support ftp://; FtpWebRequest is the built-in .NET option without external packages.
#pragma warning disable SYSLIB0014
        var request = (FtpWebRequest)WebRequest.Create(url);
#pragma warning restore SYSLIB0014
        request.Method = method;
        request.Credentials = new NetworkCredential(settings.Username, settings.Password);
        request.UsePassive = true;
        request.UseBinary = true;
        request.EnableSsl = settings.UseSsl;
        request.KeepAlive = false;
        return request;
    }
}
