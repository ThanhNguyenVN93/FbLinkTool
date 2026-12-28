import { isSafeFileName, isSafeHttpUrl, isValidSlug } from "./url-sanitizer.js";

const SETTINGS_KEY = "fblinktool_settings";
const HISTORY_KEY = "fblinktool_history";

export const DEFAULT_SETTINGS = {
  baseUrl: "",
  github: {
    owner: "",
    repo: "",
    token: "",
    basePath: "go",
  },
  fbAppToken: "",
  analyticsId: "",
  gistId: "",
  redirectDelaySeconds: 1,
  quickRedirect: false,
  isDarkMode: false,
  language: "vi",
};

export async function getSettings() {
  const data = await chrome.storage.local.get(SETTINGS_KEY);
  const saved = data[SETTINGS_KEY] || {};
  return {
    ...DEFAULT_SETTINGS,
    ...saved,
    github: {
      ...DEFAULT_SETTINGS.github,
      ...(saved.github || {}),
    },
  };
}

export async function saveSettings(settings) {
  await chrome.storage.local.set({ [SETTINGS_KEY]: settings });
}

export function hasValidUploadConfig(settings) {
  return Boolean(
    settings?.baseUrl?.trim() &&
      settings?.github?.owner?.trim() &&
      settings?.github?.repo?.trim() &&
      settings?.github?.token?.trim()
  );
}

export async function getHistory() {
  const data = await chrome.storage.local.get(HISTORY_KEY);
  const list = Array.isArray(data[HISTORY_KEY]) ? data[HISTORY_KEY] : [];
  return list.map(normalizeEntry);
}

export async function saveHistory(entries) {
  await chrome.storage.local.set({ [HISTORY_KEY]: entries });
}

export async function addHistoryEntry(entry) {
  const entries = await getHistory();
  entries.unshift(normalizeEntry(entry));
  await saveHistory(entries);
  return entries;
}

export async function updateHistoryEntry(entry) {
  const entries = await getHistory();
  const norm = normalizeEntry(entry);
  const idx = entries.findIndex((e) => e.slug.toLowerCase() === norm.slug.toLowerCase());
  if (idx >= 0) {
    entries[idx] = norm;
  } else {
    entries.unshift(norm);
  }
  await saveHistory(entries);
  return entries;
}

export async function removeHistoryEntry(slug) {
  const entries = await getHistory();
  const next = entries.filter((e) => e.slug.toLowerCase() !== slug.toLowerCase());
  await saveHistory(next);
  return next;
}

export async function slugExists(slug) {
  const entries = await getHistory();
  return entries.some((e) => e.slug.toLowerCase() === slug.toLowerCase());
}

/**
 * Imports JSON exported from either this extension or the desktop FbLinkTool (links.json).
 */
export async function importHistoryJson(jsonText) {
  const parsed = JSON.parse(jsonText);
  if (!Array.isArray(parsed)) throw new Error("Invalid JSON format (expected array).");

  const existing = await getHistory();
  const seen = new Set(existing.map((e) => e.slug.toLowerCase()));
  let added = 0;

  for (const raw of parsed) {
    if (!raw || typeof raw !== "object") continue;
    const item = normalizeEntry(raw);
    if (!isValidSlug(item.slug) || seen.has(item.slug.toLowerCase())) continue;
    if (!isSafeHttpUrl(item.targetUrl) || !isSafeHttpUrl(item.publicLink)) continue;
    if (item.imageUrl && !isSafeFileName(item.imageUrl)) item.imageUrl = "";

    existing.push(item);
    seen.add(item.slug.toLowerCase());
    added++;
  }

  if (added > 0) await saveHistory(existing);
  return added;
}

export function normalizeEntry(raw) {
  return {
    slug: String(raw.slug ?? raw.Slug ?? "").trim(),
    targetUrl: String(raw.targetUrl ?? raw.TargetUrl ?? ""),
    title: String(raw.title ?? raw.Title ?? ""),
    description: String(raw.description ?? raw.Description ?? ""),
    imageUrl: String(raw.imageUrl ?? raw.ImageUrl ?? ""),
    publicLink: String(raw.publicLink ?? raw.PublicLink ?? ""),
    tag: String(raw.tag ?? raw.Tag ?? "Web"),
    expiresAt: raw.expiresAt ?? raw.ExpiresAt ?? null,
    created: raw.created ?? raw.Created ?? new Date().toISOString(),
  };
}
