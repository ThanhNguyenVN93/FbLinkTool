function decodeHtmlEntities(str) {
  if (!str) return "";
  const named = {
    "&amp;": "&",
    "&lt;": "<",
    "&gt;": ">",
    "&quot;": '"',
    "&#39;": "'",
    "&apos;": "'",
    "&nbsp;": " ",
  };
  return str
    .replace(/&#x([0-9a-fA-F]+);/g, (_, hex) => String.fromCodePoint(parseInt(hex, 16)))
    .replace(/&#(\d+);/g, (_, dec) => String.fromCodePoint(parseInt(dec, 10)))
    .replace(/&(amp|lt|gt|quot|apos|nbsp);/g, (m) => named[m] || m)
    .trim();
}

function escapeRegExp(s) {
  return s.replace(/[.*+?^${}()|[\]\\]/g, "\\$&");
}

function getMeta(html, property) {
  const prop = escapeRegExp(property);
  const patterns = [
    new RegExp(`<meta[^>]+property=["']${prop}["'][^>]+content=["']([^"']*)["']`, "i"),
    new RegExp(`<meta[^>]+name=["']${prop}["'][^>]+content=["']([^"']*)["']`, "i"),
    new RegExp(`<meta[^>]+content=["']([^"']*)["'][^>]+property=["']${prop}["']`, "i"),
    new RegExp(`<meta[^>]+content=["']([^"']*)["'][^>]+name=["']${prop}["']`, "i"),
  ];
  for (const re of patterns) {
    const m = html.match(re);
    if (m) return m[1];
  }
  return null;
}

function getTitle(html) {
  const m = html.match(/<title[^>]*>([^<]+)<\/title>/i);
  return m ? m[1] : null;
}

export function extractYouTubeId(url) {
  try {
    const uri = new URL(url);
    if (uri.protocol !== "http:" && uri.protocol !== "https:") return null;
    const host = uri.hostname.toLowerCase();
    if (host === "youtu.be" || host === "www.youtu.be") {
      const seg = uri.pathname.replace(/^\/+/, "").split("/")[0];
      return /^[a-zA-Z0-9_-]{11}$/.test(seg) ? seg : null;
    }
    if (host === "youtube.com" || host.endsWith(".youtube.com")) {
      const v = uri.searchParams.get("v");
      if (v && /^[a-zA-Z0-9_-]{11}$/.test(v)) return v;
      const m = uri.pathname.match(/^\/(?:shorts|embed)\/([a-zA-Z0-9_-]{11})(?:\/|$)/);
      if (m) return m[1];
    }
  } catch {
    return null;
  }
  return null;
}

export function normalizeFetchUrl(url) {
  try {
    const uri = new URL(url);
    const host = uri.hostname.toLowerCase();
    if (["x.com", "www.x.com", "twitter.com", "www.twitter.com"].includes(host)) {
      uri.hostname = "fxtwitter.com";
      return uri.toString();
    }
    if (["tiktok.com", "www.tiktok.com", "vm.tiktok.com"].includes(host)) {
      uri.hostname = "vxtiktok.com";
      return uri.toString();
    }
    if (["threads.net", "www.threads.net", "threads.com", "www.threads.com"].includes(host)) {
      uri.hostname = "vxthreads.net";
      return uri.toString();
    }
    if (["instagram.com", "www.instagram.com"].includes(host)) {
      uri.hostname = "ddinstagram.com";
      return uri.toString();
    }
  } catch {
    // ignore
  }
  return url;
}

/**
 * Fetches Open Graph tags from a URL.
 * Optionally falls back to reading the live DOM of a matching browser tab if fetch is blocked.
 */
export async function fetchOgTags(url, tabId = null) {
  const fetchUrl = normalizeFetchUrl(url);
  let title = "";
  let description = "";
  let imageUrl = "";

  try {
    const resp = await fetch(fetchUrl, {
      redirect: "follow",
      signal: AbortSignal.timeout(15000),
    });
    if (resp.ok) {
      const html = await resp.text();
      title = decodeHtmlEntities(getMeta(html, "og:title") ?? getTitle(html) ?? "");
      description = decodeHtmlEntities(getMeta(html, "og:description") ?? getMeta(html, "description") ?? "");
      imageUrl = decodeHtmlEntities(getMeta(html, "og:image") ?? getMeta(html, "og:image:secure_url") ?? "");
    }
  } catch {
    // Will try live tab fallback below if tabId is provided
  }

  // Fallback: extract directly from active tab DOM if fetch was blocked or empty
  if ((!title || !imageUrl) && tabId != null && chrome?.scripting) {
    try {
      const [res] = await chrome.scripting.executeScript({
        target: { tabId },
        func: () => {
          const pick = (sel) => document.querySelector(sel)?.getAttribute("content") || "";
          return {
            url: location.href,
            title: pick('meta[property="og:title"]') || document.title || "",
            description: pick('meta[property="og:description"]') || pick('meta[name="description"]') || "",
            imageUrl: pick('meta[property="og:image"]') || pick('meta[property="og:image:secure_url"]') || "",
          };
        },
      });
      if (res?.result) {
        const r = res.result;
        if (!title) title = (r.title || "").trim();
        if (!description) description = (r.description || "").trim();
        if (!imageUrl) imageUrl = (r.imageUrl || "").trim();
      }
    } catch {
      // ignore scripting errors on restricted pages
    }
  }

  if (imageUrl) {
    try {
      const abs = new URL(imageUrl, fetchUrl);
      imageUrl = abs.protocol === "http:" || abs.protocol === "https:" ? abs.toString() : "";
    } catch {
      imageUrl = "";
    }
  }

  const ytId = extractYouTubeId(url);
  if (ytId) {
    imageUrl = `https://img.youtube.com/vi/${ytId}/maxresdefault.jpg`;
  }

  return { title, description, imageUrl };
}
