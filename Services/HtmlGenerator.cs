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
        int redirectDelaySeconds = 1)
    {
        string E(string s) => WebUtility.HtmlEncode(s ?? "");

        var sb = new StringBuilder();
        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"vi\">");
        sb.AppendLine("<head>");
        sb.AppendLine("<meta charset=\"UTF-8\">");
        sb.AppendLine($"<title>{E(entry.Title)}</title>");
        sb.AppendLine();
        sb.AppendLine("<!-- Open Graph: phan Facebook crawler doc de hien preview -->");
        sb.AppendLine("<meta property=\"og:type\" content=\"website\">");
        sb.AppendLine($"<meta property=\"og:url\" content=\"{E(entry.PublicLink)}\">");
        sb.AppendLine($"<meta property=\"og:title\" content=\"{E(entry.Title)}\">");
        sb.AppendLine($"<meta property=\"og:description\" content=\"{E(entry.Description)}\">");

        if (!string.IsNullOrWhiteSpace(imageFileName))
        {
            var imageUrl = entry.PublicLink.TrimEnd('/') + "/" + imageFileName;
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
        if (!string.IsNullOrWhiteSpace(imageFileName))
        {
            var imgUrl = entry.PublicLink.TrimEnd('/') + "/" + imageFileName;
            sb.AppendLine($"    <img src=\"{E(imgUrl)}\" alt=\"\">");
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
        sb.AppendLine("    setTimeout(function () {");
        sb.AppendLine($"      window.location.replace({System.Text.Json.JsonSerializer.Serialize(entry.TargetUrl)});");
        sb.AppendLine($"    }}, {redirectDelaySeconds * 1000});");
        sb.AppendLine("  </script>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");

        return sb.ToString();
    }
}
