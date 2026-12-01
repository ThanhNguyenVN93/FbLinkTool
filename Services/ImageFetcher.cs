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

    /// <summary>
    /// Generates a 1200x630 fallback OG image with gradient background and title text.
    /// </summary>
    public static FetchedImage GenerateFallbackOgImage(string title, string domain, string outputDir, string slug)
    {
        Directory.CreateDirectory(outputDir);
        const int w = 1200, h = 630;
        using var bmp = new Bitmap(w, h);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using var brush = new System.Drawing.Drawing2D.LinearGradientBrush(
                new Rectangle(0, 0, w, h),
                Color.FromArgb(0x0F, 0x17, 0x2A),
                Color.FromArgb(0x1E, 0x40, 0xAF),
                45f);
            g.FillRectangle(brush, 0, 0, w, h);

            using var domainFont = new Font("Segoe UI", 24F, FontStyle.Bold);
            using var domainBrush = new SolidBrush(Color.FromArgb(0x93, 0xC5, 0xFD));
            g.DrawString(domain.ToUpperInvariant(), domainFont, domainBrush, new PointF(80, 90));

            using var titleFont = new Font("Segoe UI", 42F, FontStyle.Bold);
            using var titleBrush = new SolidBrush(Color.White);
            var rect = new RectangleF(80, 170, w - 160, h - 250);
            g.DrawString(title, titleFont, titleBrush, rect);
        }

        var fileName = $"{slug}.jpg";
        var localPath = Path.Combine(outputDir, fileName);
        var jpegEncoder = GetEncoder(ImageFormat.Jpeg);
        var encParams = new EncoderParameters(1);
        encParams.Param[0] = new EncoderParameter(Encoder.Quality, 85L);
        bmp.Save(localPath, jpegEncoder, encParams);
        return new FetchedImage(localPath, fileName, w, h);
    }

    private static ImageCodecInfo GetEncoder(ImageFormat format)
    {
        return ImageCodecInfo.GetImageDecoders().First(c => c.FormatID == format.Guid);
    }
}
