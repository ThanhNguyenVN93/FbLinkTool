# FB Link Tool

A Windows desktop app that creates short links with **guaranteed Facebook thumbnail previews** — no server or PHP required.

When you share a URL on Facebook, the thumbnail often fails to load due to hotlink protection, missing OG tags, or CDN restrictions. FB Link Tool solves this by downloading the image, self-hosting it alongside a static HTML page with correct Open Graph meta tags, then uploading everything to **GitHub Pages** (or your own FTP server) so Facebook's crawler always finds a fully accessible page.

---

## Features

- **Auto-fetch OG tags** — paste a URL and the app automatically pulls the title, description, and thumbnail image from the source page
- **Self-hosted image** — the thumbnail is downloaded and re-hosted on your own domain, eliminating hotlink blocking
- **GitHub Pages upload** — files are pushed directly via the GitHub Contents API; no FTP or server required
- **FTP upload** — optional fallback for your own hosting
- **Link history** — view, copy, open in browser, debug on Facebook, or delete any previously created link
- **Facebook Debugger shortcut** — one-click button to open the FB Sharing Debugger for any link
- **Secure credential storage** — GitHub token and FTP password are encrypted with Windows DPAPI (never stored in plaintext)
- **Auto-clean spaced URLs & liveness check** — strips accidental/obfuscated whitespace (e.g. `https:/ /example . com`) and checks DNS + HTTP `HEAD` reachability before uploading
- **Quick Redirect mode** — optional lightweight redirect-only mode that skips OG scraping and thumbnail upload
- **Headless CLI mode** — pass a URL directly to `FbLinkTool.exe "<url>"` to clean, verify, upload, save to history, and copy the shortlink to the clipboard without opening the GUI
- **Bilingual UI** — full Vietnamese and English interface with one-click toggle
- **Dark / Light theme**

---

## Requirements

- Windows 10 / 11 (x64)
- .NET 8 Desktop Runtime ([download](https://dotnet.microsoft.com/en-us/download/dotnet/8.0))
- A GitHub account with a repository enabled for GitHub Pages, **or** an FTP server

---

## Quick Start

### 1 — Set up GitHub Pages (recommended, free)

1. Create a GitHub repository (e.g. `yourusername/yourusername.github.io` or any repo).
2. Go to the repository **Settings → Pages** and set the source to the `main` branch.
3. Add an empty file named `.nojekyll` to the root of the repository. This tells GitHub Pages to serve files directly without Jekyll processing.

   You can create it via the GitHub web interface:  
   **Add file → Create new file → name it `.nojekyll` → commit**.

4. Create a **Personal Access Token (PAT)**:
   - Go to **github.com → Settings → Developer Settings → Personal access tokens → Tokens (classic)**
   - Click **Generate new token (classic)**
   - Set a note (e.g. `FbLinkTool`), choose an expiry (90 days recommended), and tick the **`repo`** scope
   - Click **Generate token** and copy the token — you will only see it once

### 2 — Configure the app

1. Open **FB Link Tool** and go to **Upload Settings**
2. Enable **"Use GitHub Pages"**
3. Fill in:
   - **GitHub Token** — paste the PAT you created above
   - **Repository** — enter as `owner/repo` (e.g. `ThanhNguyenVN93/ThanhNguyenVN93.github.io`)
   - **Remote base dir** — the folder inside the repo where links will be stored (e.g. `go`)
   - **Base URL** — the public URL that corresponds to that folder (e.g. `https://thanhnguyenvn93.github.io/go`)
4. Click **Test Connection** to verify, then **Save Settings**

### 3 — Create a link

1. Go to **Create Link**
2. Paste the original URL into the **Post URL** field and click elsewhere — the app will automatically fetch the title, description, and thumbnail image
3. Edit the title or description if needed
4. Optionally set a custom slug, or leave it blank for a random 6-character slug
5. Click **✨ Create & Upload**

The app will:
- Download and re-host the thumbnail image
- Generate a static HTML page with correct Open Graph tags
- Upload both files to GitHub Pages via the API
- Wait for GitHub Pages to deploy (typically 30 s – 2 min on first deploy)
- Copy the short link to your clipboard automatically

### 4 — Share on Facebook

Paste the generated link into a Facebook post. The thumbnail, title, and description will appear correctly because the image is served from your own domain with no hotlink restrictions.

**If Facebook shows stale cache:** go to [developers.facebook.com/tools/debug](https://developers.facebook.com/tools/debug), paste the link, and click **Scrape Again**.

---

## FTP Setup (optional)

If you prefer to use your own hosting instead of GitHub Pages:

1. In **Upload Settings**, leave the **"Use GitHub Pages"** checkbox unchecked
2. Fill in the FTP section:
   - **FTP Host** — your server hostname (e.g. `ftp.example.com`)
   - **FTP Username / Password**
   - **Remote base dir** — the directory on the server (e.g. `/public_html/go`)
   - **Use FTPS** — recommended if your server supports it
   - **Base URL** — the public URL that maps to the base dir (e.g. `https://example.com/go`)
3. Save Settings and create links as normal

---

## Link History

The **Link History** tab lists every link you have created.

| Button | Action |
|---|---|
| Copy Link | Copies the public short link to clipboard |
| Open Browser | Opens the link in your default browser |
| FB Debugger | Opens the Facebook Sharing Debugger for the link |
| Delete | Removes the files from GitHub Pages / FTP **and** the local history |

---

## How It Works

```
You paste a URL
      │
      ▼
App fetches og:title, og:description, og:image from the source page
      │
      ▼
Image is downloaded to a temp folder
      │
      ▼
Static HTML is generated with:
  • og:title / og:description / og:image (absolute URL)
  • JavaScript redirect to the original URL after 1 second
      │
      ▼
HTML + image are uploaded to GitHub Pages (or FTP) under:
  {base_url}/{slug}/index.html
  {base_url}/{slug}/{image.jpg}
      │
      ▼
App polls the URL until GitHub Pages deploys (or FTP is live)
      │
      ▼
Short link is copied to clipboard
      │
      ▼
You paste the short link on Facebook → Facebook crawler reads
the static page → sees correct OG tags + accessible image
→ shows the thumbnail correctly
```

---

## Tips

- **Image size** — use images ≥ 1200 × 630 px for Facebook to display a large thumbnail card
- **Hotlink protection** — if the source site blocks image downloads, use the **Browse…** button to select a local image file instead
- **Token expiry** — GitHub PATs expire (90-day expiry recommended). Renew the token and update it in Settings before it expires
- **GitHub Pages first deploy** — the very first deploy of a new repository can take 1–3 minutes. The app waits automatically and notifies you when the link is live
- **Custom slug** — you can type a custom slug (letters, numbers, hyphens, underscores) or leave it blank for a random 6-character slug

---

## CLI Usage

You can create a quick redirect shortlink directly from the command line (even while the GUI tray app is running):

```powershell
FbLinkTool.exe "https:/ /example . com/article"
```

The CLI will strip whitespace, validate the host and liveness (DNS + HTTP `HEAD`), generate a random 6-character slug, upload a minimal redirect page using your saved GitHub Pages / FTP configuration, record it in Link History, and copy the shortlink to your clipboard.

---

## Security

- The GitHub token and FTP password are encrypted with **Windows DPAPI** (`DataProtectionScope.CurrentUser`) before being saved to `%AppData%\FbLinkTool\settings.json`
- Only the same Windows user account on the same machine can decrypt the credentials
- Sharing the application binary does **not** expose your token or password — credentials are never embedded in the executable

---

## Build from Source

```powershell
git clone https://github.com/ThanhNguyenVN93/FbLinkTool.git
cd FbLinkTool
dotnet build -c Release
```

**Requirements:** .NET 8 SDK, Windows

---

## License

MIT License — see [LICENSE](LICENSE) for details.
