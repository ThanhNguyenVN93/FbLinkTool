function buildApiUrl(settings, relativePath) {
  const basePath = (settings.basePath || "").replace(/^\/+|\/+$/g, "");
  const rel = (relativePath || "").replace(/^\/+|\/+$/g, "");
  const fullPath = basePath ? `${basePath}/${rel}` : rel;
  return `https://api.github.com/repos/${settings.owner.trim()}/${settings.repo.trim()}/contents/${fullPath}`;
}

function authHeaders(token) {
  return {
    Authorization: `Bearer ${token.trim()}`,
    Accept: "application/vnd.github+json",
    "Content-Type": "application/json",
  };
}

async function getFileSha(settings, apiUrl) {
  try {
    const resp = await fetch(apiUrl, { headers: authHeaders(settings.token) });
    if (!resp.ok) return null;
    const data = await resp.json();
    return data.sha || null;
  } catch {
    return null;
  }
}

export async function uploadFileBase64(settings, relativePath, base64Content) {
  const apiUrl = buildApiUrl(settings, relativePath);
  const sha = await getFileSha(settings, apiUrl);

  const payload = {
    message: `Update ${relativePath}`,
    content: base64Content,
  };
  if (sha) payload.sha = sha;

  const resp = await fetch(apiUrl, {
    method: "PUT",
    headers: authHeaders(settings.token),
    body: JSON.stringify(payload),
  });

  if (!resp.ok) {
    const body = await resp.text();
    throw new Error(`GitHub API ${resp.status}: ${body}`);
  }
}

export async function deleteDirectoryBestEffort(settings, slug, fileNames) {
  for (const name of fileNames) {
    const relativePath = `${slug}/${name}`;
    const apiUrl = buildApiUrl(settings, relativePath);
    const sha = await getFileSha(settings, apiUrl);
    if (!sha) continue;

    try {
      await fetch(apiUrl, {
        method: "DELETE",
        headers: authHeaders(settings.token),
        body: JSON.stringify({
          message: `Delete ${relativePath}`,
          sha,
        }),
      });
    } catch {
      // best effort
    }
  }
}

export async function testConnection(settings) {
  const url = `https://api.github.com/repos/${settings.owner.trim()}/${settings.repo.trim()}`;
  const resp = await fetch(url, {
    method: "GET",
    headers: authHeaders(settings.token),
  });
  return resp.ok;
}

/**
 * Polls the public GitHub Pages URL until it returns HTTP 200 (or times out after maxWaitMs).
 */
export async function waitUntilLive(publicLink, onProgress = null, maxWaitMs = 90000) {
  const start = Date.now();
  let attempt = 0;
  while (Date.now() - start < maxWaitMs) {
    attempt++;
    try {
      const resp = await fetch(`${publicLink}?_t=${Date.now()}`, {
        method: "HEAD",
        cache: "no-store",
        signal: AbortSignal.timeout(5000),
      });
      if (resp.ok) return true;
    } catch {
      // keep polling
    }
    if (onProgress) onProgress(attempt);
    await new Promise((r) => setTimeout(r, 4000));
  }
  return false;
}

/**
 * Calls Facebook Graph API to force re-scraping OG tags for the given URL.
 */
export async function scrapeFacebook(publicLink, fbAppToken) {
  if (!publicLink || !fbAppToken || !fbAppToken.trim()) return false;
  try {
    const endpoint = `https://graph.facebook.com/?id=${encodeURIComponent(publicLink)}&scrape=true&access_token=${encodeURIComponent(fbAppToken.trim())}`;
    const resp = await fetch(endpoint, { method: "POST" });
    return resp.ok;
  } catch {
    return false;
  }
}
