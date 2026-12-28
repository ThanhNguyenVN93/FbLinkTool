const SAFE_SLUG_RE = /^[a-zA-Z0-9_-]+$/;
const SAFE_FILENAME_RE = /^[a-zA-Z0-9_.-]+$/;

/**
 * Strips all whitespace from a raw URL string and validates that it is an
 * http:// or https:// URL with a valid host (localhost or domain with TLD).
 */
export function cleanAndValidateUrl(raw) {
  const cleanUrl = (raw || "").replace(/\s+/g, "");
  if (!cleanUrl) {
    return { ok: false, cleanUrl: "", error: "URL trống / URL is empty." };
  }

  let uri;
  try {
    uri = new URL(cleanUrl);
  } catch {
    return { ok: false, cleanUrl, error: "URL không hợp lệ (cần http:// hoặc https://)." };
  }

  if (uri.protocol !== "http:" && uri.protocol !== "https:") {
    return { ok: false, cleanUrl, error: "URL không hợp lệ (cần http:// hoặc https://)." };
  }

  const host = uri.hostname || "";
  const isLocal = host.toLowerCase() === "localhost";
  if (!isLocal && (!host.includes(".") || host.startsWith(".") || host.endsWith(".") || host.includes(".."))) {
    return { ok: false, cleanUrl, error: "URL không hợp lệ (tên miền thiếu phần mở rộng, ví dụ .com)." };
  }

  return { ok: true, cleanUrl: uri.toString(), error: "" };
}

/**
 * Performs an HTTP HEAD (with GET fallback on 405) reachability check with 4s timeout.
 * Rejects 404/410 and unreachable hosts; treats other statuses (401/403/etc.) as alive.
 */
export async function checkAlive(url) {
  try {
    let resp = await fetch(url, {
      method: "HEAD",
      redirect: "follow",
      signal: AbortSignal.timeout(4000),
    });
    if (resp.status === 405) {
      resp = await fetch(url, {
        method: "GET",
        redirect: "follow",
        signal: AbortSignal.timeout(4000),
      });
    }
    if (resp.status === 404 || resp.status === 410) {
      return { isAlive: false, error: `Link không tồn tại (HTTP ${resp.status}).` };
    }
    return { isAlive: true, error: null };
  } catch (err) {
    if (err && err.name === "TimeoutError") {
      return { isAlive: false, error: "Trang web không phản hồi (timeout)." };
    }
    return { isAlive: false, error: "Trang web không phản hồi hoặc không thể kết nối." };
  }
}

export function isValidSlug(slug) {
  return Boolean(slug) && SAFE_SLUG_RE.test(slug);
}

export function isSafeFileName(name) {
  return Boolean(name) && name !== "." && !name.includes("..") && SAFE_FILENAME_RE.test(name);
}

export function isSafeHttpUrl(url) {
  try {
    const u = new URL(url);
    return u.protocol === "http:" || u.protocol === "https:";
  } catch {
    return false;
  }
}

export function generateRandomSlug(length = 6) {
  const chars = "abcdefghijklmnopqrstuvwxyz0123456789";
  const bytes = new Uint8Array(length);
  crypto.getRandomValues(bytes);
  let out = "";
  for (let i = 0; i < length; i++) {
    out += chars[bytes[i] % chars.length];
  }
  return out;
}

export function detectTag(url) {
  try {
    const host = new URL(url).hostname.toLowerCase();
    if (host.includes("youtube.com") || host.includes("youtu.be")) return "YouTube";
    if (host.includes("facebook.com") || host.includes("fb.com") || host.includes("fb.watch")) return "Facebook";
    if (host.includes("tiktok.com")) return "TikTok";
    if (host.includes("x.com") || host.includes("twitter.com")) return "X/Twitter";
    if (host.includes("instagram.com")) return "Instagram";
    if (host.includes("threads.net") || host.includes("threads.com")) return "Threads";
    if (host.includes("shopee.") || host.includes("lazada.")) return "Shop";
    if (host.includes("github.com")) return "GitHub";
    return "Web";
  } catch {
    return "Web";
  }
}
