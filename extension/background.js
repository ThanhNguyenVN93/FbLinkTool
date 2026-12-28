import { cleanAndValidateUrl, checkAlive, detectTag, generateRandomSlug } from "./lib/url-sanitizer.js";
import { fetchOgTags } from "./lib/og-fetcher.js";
import { fetchAndProcessImage, generateFallbackOgImage, utf8ToBase64 } from "./lib/image-processor.js";
import { buildLandingHtml, buildMinimalRedirectHtml } from "./lib/html-generator.js";
import { uploadFileBase64, waitUntilLive, scrapeFacebook } from "./lib/github-uploader.js";
import { getSettings, hasValidUploadConfig, addHistoryEntry, slugExists } from "./lib/storage.js";
import { syncHistoryWithFallback } from "./lib/sync.js";

const MENU_QUICK = "fblinktool_quick_redirect";
const MENU_FULL = "fblinktool_full_og";

function setupContextMenus() {
  chrome.contextMenus.removeAll(() => {
    chrome.contextMenus.create({
      id: MENU_QUICK,
      title: "FB Link Tool: Tạo link nhanh (Quick Redirect)",
      contexts: ["page", "link"],
    });
    chrome.contextMenus.create({
      id: MENU_FULL,
      title: "FB Link Tool: Tạo link kèm OG & Thumbnail",
      contexts: ["page", "link"],
    });
  });
}

chrome.runtime.onInstalled.addListener(setupContextMenus);
chrome.runtime.onStartup.addListener(setupContextMenus);

function notify(title, message) {
  chrome.notifications.create({
    type: "basic",
    iconUrl: "icons/icon128.png",
    title,
    message,
  });
}

async function copyToTabClipboard(tabId, text) {
  if (tabId == null) return false;
  try {
    await chrome.scripting.executeScript({
      target: { tabId },
      func: async (val) => {
        try {
          await navigator.clipboard.writeText(val);
        } catch {
          const ta = document.createElement("textarea");
          ta.value = val;
          ta.style.position = "fixed";
          ta.style.opacity = "0";
          document.body.appendChild(ta);
          ta.select();
          document.execCommand("copy");
          ta.remove();
        }
      },
      args: [text],
    });
    return true;
  } catch {
    return false;
  }
}

async function createUniqueSlug() {
  for (let i = 0; i < 10; i++) {
    const s = generateRandomSlug(6);
    if (!(await slugExists(s))) return s;
  }
  return generateRandomSlug(8);
}

async function runQuickFlow(rawUrl, tabId, quickMode) {
  const settings = await getSettings();
  if (!hasValidUploadConfig(settings)) {
    notify("FB Link Tool", "Chưa cấu hình GitHub Pages trong Settings!");
    return;
  }

  const { ok, cleanUrl, error } = cleanAndValidateUrl(rawUrl);
  if (!ok) {
    notify("FB Link Tool - URL không hợp lệ", error);
    return;
  }

  const alive = await checkAlive(cleanUrl);
  if (!alive.isAlive) {
    notify("FB Link Tool - Link lỗi", alive.error || "Link không thể truy cập.");
    return;
  }

  const slug = await createUniqueSlug();
  const publicLink = `${settings.baseUrl.replace(/\/+$/, "")}/${slug}/`;

  notify("FB Link Tool", `Đang tạo ${quickMode ? "Quick Redirect" : "OG Link"} (${slug})...`);

  try {
    if (quickMode) {
      const html = buildMinimalRedirectHtml(cleanUrl);
      await uploadFileBase64(settings.github, `${slug}/index.html`, utf8ToBase64(html));

      await addHistoryEntry({
        slug,
        targetUrl: cleanUrl,
        title: cleanUrl,
        description: "",
        imageUrl: "",
        publicLink,
        tag: detectTag(cleanUrl),
        created: new Date().toISOString(),
      });
    } else {
      const og = await fetchOgTags(cleanUrl, tabId);
      let imgResult = null;
      if (og.imageUrl) {
        try {
          imgResult = await fetchAndProcessImage(og.imageUrl, slug);
        } catch {
          imgResult = null;
        }
      }

      const title = og.title || cleanUrl;
      if (!imgResult) {
        let domain = "FB Link Tool";
        try {
          domain = new URL(settings.baseUrl).hostname;
        } catch {}
        imgResult = await generateFallbackOgImage(title, domain, slug);
      }

      const entry = {
        slug,
        targetUrl: cleanUrl,
        title,
        description: og.description || "",
        imageUrl: imgResult.fileName,
        publicLink,
        tag: detectTag(cleanUrl),
        created: new Date().toISOString(),
      };

      const html = buildLandingHtml({
        entry,
        imageFileName: imgResult.fileName,
        imageWidth: imgResult.width,
        imageHeight: imgResult.height,
        redirectDelaySeconds: settings.redirectDelaySeconds ?? 1,
        analyticsId: settings.analyticsId || "",
      });

      await uploadFileBase64(settings.github, `${slug}/index.html`, utf8ToBase64(html));
      await uploadFileBase64(settings.github, `${slug}/${imgResult.fileName}`, imgResult.base64);
      await addHistoryEntry(entry);
    }

    await waitUntilLive(publicLink);
    if (settings.fbAppToken) {
      await scrapeFacebook(publicLink, settings.fbAppToken);
    }
    await syncHistoryWithFallback(settings);

    const copied = await copyToTabClipboard(tabId, publicLink);
    notify("FB Link Tool - Thành công!", copied ? `Đã copy: ${publicLink}` : `Link đã sẵn sàng: ${publicLink}`);
  } catch (err) {
    notify("FB Link Tool - Lỗi", err?.message || "Upload thất bại.");
  }
}

chrome.contextMenus.onClicked.addListener((info, tab) => {
  const targetUrl = info.linkUrl || info.pageUrl || tab?.url;
  if (!targetUrl) return;
  if (info.menuItemId === MENU_QUICK) {
    runQuickFlow(targetUrl, tab?.id, true);
  } else if (info.menuItemId === MENU_FULL) {
    runQuickFlow(targetUrl, tab?.id, false);
  }
});

chrome.commands.onCommand.addListener(async (command) => {
  if (command !== "quick-redirect-tab") return;
  const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
  if (tab?.url) {
    runQuickFlow(tab.url, tab.id, true);
  }
});
