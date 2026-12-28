# CleanLink → FbLinkTool Integration Spec

> **Purpose:** Guide an AI coding agent to merge all features of `D:\code\Link_Tools\CleanLink` into `D:\code\Link_Tools\FbLinkTool` cleanly, without breaking existing `FbLinkTool` functionality.

---

## 1. Project Context

| Property | `FbLinkTool` (Target) | `CleanLink` (Source to Absorb) |
|---|---|---|
| **Path** | `D:\code\Link_Tools\FbLinkTool` | `D:\code\Link_Tools\CleanLink` |
| **Framework** | `.NET 8.0` (`net8.0-windows`, WinForms, `Nullable` + `ImplicitUsings` enabled) | `.NET Framework 3.5` (single-file WinForms + CLI) |
| **UI Library** | `Guna.UI2.WinForms` (`2.0.5.1`) | Standard `System.Windows.Forms` |
| **Upload Mechanism** | `GitHubUploader` (GitHub Contents API via `HttpClient` + DPAPI PAT in `SecureConfig`) or `FtpUploader` | `gh api ... -X PUT` via external `gh` CLI |
| **Output** | `https://<baseUrl>/<slug>/index.html` (+ optional thumbnail) | `https://thanhnguyenvn93.github.io/go/<slug>/index.html` |

**Core principle:** Do **not** shell out to `gh` CLI inside `FbLinkTool`. Reuse `FbLinkTool`'s existing `SecureConfig`, `GitHubUploader`, `FtpUploader`, `LinkStore`, and `HtmlGenerator` infrastructure.

---

## 2. Existing `FbLinkTool` Architecture (Verified Entry Points)

- **`FbLinkTool.csproj`**: `net8.0-windows`, `WinExe`, `Nullable=enable`, `ImplicitUsings=enable`.
- **`Program.cs`**:
  - Entry point `Main(string[] args)` currently acquires `Mutex(true, "FbLinkTool_SingleInstance_Mutex", out bool createdNew)` and immediately returns if another instance is running, then checks `--minimized` and starts `MainForm`.
- **`Services/SecureConfig.cs`**:
  - `SecureConfig.Load()` returns `AppSettings` with DPAPI-decrypted `GitHub.Token`, `Ftp.Password`, `FbAppToken`, `UseGitHub`, `BaseUrl`.
- **`Services/GitHubUploader.cs`**:
  - `GitHubUploader.UploadFileAsync(GitHubSettings settings, string relativePath, string localFilePath)`
- **`Services/FtpUploader.cs`**:
  - FTP/FTPS upload fallback when `_settings.UseGitHub == false`.
- **`Services/LinkStore.cs`**:
  - `LinkStore.IsSafeHttpUrl(string url)` validates `http://` / `https://`.
  - `_store.SlugExists(slug)`, `_store.FindByTargetUrl(targetUrl)`, history persistence.
- **`Services/HtmlGenerator.cs`**:
  - `HtmlGenerator.BuildLandingHtml(...)` generates the redirect + Open Graph HTML page.
- **`MainForm.cs`**:
  - Auto-fetch OG tags (`OgFetcher.FetchAsync(url)`) around line `2011`.
  - `BtnCreate_Click` (line `2049`): reads `_txtTargetUrl.Text.Trim()`, validates with `LinkStore.IsSafeHttpUrl`, optionally calls `CleanTrackingParams(targetUrl)` when `_chkCleanUrl.Checked`, appends UTM, generates/validates `slug`, builds HTML, uploads via `GitHubUploader` or `FtpUploader`, saves to `_store`, copies link to clipboard.
  - `BulkCreateAsync` (line `2468`): batch link creation.
  - `CheckSelectedHealthAsync` (line `2559`): checks `e.PublicLink` for existing history entries (not pre-create target URLs).

---

## 3. Features to Port from `CleanLink` (`D:\code\Link_Tools\CleanLink\Program.cs`)

### Feature A: Whitespace Stripping & Host Validation
Currently `FbLinkTool` only calls `_txtTargetUrl.Text.Trim()`, so obfuscated/spaced URLs like `https:/ /drive . google. com/file` fail `LinkStore.IsSafeHttpUrl`.

Port `CleanAndValidateUrl` logic:
1. Strip **all** whitespace: `Regex.Replace(raw ?? "", @"\s+", "")`.
2. Verify absolute `Uri` with `UriSchemeHttp` or `UriSchemeHttps`.
3. Verify `uri.Host`: allow `localhost` (case-insensitive) OR require a valid domain containing `.` (not starting with `.`, not ending with `.`, no `..`).

### Feature B: Target URL Liveness Check (DNS + HTTP `HEAD`)
Port `CheckUrlAlive` logic as an async method (`Task<(bool IsAlive, string? Error)>`):
1. Resolve DNS via `await Dns.GetHostAddressesAsync(uri.Host)` (fail if empty or throws).
2. Send an `HttpMethod.Head` request using a shared `HttpClient` with a short timeout (e.g. `4` seconds) and `User-Agent: Mozilla/5.0`:
   - Reject `404` (`NotFound`) and `410` (`Gone`) with a clear error message.
   - Treat other HTTP responses (including `401`, `403`, `405`) as **alive** (the server responded; many sites block `HEAD`).
   - Reject network/timeout failures with a clear unreachable/timeout error.
3. Also add a `CancellationToken` parameter so UI/CLI callers never hang.

### Feature C: Quick Redirect Mode (No OG Scrape / No Image Upload)
`CleanLink` creates a minimal redirect page without scraping OG tags or downloading thumbnails.
- Support a **Quick / Minimal Redirect** option (e.g. a checkbox on the Create tab or a dedicated button/mode) that:
  - Skips `OgFetcher.FetchAsync` and `ImageFetcher`.
  - Generates a lightweight redirect HTML (either via a new `HtmlGenerator.BuildMinimalRedirectHtml(string targetUrl)` helper or `BuildLandingHtml` with empty OG/image fields).
  - Uploads `{slug}/index.html` via `GitHubUploader` (or `FtpUploader`), records the entry in `LinkStore`, and copies `PublicLink` to the clipboard.

### Feature D: Headless CLI Mode (`FbLinkTool.exe "<url>"`)
In `CleanLink`, passing a URL on the command line cleans, checks liveness, creates the shortlink, copies it to the clipboard, and exits without showing a window.
- In `FbLinkTool/Program.cs`:
  - Check `args` **before** acquiring the GUI single-instance `Mutex` (so CLI calls still work while the GUI tray app is already running).
  - Ignore `--minimized` when deciding whether to run in CLI mode; if a non-flag URL argument is present (e.g., `args` joined or first non-`--` arg):
    1. Load `var settings = SecureConfig.Load();`.
    2. Validate upload config (`UseGitHub` with non-empty `Token`/`Owner`/`Repo`, or `Ftp.Host`) and `BaseUrl`.
    3. Run `CleanAndValidateUrl` + `CheckUrlAliveAsync`.
    4. Generate unique `slug` via `LinkStore` / random 6-char alphanumeric slug.
    5. Generate minimal redirect HTML (write to temp file, upload via `GitHubUploader.UploadFileAsync` or `FtpUploader`, delete temp file).
    6. Save to `LinkStore` so CLI-created links also appear in GUI Link History.
    7. Copy `PublicLink` to `Clipboard.SetText(publicLink)` (requires `[STAThread]` on `Main`) and exit with code `0` on success, non-zero on failure.

---

## 4. Recommended Implementation Plan

1. **Create `Services/UrlSanitizer.cs`** (namespace `FbLinkTool.Services`):
   - `public static bool TryCleanAndValidate(string? raw, out string cleanUrl, out string error)`
   - `public static async Task<(bool IsAlive, string? Error)> CheckAliveAsync(string url, CancellationToken ct = default)`
   - Reuse `HttpClient` (static/shared with `SocketsHttpHandler` or `HttpClientHandler` allowing auto-redirect, `Timeout = TimeSpan.FromSeconds(4)`). Do **not** use legacy `HttpWebRequest` or `Application.DoEvents()`.

2. **Update `Services/HtmlGenerator.cs`**:
   - Add `BuildMinimalRedirectHtml(string targetUrl)` if `BuildLandingHtml` assumes OG metadata/UI templates, properly HTML-encoding `safeUrl` (`WebUtility.HtmlEncode`) and JS-escaping `jsUrl` (`JavaScriptEncoder.Default.Encode` or `JsonSerializer.Serialize(targetUrl)`).

3. **Update `MainForm.cs`**:
   - **Auto-clean spaced URLs:** Before `OgFetcher.FetchAsync` (around line `2011`), in `BtnCreate_Click` (line `2052`), and in `BulkCreateAsync` (line `2468`), run `UrlSanitizer.TryCleanAndValidate(raw, out var cleanUrl, out var err)`. Update `_txtTargetUrl.Text = cleanUrl` so the user sees the cleaned URL immediately.
   - **Pre-create liveness check:** In `BtnCreate_Click`, call `await UrlSanitizer.CheckAliveAsync(targetUrl)` before uploading (with status label feedback and an option to skip/override if desired, or fail fast on 404/410/DNS error).
   - **Quick Redirect toggle (optional/clean UI):** Add a checkbox (e.g., `_chkQuickRedirect`) or "Quick Shortlink" action respecting `FbLinkTool`'s existing dark/light theme and EN/VI localization dictionary in `MainForm.cs`.

4. **Update `Program.cs`**:
   - Handle CLI mode before the GUI `Mutex` check while keeping `--minimized` behavior intact for GUI launches.

5. **Update `README.md`**:
   - Document the new whitespace-cleaning, pre-create liveness check, and CLI usage (`FbLinkTool.exe "https:/ /example . com"`).

---

## 5. Constraints & Pitfalls to Avoid

- **No `Application.DoEvents()`**: `CleanLink` used `Application.DoEvents()` with synchronous `HttpWebRequest`. `FbLinkTool` uses `async`/`await`—keep all network I/O async.
- **No `gh` CLI dependency**: Always use `GitHubUploader` / `FtpUploader` with `SecureConfig.Load()`.
- **Single-instance Mutex**: Do not block CLI invocations when the GUI is already open in the system tray.
- **Nullable reference types**: `FbLinkTool.csproj` has `<Nullable>enable</Nullable>`—ensure zero compiler warnings.
- **Encoding & XSS safety**: Use `WebUtility.HtmlEncode` and `JsonSerializer.Serialize(targetUrl)` when embedding URLs into redirect HTML/JS.

---

## 6. Verification Checklist

After implementing changes in `D:\code\Link_Tools\FbLinkTool`:
1. `dotnet build D:\code\Link_Tools\FbLinkTool\FbLinkTool.csproj -c Release` succeeds with **0 errors** and **0 warnings**.
2. **Spaced URL test:** Pasting `https:/ /example . com` cleans to `https://example.com` automatically.
3. **Dead URL test:** Submitting `https://nonexistent-domain-xyz-12345.com` or a `404` URL is caught by `CheckAliveAsync` before upload.
4. **GUI Create test:** Creating a link (normal OG mode & Quick Redirect mode) uploads successfully, saves to `LinkStore`, and copies the shortlink.
5. **CLI test:** Running `FbLinkTool.exe "https:/ /example . com"` while the GUI is already running succeeds (or exits cleanly with a clear non-zero code if config is missing) and copies the shortlink to the clipboard.
