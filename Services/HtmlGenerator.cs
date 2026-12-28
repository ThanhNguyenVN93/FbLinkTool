using System.Globalization;
using System.Net;
using System.Text;
using FbLinkTool.Models;

namespace FbLinkTool.Services;

public static class HtmlGenerator
{
    /// <summary>
    /// Sinh trang landing TINH (khong can PHP/server-side gi ca) chua du
    /// Open Graph tags de Facebook crawler doc dung anh/tieu de, roi tu
    /// chuyen huong nguoi dung that sang URL goc bang JavaScript.
    /// </summary>
    public static string BuildLandingHtml(
        LinkEntry entry,
        string imageFileName,
        int imageWidth,
        int imageHeight,
        int redirectDelaySeconds = 1,
        DateTime? expiresAt = null,
        string? analyticsId = null)
    {
        if (!LinkStore.IsSafeHttpUrl(entry.TargetUrl))
            throw new ArgumentException("TargetUrl must be an http:// or https:// URL.", nameof(entry));

        if (!string.IsNullOrWhiteSpace(entry.PublicLink) && !LinkStore.IsSafeHttpUrl(entry.PublicLink))
            throw new ArgumentException("PublicLink must be an http:// or https:// URL.", nameof(entry));

        bool hasImage = !string.IsNullOrWhiteSpace(imageFileName);
        if (hasImage && !LinkStore.IsSafeFileName(imageFileName))
            throw new ArgumentException("Image filename contains unsafe characters.", nameof(imageFileName));

        string E(string s) => WebUtility.HtmlEncode(s ?? "");
        long delayMs = Math.Max(0, (long)redirectDelaySeconds) * 1000L;

        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"vi\">");
        sb.AppendLine("<head>");
        sb.AppendLine("<meta charset=\"UTF-8\">");
        sb.AppendLine($"<title>{E(entry.Title)}</title>");
        sb.AppendLine();
        sb.AppendLine("<!-- Open Graph: phan Facebook crawler doc de hien preview -->");
        sb.AppendLine("<meta property=\"og:type\" content=\"website\">");
        if (!string.IsNullOrWhiteSpace(entry.PublicLink))
            sb.AppendLine($"<meta property=\"og:url\" content=\"{E(entry.PublicLink)}\">");
        sb.AppendLine($"<meta property=\"og:title\" content=\"{E(entry.Title)}\">");
        sb.AppendLine($"<meta property=\"og:description\" content=\"{E(entry.Description)}\">");

        string? imageUrl = hasImage && !string.IsNullOrWhiteSpace(entry.PublicLink)
            ? entry.PublicLink.TrimEnd('/') + "/" + Uri.EscapeDataString(imageFileName)
            : null;

        if (imageUrl != null)
        {
            sb.AppendLine($"<meta property=\"og:image\" content=\"{E(imageUrl)}\">");
            sb.AppendLine($"<meta property=\"og:image:secure_url\" content=\"{E(imageUrl)}\">");
            if (imageWidth > 0 && imageHeight > 0)
            {
                sb.AppendLine($"<meta property=\"og:image:width\" content=\"{imageWidth}\">");
                sb.AppendLine($"<meta property=\"og:image:height\" content=\"{imageHeight}\">");
            }
            sb.AppendLine("<meta name=\"twitter:card\" content=\"summary_large_image\">");
            sb.AppendLine($"<meta name=\"twitter:image\" content=\"{E(imageUrl)}\">");
        }

        sb.AppendLine($"<meta name=\"twitter:title\" content=\"{E(entry.Title)}\">");
        sb.AppendLine($"<meta name=\"twitter:description\" content=\"{E(entry.Description)}\">");
        sb.AppendLine("<meta name=\"robots\" content=\"noindex, follow\">");
        if (!string.IsNullOrWhiteSpace(analyticsId))
        {
            var gaId = E(analyticsId.Trim());
            sb.AppendLine($"<script async src=\"https://www.googletagmanager.com/gtag/js?id={gaId}\"></script>");
            sb.AppendLine($"<script>window.dataLayer=window.dataLayer||[];function gtag(){{dataLayer.push(arguments);}}gtag('js',new Date());gtag('config','{gaId}');</script>");
        }
        sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        sb.AppendLine("<style>");
        sb.AppendLine("body{font-family:system-ui,-apple-system,Segoe UI,Roboto,sans-serif;background:#111;color:#eee;display:flex;align-items:center;justify-content:center;min-height:100vh;margin:0;padding:24px;text-align:center}");
        sb.AppendLine(".card{max-width:480px}");
        sb.AppendLine("img{max-width:100%;border-radius:12px;margin-bottom:16px}");
        sb.AppendLine("a.btn{display:inline-block;margin-top:16px;padding:10px 20px;background:#1877f2;color:#fff;text-decoration:none;border-radius:8px}");
        sb.AppendLine("</style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine("  <div class=\"card\">");
        if (imageUrl != null)
        {
            sb.AppendLine($"    <img src=\"{E(imageUrl)}\" alt=\"\">");
        }
        sb.AppendLine($"    <h1>{E(entry.Title)}</h1>");
        sb.AppendLine($"    <p>{E(entry.Description)}</p>");
        sb.AppendLine($"    <a class=\"btn\" href=\"{E(entry.TargetUrl)}\">Xem ngay</a>");
        sb.AppendLine("  </div>");
        sb.AppendLine();
        sb.AppendLine($"  <noscript><meta http-equiv=\"refresh\" content=\"0;url={E(entry.TargetUrl)}\"></noscript>");
        sb.AppendLine("  <script>");
        sb.AppendLine("    // Nguoi dung that (co JS) duoc tu dong chuyen trang sau mot khoang ngan.");
        sb.AppendLine("    // Bot cua Facebook/Twitter/... khong chay JS nen chi doc duoc the OG o tren.");
        if (expiresAt.HasValue)
        {
            var utcExp = expiresAt.Value.Kind == DateTimeKind.Unspecified
                ? DateTime.SpecifyKind(expiresAt.Value, DateTimeKind.Local).ToUniversalTime()
                : expiresAt.Value.ToUniversalTime();
            var expMs = new DateTimeOffset(utcExp).ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
            sb.AppendLine($"    if (Date.now() > {expMs}) {{");
            sb.AppendLine("      document.querySelector('.card').innerHTML = '<h1>Link đã hết hạn</h1><p>Liên kết này không còn hoạt động.</p>';");
            sb.AppendLine("    } else {");
            sb.AppendLine("      setTimeout(function () {");
            sb.AppendLine($"        window.location.replace({System.Text.Json.JsonSerializer.Serialize(entry.TargetUrl)});");
            sb.AppendLine($"      }}, {delayMs.ToString(CultureInfo.InvariantCulture)});");
            sb.AppendLine("    }");
        }
        else
        {
            sb.AppendLine("    setTimeout(function () {");
            sb.AppendLine($"      window.location.replace({System.Text.Json.JsonSerializer.Serialize(entry.TargetUrl)});");
            sb.AppendLine($"    }}, {delayMs.ToString(CultureInfo.InvariantCulture)});");
        }
        sb.AppendLine("  </script>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");

        return sb.ToString();
    }

    /// <summary>
    /// Generates a lightweight redirect-only HTML page without Open Graph scraping or thumbnail images.
    /// </summary>
    public static string BuildMinimalRedirectHtml(string targetUrl)
    {
        if (!LinkStore.IsSafeHttpUrl(targetUrl))
            throw new ArgumentException("TargetUrl must be an http:// or https:// URL.", nameof(targetUrl));

        var safeUrl = WebUtility.HtmlEncode(targetUrl);
        var jsUrl = System.Text.Json.JsonSerializer.Serialize(targetUrl);

        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"vi\">");
        sb.AppendLine("<head>");
        sb.AppendLine("<meta charset=\"UTF-8\">");
        sb.AppendLine($"<meta http-equiv=\"refresh\" content=\"0; url={safeUrl}\">");
        sb.AppendLine($"<script>window.location.replace({jsUrl});</script>");
        sb.AppendLine("<title>Redirecting...</title>");
        sb.AppendLine("</head>");
        sb.AppendLine($"<body>Redirecting to <a href=\"{safeUrl}\">{safeUrl}</a>...</body>");
        sb.AppendLine("</html>");
        return sb.ToString();
    }

    public static string BuildBioHtml(string title, IEnumerable<LinkEntry> links)
    {
        string E(string s) => WebUtility.HtmlEncode(s ?? "");
        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html><html lang=\"vi\"><head><meta charset=\"UTF-8\">");
        sb.AppendLine($"<title>{E(title)}</title>");
        sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
        sb.AppendLine("<style>body{font-family:system-ui,sans-serif;background:#0f172a;color:#f1f5f9;display:flex;justify-content:center;padding:40px 16px;margin:0}.wrap{width:100%;max-width:460px;text-align:center}h1{font-size:22px;margin-bottom:24px}a.item{display:block;padding:14px 18px;margin-bottom:12px;background:#1e293b;color:#f8fafc;text-decoration:none;border-radius:12px;border:1px solid #334155;font-weight:600;transition:background .15s}a.item:hover{background:#2563eb}</style>");
        sb.AppendLine("</head><body><div class=\"wrap\">");
        sb.AppendLine($"<h1>{E(title)}</h1>");
        foreach (var l in links)
            sb.AppendLine($"<a class=\"item\" href=\"{E(l.PublicLink)}\">{E(string.IsNullOrWhiteSpace(l.Title) ? l.Slug : l.Title)}</a>");
        sb.AppendLine("</div></body></html>");
        return sb.ToString();
    }
}
