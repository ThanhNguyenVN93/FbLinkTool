import { getHistory, saveHistory, saveSettings, normalizeEntry } from "./storage.js";
import { isSafeHttpUrl, isSafeFileName, isValidSlug } from "./url-sanitizer.js";

const LOCAL_SYNC_URL = "http://127.0.0.1:17890/links/sync";
const DELETED_SLUGS_KEY = "fblinktool_deleted_slugs";
const GIST_FILENAME = "fblinktool-history.json";
const GIST_DESC = "FbLinkTool History Sync";

export async function getDeletedSlugs() {
  const data = await chrome.storage.local.get(DELETED_SLUGS_KEY);
  return Array.isArray(data[DELETED_SLUGS_KEY]) ? data[DELETED_SLUGS_KEY] : [];
}

export async function recordDeletedSlug(slug) {
  if (!slug) return;
  const list = await getDeletedSlugs();
  if (!list.some((s) => s.toLowerCase() === slug.toLowerCase())) {
    list.push(slug);
    await chrome.storage.local.set({ [DELETED_SLUGS_KEY]: list });
  }
}

export async function clearDeletedSlugs() {
  await chrome.storage.local.set({ [DELETED_SLUGS_KEY]: [] });
}

export function mergeEntries(localList, remoteList, deletedSlugs = []) {
  const deletedSet = new Set(deletedSlugs.map((s) => String(s).toLowerCase()));
  const map = new Map();

  for (const raw of [...localList, ...remoteList]) {
    if (!raw || typeof raw !== "object") continue;
    const item = normalizeEntry(raw);
    if (!isValidSlug(item.slug) || deletedSet.has(item.slug.toLowerCase())) continue;
    if (!isSafeHttpUrl(item.targetUrl) || !isSafeHttpUrl(item.publicLink)) continue;
    if (item.imageUrl && !isSafeFileName(item.imageUrl)) item.imageUrl = "";

    const key = item.slug.toLowerCase();
    const existing = map.get(key);
    if (!existing) {
      map.set(key, item);
    } else {
      const tNew = new Date(item.created || 0).getTime();
      const tOld = new Date(existing.created || 0).getTime();
      if (tNew > tOld) map.set(key, item);
    }
  }

  return Array.from(map.values()).sort(
    (a, b) => new Date(b.created || 0).getTime() - new Date(a.created || 0).getTime()
  );
}

async function tryLocalAppSync(localEntries, deletedSlugs) {
  const resp = await fetch(LOCAL_SYNC_URL, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ entries: localEntries, deletedSlugs }),
    signal: AbortSignal.timeout(1200),
  });
  if (!resp.ok) throw new Error(`Local sync HTTP ${resp.status}`);
  const data = await resp.json();
  const entries = Array.isArray(data.entries) ? data.entries.map(normalizeEntry) : localEntries;
  return entries;
}

function gistHeaders(token) {
  return {
    Authorization: `Bearer ${token.trim()}`,
    Accept: "application/vnd.github+json",
    "Content-Type": "application/json",
  };
}

async function findOrCreateGist(token, existingGistId) {
  if (existingGistId && existingGistId.trim()) {
    const resp = await fetch(`https://api.github.com/gists/${existingGistId.trim()}`, {
      headers: gistHeaders(token),
      signal: AbortSignal.timeout(5000),
    });
    if (resp.ok) return await resp.json();
  }

  const listResp = await fetch("https://api.github.com/gists?per_page=30", {
    headers: gistHeaders(token),
    signal: AbortSignal.timeout(5000),
  });
  if (listResp.ok) {
    const gists = await listResp.json();
    const found = gists.find((g) => g.description === GIST_DESC && g.files?.[GIST_FILENAME]);
    if (found) {
      const detailResp = await fetch(`https://api.github.com/gists/${found.id}`, {
        headers: gistHeaders(token),
        signal: AbortSignal.timeout(5000),
      });
      if (detailResp.ok) return await detailResp.json();
    }
  }

  const createResp = await fetch("https://api.github.com/gists", {
    method: "POST",
    headers: gistHeaders(token),
    body: JSON.stringify({
      description: GIST_DESC,
      public: false,
      files: { [GIST_FILENAME]: { content: "[]" } },
    }),
    signal: AbortSignal.timeout(5000),
  });
  if (!createResp.ok) {
    throw new Error(`Gist create HTTP ${createResp.status}`);
  }
  return await createResp.json();
}

async function tryGistSync(settings, localEntries, deletedSlugs) {
  const token = settings?.github?.token;
  if (!token || !token.trim()) throw new Error("No GitHub token");

  const gist = await findOrCreateGist(token, settings.gistId);
  let remoteEntries = [];
  const fileContent = gist.files?.[GIST_FILENAME]?.content;
  if (fileContent) {
    try {
      const parsed = JSON.parse(fileContent);
      if (Array.isArray(parsed)) remoteEntries = parsed;
    } catch {
      remoteEntries = [];
    }
  }

  const merged = mergeEntries(localEntries, remoteEntries, deletedSlugs);
  const patchResp = await fetch(`https://api.github.com/gists/${gist.id}`, {
    method: "PATCH",
    headers: gistHeaders(token),
    body: JSON.stringify({
      files: {
        [GIST_FILENAME]: { content: JSON.stringify(merged, null, 2) },
      },
    }),
    signal: AbortSignal.timeout(6000),
  });
  if (!patchResp.ok) throw new Error(`Gist patch HTTP ${patchResp.status}`);

  if (gist.id !== settings.gistId) {
    await saveSettings({ ...settings, gistId: gist.id });
  }

  return { entries: merged, gistId: gist.id };
}

/**
 * 2-way sync with automatic fallback:
 * 1. Primary: Local Windows FbLinkTool app (127.0.0.1:17890) -> direct %AppData%\FbLinkTool\links.json
 * 2. Fallback: GitHub Secret Gist (cloud sync when desktop app is closed or on another PC)
 * 3. Offline: Keeps browser storage intact
 */
export async function syncHistoryWithFallback(settings) {
  const localEntries = await getHistory();
  const deletedSlugs = await getDeletedSlugs();

  // 1. Try Local Desktop App
  try {
    const merged = await tryLocalAppSync(localEntries, deletedSlugs);
    await saveHistory(merged);
    await clearDeletedSlugs();
    return { mode: "local", entries: merged };
  } catch {
    // Desktop app not running -> fallback to GitHub Secret Gist
  }

  // 2. Try GitHub Secret Gist
  try {
    const { entries: merged, gistId } = await tryGistSync(settings, localEntries, deletedSlugs);
    await saveHistory(merged);
    await clearDeletedSlugs();
    return { mode: "gist", entries: merged, gistId };
  } catch {
    // Offline or token lacks gist scope
  }

  // 3. Offline fallback
  return { mode: "offline", entries: localEntries };
}
