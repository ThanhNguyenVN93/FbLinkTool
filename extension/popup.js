import {
  cleanAndValidateUrl,
  checkAlive,
  detectTag,
  generateRandomSlug,
  isValidSlug,
  isSafeFileName,
} from "./lib/url-sanitizer.js";
import { fetchOgTags } from "./lib/og-fetcher.js";
import { fetchAndProcessImage, generateFallbackOgImage, utf8ToBase64 } from "./lib/image-processor.js";
import { buildLandingHtml, buildMinimalRedirectHtml, buildBioHtml } from "./lib/html-generator.js";
import {
  uploadFileBase64,
  deleteDirectoryBestEffort,
  testConnection,
  waitUntilLive,
  scrapeFacebook,
} from "./lib/github-uploader.js";
import {
  getSettings,
  saveSettings,
  hasValidUploadConfig,
  getHistory,
  addHistoryEntry,
  updateHistoryEntry,
  removeHistoryEntry,
  saveHistory,
  slugExists,
  importHistoryJson,
} from "./lib/storage.js";
import { STRINGS } from "./lib/i18n.js";
import { syncHistoryWithFallback, recordDeletedSlug } from "./lib/sync.js";

const $ = (id) => document.getElementById(id);

let currentSettings = null;
let currentHistory = [];
let editingSlug = null;
let selectedLocalFile = null;
let lastResultLink = "";
let activeTabId = null;

function setStatus(msg) {
  $("statusBar").textContent = msg;
}

function applyTheme(isDark) {
  document.body.classList.toggle("dark", Boolean(isDark));
}

function applyLanguage(lang) {
  const dict = STRINGS[lang] || STRINGS.vi;
  document.querySelectorAll("[data-i18n]").forEach((el) => {
    const key = el.getAttribute("data-i18n");
    if (dict[key]) el.textContent = dict[key];
  });
  $("txtSearch").placeholder = dict.search_ph;
  $("btnCreate").textContent = editingSlug ? dict.btn_update : dict.btn_create;
}

function switchTab(tabName) {
  document.querySelectorAll(".tab").forEach((b) => {
    b.classList.toggle("active", b.dataset.tab === tabName);
  });
  document.querySelectorAll(".panel").forEach((p) => {
    p.classList.toggle("active", p.id === `panel-${tabName}`);
  });
}

function updateQuickModeUI() {
  $("ogFields").classList.toggle("hidden", $("chkQuick").checked);
}

function showImagePreview(src) {
  if (!src) {
    $("imgPreview").removeAttribute("src");
    $("imgPreviewWrap").classList.add("hidden");
    return;
  }
  $("imgPreview").src = src;
  $("imgPreviewWrap").classList.remove("hidden");
}

function clearCreateInputs() {
  editingSlug = null;
  selectedLocalFile = null;
  $("txtUrl").value = "";
  $("txtTitle").value = "";
  $("txtDesc").value = "";
  $("txtImage").value = "";
  $("txtSlug").value = "";
  $("txtSlug").disabled = false;
  $("txtExpires").value = "";
  $("btnCancelEdit").classList.add("hidden");
  showImagePreview("");
  applyLanguage(currentSettings?.language || "vi");
}

async function grabCurrentTab(autoFetch = true) {
  try {
    const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
    if (tab?.id) activeTabId = tab.id;
    if (tab?.url && (tab.url.startsWith("http://") || tab.url.startsWith("https://"))) {
      $("txtUrl").value = tab.url;
      if (autoFetch && !$("chkQuick").checked) {
        await handleFetchOg();
      }
    }
  } catch {
    // ignore
  }
}

async function handleFetchOg() {
  const { ok, cleanUrl, error } = cleanAndValidateUrl($("txtUrl").value);
  if (!ok) {
    setStatus(error);
    return;
  }
  $("txtUrl").value = cleanUrl;
  setStatus("Đang lấy thông tin OG...");
  try {
    const og = await fetchOgTags(cleanUrl, activeTabId);
    if (og.title) $("txtTitle").value = og.title;
    if (og.description) $("txtDesc").value = og.description;
    if (og.imageUrl) {
      selectedLocalFile = null;
      $("txtImage").value = og.imageUrl;
      showImagePreview(og.imageUrl);
    }
    setStatus(og.title || og.imageUrl ? "Đã lấy xong OG tags." : "Không tìm thấy OG tags, bạn có thể nhập tay.");
  } catch (err) {
    setStatus("Lỗi lấy OG: " + (err?.message || err));
  }
}

async function createUniqueSlug() {
  for (let i = 0; i < 10; i++) {
    const s = generateRandomSlug(6);
    if (!(await slugExists(s))) return s;
  }
  return generateRandomSlug(8);
}

async function handleCreateOrUpdate() {
  if (!hasValidUploadConfig(currentSettings)) {
    setStatus("Vui lòng cấu hình GitHub Pages trong tab Cài đặt trước.");
    switchTab("settings");
    return;
  }

  const { ok, cleanUrl, error } = cleanAndValidateUrl($("txtUrl").value);
  if (!ok) {
    setStatus(error);
    return;
  }

  const customSlug = $("txtSlug").value.trim();
  if (customSlug && !isValidSlug(customSlug)) {
    setStatus("Slug chỉ được chứa chữ cái, số, '-' và '_'.");
    return;
  }

  $("btnCreate").disabled = true;
  $("resultBox").classList.add("hidden");

  try {
    setStatus("Đang kiểm tra URL...");
    const alive = await checkAlive(cleanUrl);
    if (!alive.isAlive) {
      setStatus(alive.error || "URL không phản hồi.");
      return;
    }

    const slug = editingSlug || customSlug || (await createUniqueSlug());
    if (!editingSlug && customSlug && (await slugExists(customSlug))) {
      setStatus(`Slug "${customSlug}" đã tồn tại trong lịch sử.`);
      return;
    }

    const quickMode = $("chkQuick").checked;
    const publicLink = `${currentSettings.baseUrl.replace(/\/+$/, "")}/${slug}/`;
    const expiresRaw = $("txtExpires").value;
    const expiresAt = expiresRaw ? new Date(expiresRaw).toISOString() : null;
    const delaySec = Math.max(0, parseInt($("numDelay").value, 10) || 0);

    let imageFileName = "";
    let imgW = 0;
    let imgH = 0;
    let imgBase64 = "";

    if (!quickMode) {
      const imgSource = selectedLocalFile || $("txtImage").value.trim();
      if (imgSource) {
        setStatus("Đang xử lý ảnh thumbnail...");
        try {
          const processed = await fetchAndProcessImage(imgSource, slug);
          imageFileName = processed.fileName;
          imgW = processed.width;
          imgH = processed.height;
          imgBase64 = processed.base64;
        } catch {
          setStatus("Không tải được ảnh, tạo ảnh fallback...");
        }
      }

      const title = $("txtTitle").value.trim() || cleanUrl;
      if (!imageFileName) {
        let domain = "FB Link Tool";
        try {
          domain = new URL(currentSettings.baseUrl).hostname;
        } catch {}
        const fallback = await generateFallbackOgImage(title, domain, slug);
        imageFileName = fallback.fileName;
        imgW = fallback.width;
        imgH = fallback.height;
        imgBase64 = fallback.base64;
      }
    }

    const entry = {
      slug,
      targetUrl: cleanUrl,
      title: $("txtTitle").value.trim() || cleanUrl,
      description: $("txtDesc").value.trim(),
      imageUrl: imageFileName,
      publicLink,
      tag: detectTag(cleanUrl),
      expiresAt,
      created: new Date().toISOString(),
    };

    const html = quickMode
      ? buildMinimalRedirectHtml(cleanUrl)
      : buildLandingHtml({
          entry,
          imageFileName,
          imageWidth: imgW,
          imageHeight: imgH,
          redirectDelaySeconds: delaySec,
          expiresAt,
          analyticsId: currentSettings.analyticsId || "",
        });

    setStatus("Đang upload lên GitHub Pages...");
    await uploadFileBase64(currentSettings.github, `${slug}/index.html`, utf8ToBase64(html));
    if (imageFileName && imgBase64) {
      await uploadFileBase64(currentSettings.github, `${slug}/${imageFileName}`, imgBase64);
    }

    if (editingSlug) {
      currentHistory = await updateHistoryEntry(entry);
    } else {
      currentHistory = await addHistoryEntry(entry);
    }
    const syncRes = await syncHistoryWithFallback(currentSettings);
    currentHistory = syncRes.entries;
    renderHistory();

    setStatus("Đang chờ GitHub Pages deploy...");
    await waitUntilLive(publicLink, (attempt) => {
      setStatus(`Đang chờ GitHub Pages deploy (${attempt * 4}s)...`);
    });

    if (currentSettings.fbAppToken) {
      setStatus("Đang gọi Facebook Graph API scrape...");
      await scrapeFacebook(publicLink, currentSettings.fbAppToken);
    }

    lastResultLink = publicLink;
    $("resultLink").textContent = publicLink;
    $("resultBox").classList.remove("hidden");
    try {
      await navigator.clipboard.writeText(publicLink);
      setStatus("Hoàn tất & đã copy: " + publicLink);
    } catch {
      setStatus("Hoàn tất: " + publicLink);
    }
    clearCreateInputs();
  } catch (err) {
    setStatus("Lỗi: " + (err?.message || err));
  } finally {
    $("btnCreate").disabled = false;
  }
}

function renderHistory() {
  const listEl = $("historyList");
  listEl.innerHTML = "";

  const search = $("txtSearch").value.trim().toLowerCase();
  const tagFilter = $("selTag").value;

  const tags = Array.from(new Set(currentHistory.map((e) => e.tag || "Web"))).sort();
  const selTag = $("selTag");
  const prevTag = selTag.value;
  selTag.innerHTML = "";
  const allOpt = document.createElement("option");
  allOpt.value = "";
  allOpt.textContent = (STRINGS[currentSettings?.language || "vi"] || STRINGS.vi).all_tags;
  selTag.appendChild(allOpt);
  for (const t of tags) {
    const opt = document.createElement("option");
    opt.value = t;
    opt.textContent = t;
    selTag.appendChild(opt);
  }
  selTag.value = tags.includes(prevTag) ? prevTag : "";

  const filtered = currentHistory.filter((e) => {
    if (tagFilter && (e.tag || "Web") !== tagFilter) return false;
    if (!search) return true;
    return (
      e.slug.toLowerCase().includes(search) ||
      e.title.toLowerCase().includes(search) ||
      e.targetUrl.toLowerCase().includes(search) ||
      e.publicLink.toLowerCase().includes(search)
    );
  });

  if (filtered.length === 0) {
    const empty = document.createElement("div");
    empty.className = "empty";
    empty.textContent = (STRINGS[currentSettings?.language || "vi"] || STRINGS.vi).empty_history;
    listEl.appendChild(empty);
    return;
  }

  const dict = STRINGS[currentSettings?.language || "vi"] || STRINGS.vi;

  for (const item of filtered) {
    const card = document.createElement("div");
    card.className = "history-item";

    const head = document.createElement("div");
    head.className = "history-head";

    const title = document.createElement("div");
    title.className = "history-title";
    title.textContent = item.title || item.slug;
    title.title = item.targetUrl;

    const badge = document.createElement("span");
    badge.className = "tag-badge";
    badge.textContent = item.tag || "Web";

    head.append(title, badge);

    const urlDiv = document.createElement("div");
    urlDiv.className = "history-url";
    urlDiv.textContent = item.publicLink;

    const meta = document.createElement("div");
    meta.className = "history-meta";

    const dateSpan = document.createElement("span");
    dateSpan.className = "history-date";
    dateSpan.textContent = item.created ? new Date(item.created).toLocaleDateString() : "";

    const btns = document.createElement("div");
    btns.className = "history-btns";

    const mkBtn = (label, cls, onClick) => {
      const b = document.createElement("button");
      b.type = "button";
      b.className = `btn-mini ${cls || ""}`.trim();
      b.textContent = label;
      b.addEventListener("click", onClick);
      return b;
    };

    btns.append(
      mkBtn(dict.btn_copy, "primary", async () => {
        await navigator.clipboard.writeText(item.publicLink);
        setStatus("Đã copy: " + item.publicLink);
      }),
      mkBtn(dict.btn_open, "", () => chrome.tabs.create({ url: item.publicLink })),
      mkBtn(dict.btn_debug, "", () =>
        chrome.tabs.create({
          url: `https://developers.facebook.com/tools/debug/?q=${encodeURIComponent(item.publicLink)}`,
        })
      ),
      mkBtn(dict.btn_edit, "", () => {
        editingSlug = item.slug;
        $("txtUrl").value = item.targetUrl;
        $("txtTitle").value = item.title;
        $("txtDesc").value = item.description;
        $("txtSlug").value = item.slug;
        $("txtSlug").disabled = true;
        $("txtImage").value = "";
        $("chkQuick").checked = false;
        updateQuickModeUI();
        $("btnCancelEdit").classList.remove("hidden");
        applyLanguage(currentSettings?.language || "vi");
        switchTab("create");
        setStatus(`Đang sửa slug: ${item.slug}`);
      }),
      mkBtn(dict.btn_delete, "danger", async () => {
        setStatus(`Đang xóa ${item.slug}...`);
        if (hasValidUploadConfig(currentSettings) && isValidSlug(item.slug)) {
          const files = ["index.html"];
          if (item.imageUrl && isSafeFileName(item.imageUrl)) files.push(item.imageUrl);
          await deleteDirectoryBestEffort(currentSettings.github, item.slug, files);
        }
        currentHistory = await removeHistoryEntry(item.slug);
        await recordDeletedSlug(item.slug);
        const syncRes = await syncHistoryWithFallback(currentSettings);
        currentHistory = syncRes.entries;
        renderHistory();
        setStatus(`Đã xóa ${item.slug}.`);
      })
    );

    meta.append(dateSpan, btns);
    card.append(head, urlDiv, meta);
    listEl.appendChild(card);
  }
}

async function handleCreateBioPage() {
  if (!hasValidUploadConfig(currentSettings)) {
    setStatus("Vui lòng cấu hình GitHub Pages trước.");
    return;
  }
  const topLinks = currentHistory.slice(0, 20);
  if (topLinks.length === 0) {
    setStatus("Chưa có link nào để tạo Bio Page.");
    return;
  }
  setStatus("Đang tạo & upload Bio Page...");
  try {
    const html = buildBioHtml("My Links", topLinks);
    await uploadFileBase64(currentSettings.github, "bio/index.html", utf8ToBase64(html));
    const bioUrl = `${currentSettings.baseUrl.replace(/\/+$/, "")}/bio/`;
    await navigator.clipboard.writeText(bioUrl);
    setStatus("Đã copy Bio Page: " + bioUrl);
  } catch (err) {
    setStatus("Lỗi tạo Bio Page: " + (err?.message || err));
  }
}

async function handleCleanExpired() {
  const now = Date.now();
  const expired = currentHistory.filter((e) => e.expiresAt && new Date(e.expiresAt).getTime() <= now);
  if (expired.length === 0) {
    setStatus("Không có link nào hết hạn.");
    return;
  }
  setStatus(`Đang dọn ${expired.length} link hết hạn...`);
  for (const item of expired) {
    if (hasValidUploadConfig(currentSettings) && isValidSlug(item.slug)) {
      const files = ["index.html"];
      if (item.imageUrl && isSafeFileName(item.imageUrl)) files.push(item.imageUrl);
      await deleteDirectoryBestEffort(currentSettings.github, item.slug, files);
    }
  }
  const expiredSlugs = new Set(expired.map((e) => e.slug.toLowerCase()));
  currentHistory = currentHistory.filter((e) => !expiredSlugs.has(e.slug.toLowerCase()));
  await saveHistory(currentHistory);
  renderHistory();
  setStatus(`Đã dọn ${expired.length} link hết hạn.`);
}

function loadSettingsToUI() {
  $("cfgToken").value = currentSettings.github.token || "";
  $("cfgOwner").value = currentSettings.github.owner || "";
  $("cfgRepo").value = currentSettings.github.repo || "";
  $("cfgBasePath").value = currentSettings.github.basePath || "go";
  $("cfgBaseUrl").value = currentSettings.baseUrl || "";
  $("cfgFbToken").value = currentSettings.fbAppToken || "";
  $("cfgGaId").value = currentSettings.analyticsId || "";
  $("cfgDark").checked = Boolean(currentSettings.isDarkMode);
  $("cfgLang").value = currentSettings.language || "vi";
  $("chkQuick").checked = Boolean(currentSettings.quickRedirect);
  $("numDelay").value = currentSettings.redirectDelaySeconds ?? 1;
  updateQuickModeUI();
}

function readSettingsFromUI() {
  return {
    ...currentSettings,
    baseUrl: $("cfgBaseUrl").value.trim(),
    github: {
      token: $("cfgToken").value.trim(),
      owner: $("cfgOwner").value.trim(),
      repo: $("cfgRepo").value.trim(),
      basePath: $("cfgBasePath").value.trim() || "go",
    },
    fbAppToken: $("cfgFbToken").value.trim(),
    analyticsId: $("cfgGaId").value.trim(),
    isDarkMode: $("cfgDark").checked,
    language: $("cfgLang").value,
    quickRedirect: $("chkQuick").checked,
    redirectDelaySeconds: Math.max(0, parseInt($("numDelay").value, 10) || 0),
  };
}

function bindEvents() {
  document.querySelectorAll(".tab").forEach((btn) => {
    btn.addEventListener("click", () => switchTab(btn.dataset.tab));
  });

  $("btnSidePanel").addEventListener("click", async () => {
    try {
      const win = await chrome.windows.getCurrent();
      await chrome.sidePanel.open({ windowId: win.id });
      window.close();
    } catch {
      setStatus("Trình duyệt không hỗ trợ mở Side Panel từ nút này.");
    }
  });

  $("btnThemeQuick").addEventListener("click", async () => {
    currentSettings.isDarkMode = !currentSettings.isDarkMode;
    $("cfgDark").checked = currentSettings.isDarkMode;
    applyTheme(currentSettings.isDarkMode);
    await saveSettings(currentSettings);
  });

  $("btnGrabTab").addEventListener("click", () => grabCurrentTab(true));
  $("btnFetchOg").addEventListener("click", handleFetchOg);
  $("chkQuick").addEventListener("change", updateQuickModeUI);

  $("btnBrowseImg").addEventListener("click", () => $("fileImg").click());
  $("fileImg").addEventListener("change", (e) => {
    const file = e.target.files?.[0];
    if (!file) return;
    selectedLocalFile = file;
    $("txtImage").value = file.name;
    showImagePreview(URL.createObjectURL(file));
  });

  $("txtImage").addEventListener("input", () => {
    selectedLocalFile = null;
    const val = $("txtImage").value.trim();
    showImagePreview(val.startsWith("http://") || val.startsWith("https://") ? val : "");
  });

  $("btnClearImg").addEventListener("click", () => {
    selectedLocalFile = null;
    $("txtImage").value = "";
    $("fileImg").value = "";
    showImagePreview("");
  });

  $("btnCreate").addEventListener("click", handleCreateOrUpdate);
  $("btnCancelEdit").addEventListener("click", () => {
    clearCreateInputs();
    setStatus("Đã hủy sửa.");
  });

  $("btnResCopy").addEventListener("click", async () => {
    if (!lastResultLink) return;
    await navigator.clipboard.writeText(lastResultLink);
    setStatus("Đã copy: " + lastResultLink);
  });
  $("btnResOpen").addEventListener("click", () => {
    if (lastResultLink) chrome.tabs.create({ url: lastResultLink });
  });
  $("btnResDebug").addEventListener("click", () => {
    if (lastResultLink) {
      chrome.tabs.create({
        url: `https://developers.facebook.com/tools/debug/?q=${encodeURIComponent(lastResultLink)}`,
      });
    }
  });

  $("txtSearch").addEventListener("input", renderHistory);
  $("selTag").addEventListener("change", renderHistory);
  $("btnSync").addEventListener("click", async () => {
    setStatus("Đang đồng bộ...");
    const res = await syncHistoryWithFallback(currentSettings);
    currentHistory = res.entries;
    renderHistory();
    if (res.mode === "local") setStatus("Đã đồng bộ với App Windows (Local).");
    else if (res.mode === "gist") setStatus("App Windows tắt → đã đồng bộ qua GitHub Gist.");
    else setStatus("Đang offline (lưu cục bộ trên trình duyệt).");
  });
  $("btnBio").addEventListener("click", handleCreateBioPage);
  $("btnCleanExp").addEventListener("click", handleCleanExpired);

  $("btnExport").addEventListener("click", () => {
    const blob = new Blob([JSON.stringify(currentHistory, null, 2)], { type: "application/json" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = "fblinktool-history.json";
    a.click();
    URL.revokeObjectURL(url);
    setStatus("Đã xuất lịch sử JSON.");
  });

  $("btnImport").addEventListener("click", () => $("fileImport").click());
  $("fileImport").addEventListener("change", async (e) => {
    const file = e.target.files?.[0];
    if (!file) return;
    try {
      const text = await file.text();
      const added = await importHistoryJson(text);
      currentHistory = await getHistory();
      renderHistory();
      setStatus(`Đã nhập thêm ${added} link.`);
    } catch (err) {
      setStatus("Lỗi nhập JSON: " + (err?.message || err));
    }
    e.target.value = "";
  });

  $("btnToggleToken").addEventListener("click", () => {
    $("cfgToken").type = $("cfgToken").type === "password" ? "text" : "password";
  });

  $("btnTestConn").addEventListener("click", async () => {
    const draft = readSettingsFromUI();
    if (!draft.github.owner || !draft.github.repo || !draft.github.token) {
      setStatus("Nhập đủ Token, Owner, Repository để kiểm tra.");
      return;
    }
    setStatus("Đang kiểm tra kết nối GitHub...");
    try {
      const ok = await testConnection(draft.github);
      setStatus(ok ? "Kết nối GitHub thành công!" : "Kết nối thất bại (sai Token hoặc Repo).");
    } catch (err) {
      setStatus("Lỗi kết nối: " + (err?.message || err));
    }
  });

  $("btnSaveCfg").addEventListener("click", async () => {
    currentSettings = readSettingsFromUI();
    await saveSettings(currentSettings);
    applyTheme(currentSettings.isDarkMode);
    applyLanguage(currentSettings.language);
    setStatus("Đã lưu cài đặt!");
  });
}

async function init() {
  currentSettings = await getSettings();
  currentHistory = await getHistory();
  applyTheme(currentSettings.isDarkMode);
  loadSettingsToUI();
  applyLanguage(currentSettings.language);
  renderHistory();
  bindEvents();
  await grabCurrentTab(true);
  syncHistoryWithFallback(currentSettings).then((res) => {
    currentHistory = res.entries;
    renderHistory();
  });
}

init();
