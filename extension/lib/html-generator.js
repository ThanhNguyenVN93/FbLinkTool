import { isSafeHttpUrl, isSafeFileName } from "./url-sanitizer.js";

function escapeHtml(s) {
  return String(s ?? "")
    .replace(/&/g, "&amp;")
    .replace(/</g, "&lt;")
    .replace(/>/g, "&gt;")
    .replace(/"/g, "&quot;")
    .replace(/'/g, "&#39;");
}

/**
 * Generates static HTML with Open Graph tags for Facebook crawler + JS redirect for real users.
 */
export function buildLandingHtml({
  entry,
  imageFileName = "",
  imageWidth = 0,
  imageHeight = 0,
  redirectDelaySeconds = 1,
  expiresAt = null,
  analyticsId = "",
}) {
  if (!isSafeHttpUrl(entry.targetUrl)) {
    throw new Error("TargetUrl must be an http:// or https:// URL.");
  }
  if (entry.publicLink && !isSafeHttpUrl(entry.publicLink)) {
    throw new Error("PublicLink must be an http:// or https:// URL.");
  }
  const hasImage = Boolean(imageFileName && imageFileName.trim());
  if (hasImage && !isSafeFileName(imageFileName)) {
    throw new Error("Image filename contains unsafe characters.");
  }

  const delayMs = Math.max(0, Number(redirectDelaySeconds) || 0) * 1000;
  const imageUrl =
    hasImage && entry.publicLink
      ? `${entry.publicLink.replace(/\/+$/, "")}/${encodeURIComponent(imageFileName)}`
      : null;

  const lines = [
    "<!DOCTYPE html>",
    '<html lang="vi">',
    "<head>",
    '<meta charset="UTF-8">',
    `<title>${escapeHtml(entry.title)}</title>`,
    "",
    "<!-- Open Graph: Facebook crawler preview -->",
    '<meta property="og:type" content="website">',
  ];

  if (entry.publicLink) {
    lines.push(`<meta property="og:url" content="${escapeHtml(entry.publicLink)}">`);
  }
  lines.push(`<meta property="og:title" content="${escapeHtml(entry.title)}">`);
  lines.push(`<meta property="og:description" content="${escapeHtml(entry.description)}">`);

  if (imageUrl) {
    lines.push(`<meta property="og:image" content="${escapeHtml(imageUrl)}">`);
    lines.push(`<meta property="og:image:secure_url" content="${escapeHtml(imageUrl)}">`);
    if (imageWidth > 0 && imageHeight > 0) {
      lines.push(`<meta property="og:image:width" content="${imageWidth}">`);
      lines.push(`<meta property="og:image:height" content="${imageHeight}">`);
    }
    lines.push('<meta name="twitter:card" content="summary_large_image">');
    lines.push(`<meta name="twitter:image" content="${escapeHtml(imageUrl)}">`);
  }

  lines.push(`<meta name="twitter:title" content="${escapeHtml(entry.title)}">`);
  lines.push(`<meta name="twitter:description" content="${escapeHtml(entry.description)}">`);
  lines.push('<meta name="robots" content="noindex, follow">');

  if (analyticsId && analyticsId.trim()) {
    const gaId = escapeHtml(analyticsId.trim());
    lines.push(`<script async src="https://www.googletagmanager.com/gtag/js?id=${gaId}"></script>`);
    lines.push(
      `<script>window.dataLayer=window.dataLayer||[];function gtag(){dataLayer.push(arguments);}gtag('js',new Date());gtag('config','${gaId}');</script>`
    );
  }

  lines.push(
    '<meta name="viewport" content="width=device-width, initial-scale=1">',
    "<style>",
    "body{font-family:system-ui,-apple-system,Segoe UI,Roboto,sans-serif;background:#111;color:#eee;display:flex;align-items:center;justify-content:center;min-height:100vh;margin:0;padding:24px;text-align:center}",
    ".card{max-width:480px}",
    "img{max-width:100%;border-radius:12px;margin-bottom:16px}",
    "a.btn{display:inline-block;margin-top:16px;padding:10px 20px;background:#1877f2;color:#fff;text-decoration:none;border-radius:8px}",
    "</style>",
    "</head>",
    "<body>",
    '  <div class="card">'
  );

  if (imageUrl) {
    lines.push(`    <img src="${escapeHtml(imageUrl)}" alt="">`);
  }
  lines.push(
    `    <h1>${escapeHtml(entry.title)}</h1>`,
    `    <p>${escapeHtml(entry.description)}</p>`,
    `    <a class="btn" href="${escapeHtml(entry.targetUrl)}">Xem ngay</a>`,
    "  </div>",
    "",
    `  <noscript><meta http-equiv="refresh" content="0;url=${escapeHtml(entry.targetUrl)}"></noscript>`,
    "  <script>"
  );

  const jsTarget = JSON.stringify(entry.targetUrl);
  if (expiresAt) {
    const expMs = new Date(expiresAt).getTime();
    if (!Number.isNaN(expMs)) {
      lines.push(`    if (Date.now() > ${expMs}) {`);
      lines.push("      document.querySelector('.card').innerHTML = '<h1>Link đã hết hạn</h1><p>Liên kết này không còn hoạt động.</p>';");
      lines.push("    } else {");
      lines.push("      setTimeout(function () {");
      lines.push(`        window.location.replace(${jsTarget});`);
      lines.push(`      }, ${delayMs});`);
      lines.push("    }");
    } else {
      lines.push("    setTimeout(function () {");
      lines.push(`      window.location.replace(${jsTarget});`);
      lines.push(`    }, ${delayMs});`);
    }
  } else {
    lines.push("    setTimeout(function () {");
    lines.push(`      window.location.replace(${jsTarget});`);
    lines.push(`    }, ${delayMs});`);
  }

  lines.push("  </script>", "</body>", "</html>");
  return lines.join("\n");
}

/**
 * Generates a lightweight redirect-only HTML page without Open Graph scraping.
 */
export function buildMinimalRedirectHtml(targetUrl) {
  if (!isSafeHttpUrl(targetUrl)) {
    throw new Error("TargetUrl must be an http:// or https:// URL.");
  }
  const safeUrl = escapeHtml(targetUrl);
  const jsUrl = JSON.stringify(targetUrl);
  return [
    "<!DOCTYPE html>",
    '<html lang="vi">',
    "<head>",
    '<meta charset="UTF-8">',
    `<meta http-equiv="refresh" content="0; url=${safeUrl}">`,
    `<script>window.location.replace(${jsUrl});</script>`,
    "<title>Redirecting...</title>",
    "</head>",
    `<body>Redirecting to <a href="${safeUrl}">${safeUrl}</a>...</body>`,
    "</html>",
  ].join("\n");
}

/**
 * Generates a Link-in-Bio HTML page from recent links.
 */
export function buildBioHtml(title, links) {
  const items = links
    .map((l) => `<a class="item" href="${escapeHtml(l.publicLink)}">${escapeHtml(l.title || l.slug)}</a>`)
    .join("\n");

  return [
    '<!DOCTYPE html><html lang="vi"><head><meta charset="UTF-8">',
    `<title>${escapeHtml(title)}</title>`,
    '<meta name="viewport" content="width=device-width, initial-scale=1">',
    "<style>body{font-family:system-ui,sans-serif;background:#0f172a;color:#f1f5f9;display:flex;justify-content:center;padding:40px 16px;margin:0}.wrap{width:100%;max-width:460px;text-align:center}h1{font-size:22px;margin-bottom:24px}a.item{display:block;padding:14px 18px;margin-bottom:12px;background:#1e293b;color:#f8fafc;text-decoration:none;border-radius:12px;border:1px solid #334155;font-weight:600;transition:background .15s}a.item:hover{background:#2563eb}</style>",
    '</head><body><div class="wrap">',
    `<h1>${escapeHtml(title)}</h1>`,
    items,
    "</div></body></html>",
  ].join("\n");
}
