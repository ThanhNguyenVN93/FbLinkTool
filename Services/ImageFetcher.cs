using System.Drawing;
using System.Drawing.Imaging;
using System.Net.Http;

namespace FbLinkTool.Services;

public record FetchedImage(string LocalPath, string FileName, int Width, int Height);

/// <summary>
/// Tai anh ve may local (tu URL hoac copy tu file) va chuan hoa ve JPEG,
/// gioi han kich thuoc toi da de Facebook luon fetch va hien thi duoc.
/// Anh sau khi xu ly se duoc upload len host cua ban (khong con phu thuoc
/// vao hotlink-protection cua nguon anh ban dau).
/// </summary>
public static class ImageFetcher
{
    private static readonly HttpClient Http = new(new HttpClientHandler
    {
        AllowAutoRedirect = true,
    })
    {
        Timeout = TimeSpan.FromSeconds(20),
    };

    static ImageFetcher()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd(
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) FbLinkTool/1.0");
    }

    private const int MaxDimension = 1200;
    private const long MaxFileSizeBytes = 5 * 1024 * 1024; // 5MB, an toan cho FB

    public static async Task<FetchedImage> FetchAsync(string sourceUrlOrPath, string outputDir, string slug)
    {
        Directory.CreateDirectory(outputDir);

        byte[] rawBytes;
        if (sourceUrlOrPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            sourceUrlOrPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            rawBytes = await Http.GetByteArrayAsync(sourceUrlOrPath);
        }
        else
        {
            rawBytes = await File.ReadAllBytesAsync(sourceUrlOrPath);
        }

        using var ms = new MemoryStream(rawBytes);
        using var original = Image.FromStream(ms);

        int width = original.Width;
        int height = original.Height;

        Image toSave = original;
        bool needsResize = width > MaxDimension || height > MaxDimension;
        Bitmap? resized = null;

        if (needsResize)
        {
            double scale = Math.Min((double)MaxDimension / width, (double)MaxDimension / height);
            int newWidth = (int)Math.Round(width * scale);
            int newHeight = (int)Math.Round(height * scale);

            resized = new Bitmap(newWidth, newHeight);
            using (var g = Graphics.FromImage(resized))
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.DrawImage(original, 0, 0, newWidth, newHeight);
            }
            toSave = resized;
            width = newWidth;
            height = newHeight;
        }

        var fileName = $"{slug}.jpg";
        var localPath = Path.Combine(outputDir, fileName);

        var jpegEncoder = GetEncoder(ImageFormat.Jpeg);
        var encParams = new EncoderParameters(1);
        encParams.Param[0] = new EncoderParameter(Encoder.Quality, 85L);

        toSave.Save(localPath, jpegEncoder, encParams);
        resized?.Dispose();

        // Neu van qua nang (anh goc rat chi tiet), giam chat luong them 1 lan.
        if (new FileInfo(localPath).Length > MaxFileSizeBytes)
        {
            using var ms2 = new MemoryStream();
            using (var reloaded = Image.FromFile(localPath))
            {
                var encParams2 = new EncoderParameters(1);
                encParams2.Param[0] = new EncoderParameter(Encoder.Quality, 65L);
                reloaded.Save(ms2, jpegEncoder, encParams2);
            }
            File.WriteAllBytes(localPath, ms2.ToArray());
        }

        return new FetchedImage(localPath, fileName, width, height);
    }

    private static ImageCodecInfo GetEncoder(ImageFormat format)
    {
        return ImageCodecInfo.GetImageDecoders().First(c => c.FormatID == format.Guid);
    }
}
