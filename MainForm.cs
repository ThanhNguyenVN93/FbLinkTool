using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using FbLinkTool.Models;
using FbLinkTool.Services;
using Guna.UI2.WinForms;

namespace FbLinkTool;

public class MainForm : Form
{
    [DllImport("user32.dll")]
    private static extern int SendMessage(IntPtr hWnd, int wMsg, bool wParam, int lParam);
    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, int fsModifiers, int vk);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    private const int WM_SETREDRAW = 0x000B;
    private const int WS_EX_COMPOSITED = 0x02000000;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_COMPOSITED;
            return cp;
        }
    }
    private const int WM_HOTKEY = 0x0312;
    private const int HOTKEY_ID = 9001;

    // ---- State ----
    private bool _isDark;
    private string _lang = "vi";
    private LocalSyncServer? _syncServer;

    // ---- Theme colors (computed from _isDark) ----
    private Color C_Bg => _isDark ? Color.FromArgb(0x0F, 0x17, 0x2A) : Color.FromArgb(0xF1, 0xF5, 0xF9);
    private Color C_Sidebar => _isDark ? Color.FromArgb(0x1E, 0x29, 0x3B) : Color.White;
    private Color C_SidebarHover => _isDark ? Color.FromArgb(0x33, 0x44, 0x63) : Color.FromArgb(0xF1, 0xF5, 0xF9);
    private Color C_SidebarActive => _isDark ? Color.FromArgb(0x1E, 0x40, 0x6E) : Color.FromArgb(0xDB, 0xEA, 0xFE);
    private Color C_SidebarText => _isDark ? Color.FromArgb(0xCB, 0xD5, 0xE1) : Color.FromArgb(0x64, 0x74, 0x8B);
    private Color C_SidebarTextActive => _isDark ? Color.White : Color.FromArgb(0x1D, 0x4E, 0xD8);
    private Color C_SidebarBorder => _isDark ? Color.FromArgb(0x33, 0x44, 0x63) : Color.FromArgb(0xE2, 0xE8, 0xF0);
    private Color C_Card => _isDark ? Color.FromArgb(0x1E, 0x29, 0x3B) : Color.White;
    private Color C_Border => _isDark ? Color.FromArgb(0x33, 0x44, 0x63) : Color.FromArgb(0xE2, 0xE8, 0xF0);
    private Color C_InputBg => _isDark ? Color.FromArgb(0x0F, 0x17, 0x2A) : Color.White;
    private Color C_Text => _isDark ? Color.FromArgb(0xF1, 0xF5, 0xF9) : Color.FromArgb(0x1E, 0x29, 0x3B);
    private Color C_TextSec => _isDark ? Color.FromArgb(0x94, 0xA3, 0xB8) : Color.FromArgb(0x64, 0x74, 0x8B);
    private Color C_TextMuted => _isDark ? Color.FromArgb(0x64, 0x74, 0x8B) : Color.FromArgb(0x94, 0xA3, 0xB8);
    private static readonly Color C_Accent = Color.FromArgb(0x38, 0x82, 0xF6);
    private static readonly Color C_AccentHover = Color.FromArgb(0x2B, 0x6C, 0xB0);
    private static readonly Color C_Danger = Color.FromArgb(0xEF, 0x44, 0x44);
    private Color C_DangerSoft => _isDark ? Color.FromArgb(0x45, 0x1A, 0x1A) : Color.FromArgb(0xFE, 0xE2, 0xE2);
    private Color C_NoteBg => _isDark ? Color.FromArgb(0x17, 0x24, 0x3B) : Color.FromArgb(0xF0, 0xF9, 0xFF);
    private Color C_GridHeaderBg => _isDark ? Color.FromArgb(0x17, 0x24, 0x3B) : Color.FromArgb(0xF8, 0xFA, 0xFC);
    private Color C_SelectionBg => _isDark ? Color.FromArgb(0x1E, 0x40, 0x6E) : Color.FromArgb(0xDB, 0xEA, 0xFE);

    // ---- Language ----
    private static readonly Dictionary<string, Dictionary<string, string>> Strings = new()
    {
        ["vi"] = new()
        {
            ["menu"] = "MENU",
            ["nav_create"] = "\U0001F517  Tạo link mới",
            ["nav_settings"] = "⚙️  Cấu hình Upload",
            ["nav_history"] = "\U0001F4CB  Lịch sử link",
            ["nav_help"] = "❓  Hướng dẫn",
            ["brand_sub"] = "Rút gọn link an toàn",
            ["create_title"] = "\U0001F517  Tạo link chia sẻ có preview ảnh",
            ["create_sub"] = "Điền thông tin bên dưới. Ảnh sẽ được tải về và tự host trên domain của bạn, đảm bảo Facebook luôn hiển thị thumbnail.",
            ["field_url"] = "URL bài viết *",
            ["field_title"] = "Tiêu đề (og:title)",
            ["field_desc"] = "Mô tả ngắn",
            ["field_image"] = "Ảnh (URL hoặc file)",
            ["field_slug"] = "Slug (để trống = tự sinh)",
            ["btn_browse"] = "Chọn ảnh...",
            ["btn_random"] = "Ngẫu nhiên",
            ["btn_create"] = "✨  Tạo và Upload",
            ["status_ready"] = "✅  Sẵn sàng tạo link.",
            ["settings_title"] = "⚙️  Cấu hình Upload",
            ["settings_sub"] = "Chọn phương thức upload: GitHub Pages (miễn phí) hoặc FTP. Thông tin được mã hoá bằng DPAPI.",
            ["field_startup"] = "  Khởi động cùng Windows",
            ["field_start_minimized"] = "     ↳  Thu nhỏ vào tray khi khởi động",
            ["field_use_github"] = "  Dùng GitHub Pages (thay vì FTP)",
            ["gh_section"] = "— GitHub Pages —",
            ["field_gh_token"] = "GitHub Token (PAT)",
            ["field_gh_repo"] = "Repository (owner/repo)",
            ["ftp_section"] = "— FTP —",
            ["field_host"] = "FTP Host",
            ["field_user"] = "FTP Username",
            ["field_pass"] = "FTP Password",
            ["field_dir"] = "Thư mục gốc (vd: /go)",
            ["field_ssl"] = "  Sử dụng FTPS (khuyến nghị)",
            ["field_baseurl"] = "Base URL public",
            ["field_fb_token"] = "FB App Token (tùy chọn)",
            ["preview_label"] = "Xem trước thẻ Facebook",
            ["btn_save"] = "\U0001F4BE  Lưu cấu hình",
            ["btn_test_gh"] = "\U0001F50D  Test kết nối",
            ["note_security"] = "\U0001F512 Token/mật khẩu được mã hoá bằng DPAPI, chỉ máy và tài khoản Windows này đọc được.\n\n\U0001F4C1 Thư mục gốc chỉ cần file tĩnh (HTML/ảnh), không cần PHP.",
            ["msg_no_config"] = "Vui lòng cấu hình GitHub hoặc FTP ở tab Cấu hình trước.",
            ["msg_gh_ok"] = "Kết nối GitHub thành công!",
            ["msg_gh_fail"] = "Không kết nối được repo. Kiểm tra token và tên repo.",
            ["status_upload_gh"] = "\U0001F4E4  Đang upload lên GitHub Pages...",
            ["history_title"] = "\U0001F4CB  Lịch sử link đã tạo",
            ["history_sub"] = "Quản lý tất cả link đã tạo. Chọn 1 dòng rồi thao tác.",
            ["btn_copy"] = "\U0001F4CB  Copy link",
            ["btn_open"] = "\U0001F310  Mở trình duyệt",
            ["btn_debug"] = "\U0001F50D  FB Debugger",
            ["btn_delete"] = "\U0001F5D1️  Xoá",
            ["col_slug"] = "Slug",
            ["col_link"] = "Link công khai",
            ["col_target"] = "URL đích",
            ["col_date"] = "Ngày tạo",
            ["msg_saved"] = "Đã lưu cấu hình thành công!",
            ["msg_info"] = "Thông báo",
            ["msg_err"] = "Lỗi",
            ["msg_url_invalid"] = "URL bài viết không hợp lệ (phải bắt đầu bằng http:// hoặc https://).",
            ["msg_no_ftp"] = "Vui lòng cấu hình GitHub hoặc FTP ở tab Cấu hình trước.",
            ["msg_no_ftp_title"] = "Thiếu cấu hình",
            ["msg_slug_exists"] = "Slug đã tồn tại, vui lòng chọn slug khác.",
            ["msg_url_exists_title"] = "URL đã tồn tại",
            ["msg_url_exists"] = "URL đích này đã có link: {0}\n\nBạn có muốn tiếp tục tạo link mới không?\n(Chọn No để copy link đã có)",
            ["status_img"] = "⏳  Đang xử lý ảnh...",
            ["status_upload"] = "\U0001F4E4  Đang upload lên host...",
            ["status_done"] = "✅  Xong! Đã copy link: ",
            ["status_error"] = "❌  Có lỗi xảy ra.",
            ["status_copied"] = "✅  Đã copy link!",
            ["confirm_delete"] = "Xoá link \"{0}\" khỏi host và lịch sử?",
            ["confirm_title"] = "Xác nhận xoá",
            ["status_deleting"] = "\U0001F5D1️  Đang xoá trên host...",
            ["status_deleted"] = "✅  Đã xoá thành công.",
            ["status_del_err"] = "❌  Lỗi khi xoá.",
            ["status_checking_url"] = "⏳  Đang kiểm tra link đích...",
            ["msg_url_dead_title"] = "Link đích không phản hồi",
            ["msg_url_dead"] = "Không thể truy cập URL đích: {0}\n\nBạn vẫn muốn tiếp tục tạo shortlink không?",
        },
        ["en"] = new()
        {
            ["menu"] = "MENU",
            ["nav_create"] = "\U0001F517  Create Link",
            ["nav_settings"] = "⚙️  Upload Settings",
            ["nav_history"] = "\U0001F4CB  Link History",
            ["nav_help"] = "❓  Help",
            ["brand_sub"] = "Preview-safe short links",
            ["create_title"] = "\U0001F517  Create a shareable link with image preview",
            ["create_sub"] = "Fill in the details below. Images will be downloaded and self-hosted on your domain to ensure Facebook always displays the thumbnail.",
            ["field_url"] = "Post URL *",
            ["field_title"] = "Title (og:title)",
            ["field_desc"] = "Short description",
            ["field_image"] = "Image (URL or file)",
            ["field_slug"] = "Slug (leave empty = auto)",
            ["btn_browse"] = "Browse...",
            ["btn_random"] = "Random",
            ["btn_create"] = "✨  Create & Upload",
            ["status_ready"] = "✅  Ready to create link.",
            ["settings_title"] = "⚙️  Upload Configuration",
            ["settings_sub"] = "Choose upload method: GitHub Pages (free) or FTP. Credentials are encrypted with DPAPI.",
            ["field_startup"] = "  Start with Windows",
            ["field_start_minimized"] = "     ↳  Start minimized to tray",
            ["field_use_github"] = "  Use GitHub Pages (instead of FTP)",
            ["gh_section"] = "— GitHub Pages —",
            ["field_gh_token"] = "GitHub Token (PAT)",
            ["field_gh_repo"] = "Repository (owner/repo)",
            ["ftp_section"] = "— FTP —",
            ["field_host"] = "FTP Host",
            ["field_user"] = "FTP Username",
            ["field_pass"] = "FTP Password",
            ["field_dir"] = "Remote base dir (e.g. /go)",
            ["field_ssl"] = "  Use FTPS (recommended)",
            ["field_baseurl"] = "Public Base URL",
            ["field_fb_token"] = "FB App Token (optional)",
            ["preview_label"] = "Facebook Card Preview",
            ["btn_save"] = "\U0001F4BE  Save Settings",
            ["btn_test_gh"] = "\U0001F50D  Test Connection",
            ["note_security"] = "\U0001F512 Token/password is encrypted via DPAPI — only this Windows user on this machine can decrypt it.\n\n\U0001F4C1 The remote directory only needs to serve static files (HTML/images). No PHP required.",
            ["msg_no_config"] = "Please configure GitHub or FTP in the Upload Settings tab first.",
            ["msg_gh_ok"] = "GitHub connection successful!",
            ["msg_gh_fail"] = "Cannot connect to repo. Check your token and repo name.",
            ["status_upload_gh"] = "\U0001F4E4  Uploading to GitHub Pages...",
            ["history_title"] = "\U0001F4CB  Link History",
            ["history_sub"] = "Manage all created links. Select a row to take action.",
            ["btn_copy"] = "\U0001F4CB  Copy Link",
            ["btn_open"] = "\U0001F310  Open Browser",
            ["btn_debug"] = "\U0001F50D  FB Debugger",
            ["btn_delete"] = "\U0001F5D1️  Delete",
            ["col_slug"] = "Slug",
            ["col_link"] = "Public Link",
            ["col_target"] = "Target URL",
            ["col_date"] = "Created",
            ["msg_saved"] = "Settings saved successfully!",
            ["msg_info"] = "Info",
            ["msg_err"] = "Error",
            ["msg_url_invalid"] = "Invalid post URL (must start with http:// or https://).",
            ["msg_no_ftp"] = "Please configure GitHub or FTP in the Upload Settings tab first.",
            ["msg_no_ftp_title"] = "Missing configuration",
            ["msg_slug_exists"] = "This slug already exists. Please choose a different one.",
            ["msg_url_exists_title"] = "URL already exists",
            ["msg_url_exists"] = "This target URL already has a link: {0}\n\nDo you want to create a new link anyway?\n(Select No to copy the existing link)",
            ["status_img"] = "⏳  Processing image...",
            ["status_upload"] = "\U0001F4E4  Uploading to host via FTP...",
            ["status_done"] = "✅  Done! Link copied: ",
            ["status_error"] = "❌  An error occurred.",
            ["status_copied"] = "✅  Link copied!",
            ["confirm_delete"] = "Delete link \"{0}\" from host and local history?",
            ["confirm_title"] = "Confirm Delete",
            ["status_deleting"] = "\U0001F5D1️  Deleting from host...",
            ["status_deleted"] = "✅  Deleted successfully.",
            ["status_del_err"] = "❌  Error while deleting.",
            ["status_checking_url"] = "⏳  Checking target URL...",
            ["msg_url_dead_title"] = "Target URL unreachable",
            ["msg_url_dead"] = "Target URL check failed: {0}\n\nDo you want to create the shortlink anyway?",
        },
    };

    private string L(string key) => Strings[_lang].TryGetValue(key, out var v) ? v : key;

    // ---- Data ----
    private readonly LinkStore _store;
    private AppSettings _settings;

    // ---- Tray ----
    private readonly NotifyIcon _trayIcon = new();
    private bool _forceClose;
    private bool _startMinimized;
    private ToolStripMenuItem? _trayMenuStartup;

    // ---- Controls (reused across rebuilds) ----
    private readonly Guna2TextBox _txtTargetUrl = new();
    private readonly Guna2TextBox _txtTitle = new();
    private readonly Guna2TextBox _txtDescription = new();
    private readonly Guna2TextBox _txtImageSource = new();
    private readonly Guna2TextBox _txtSlug = new();
    private readonly Guna2TextBox _txtUtmCampaign = new();
    private readonly Guna2CheckBox _chkExpiry = new();
    private readonly DateTimePicker _dtpExpiry = new();
    private readonly ComboBox _cmbDelay = new();
    private readonly Guna2CheckBox _chkCleanUrl = new();
    private readonly Guna2CheckBox _chkQuickRedirect = new();
    private readonly Guna2TextBox _txtHistorySearch = new();
    private string? _editingSlug;
    private readonly Guna2TextBox _txtFtpHost = new();
    private readonly Guna2TextBox _txtFtpUser = new();
    private readonly Guna2TextBox _txtFtpPass = new();
    private readonly Guna2TextBox _txtRemoteDir = new();
    private readonly Guna2TextBox _txtBaseUrl = new();
    private readonly Guna2CheckBox _chkUseSsl = new();
    private readonly Guna2CheckBox _chkUseGitHub = new();
    private readonly Guna2CheckBox _chkStartWithWindows = new();
    private readonly Guna2CheckBox _chkStartMinimized = new();
    private readonly Guna2TextBox _txtGitHubToken = new();
    private readonly Guna2TextBox _txtGitHubRepo = new();
    private readonly Guna2CheckBox _chkGhExpiry = new();
    private readonly DateTimePicker _dtpGhExpiry = new();
    private readonly Guna2TextBox _txtFbAppToken = new();
    private readonly Guna2TextBox _txtAnalyticsId = new();
    private readonly PictureBox _picPreview = new();
    private readonly Label _lblPreviewDomain = new();
    private readonly Label _lblPreviewTitle = new();
    private readonly Label _lblPreviewDesc = new();
    private readonly Guna2Button _btnCreate = new();
    private readonly Guna2Button _btnBulk = new();
    private readonly Guna2Button _btnSaveSettings = new();
    private readonly Guna2Button _btnTestGitHub = new();
    private readonly Guna2DataGridView _grid = new();
    private readonly Guna2ProgressBar _progress = new();
    private readonly Label _lblStatus = new();
    private readonly Guna2Panel _resultPanel = new();
    private readonly Label _lblResultLink = new();
    private readonly Guna2Button _btnResultCopy = new();
    private readonly Guna2Button _btnResultOpen = new();
    private string _lastCreatedLink = "";
    private readonly ToolTip _tip = new() { AutoPopDelay = 8000, InitialDelay = 400, ReshowDelay = 200, ShowAlways = true };
    private readonly List<(Control Control, string Text)> _pendingTips = new();

    // ---- Layout state ----
    private readonly Panel _root = new() { Dock = DockStyle.Fill };
    private readonly List<Panel> _pages = new();
    private readonly List<Guna2Button> _navButtons = new();
    private bool _eventsAttached;
    private int _currentPage;

    public MainForm(bool startMinimized = false)
    {
        _startMinimized = startMinimized;
        if (_startMinimized)
        {
            WindowState = FormWindowState.Minimized;
            ShowInTaskbar = false;
        }
        Text = "FB Link Tool";
        Width = 1180;
        Height = 760;
        MinimumSize = new Size(1080, 680);
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 10F);
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);

        // App icon
        Icon = LoadAppIcon();

        _settings = SecureConfig.Load();
        _isDark = _settings.IsDarkMode;
        _lang = _settings.Language is "en" or "vi" ? _settings.Language : "vi";
        var localDataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FbLinkTool");
        _store = new LinkStore(Path.Combine(localDataDir, "links.json"));
        _syncServer = new LocalSyncServer(_store, () =>
        {
            try { if (!IsDisposed && IsHandleCreated) BeginInvoke(ReloadHistory); } catch { }
        });
        _syncServer.Start();
        try { ExtensionExtractor.ExtractToAppData(); } catch { }

        Controls.Add(_root);
        BuildUi();
        AttachEvents();
        LoadSettingsIntoUi();
        ReloadHistory();
        SelectPage(0);
        InitTrayIcon();

        // First run: auto-enable startup with Windows; if already enabled, sync current exe path
        if (_settings.StartWithWindows == null)
        {
            _settings.StartWithWindows = true;
            StartupService.SetEnabled(true, _settings.StartMinimized);
            SecureConfig.Save(_settings);
        }
        else if (_settings.StartWithWindows == true)
        {
            StartupService.SetEnabled(true, _settings.StartMinimized);
        }

        _ = StartupUpdateCheckAsync();
        CheckGitHubTokenExpiry();
    }

    private static Icon LoadAppIcon()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "Resources", "app.ico");
        if (File.Exists(iconPath))
            return new Icon(iconPath);
        try
        {
            var exe = Environment.ProcessPath ?? Application.ExecutablePath;
            if (!string.IsNullOrEmpty(exe) && File.Exists(exe))
                return Icon.ExtractAssociatedIcon(exe) ?? SystemIcons.Application;
        }
        catch { }
        return SystemIcons.Application;
    }

    private void InitTrayIcon()
    {
        _trayIcon.Icon = Icon ?? LoadAppIcon();
        _trayIcon.Text = "FB Link Tool";
        _trayIcon.Visible = true;

        var menu = new ContextMenuStrip();
        var miOpen = new ToolStripMenuItem("Open FB Link Tool");
        miOpen.Font = new Font(miOpen.Font, FontStyle.Bold);
        miOpen.Click += (_, _) => { ShowInTaskbar = true; Show(); WindowState = FormWindowState.Normal; Activate(); };

        var miQuick = new ToolStripMenuItem("Quick Create from Clipboard (Ctrl+Shift+L)");
        miQuick.Click += (_, _) =>
        {
            ShowInTaskbar = true; Show(); WindowState = FormWindowState.Normal; Activate(); SelectPage(0);
            try
            {
                if (Clipboard.ContainsText())
                {
                    var clip = Clipboard.GetText().Trim();
                    if (clip.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                        clip.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        _txtTargetUrl.Text = clip;
                        TxtTargetUrl_Leave(null, EventArgs.Empty);
                    }
                }
            }
            catch { }
        };

        var miCopyLast = new ToolStripMenuItem("Copy Latest Link");
        miCopyLast.Click += (_, _) =>
        {
            var last = _store.Load().FirstOrDefault();
            if (last != null)
            {
                try { Clipboard.SetText(last.PublicLink); } catch { }
                _trayIcon.ShowBalloonTip(2500, "FB Link Tool", $"Copied: {last.PublicLink}", ToolTipIcon.Info);
            }
        };

        var miExtFolder = new ToolStripMenuItem("Open Extension Folder");
        miExtFolder.Click += (_, _) =>
        {
            try
            {
                var dir = ExtensionExtractor.ExtractToAppData();
                System.Diagnostics.Process.Start("explorer.exe", dir);
            }
            catch { }
        };

        var miCheck = new ToolStripMenuItem("Check for Updates...");
        miCheck.Click += async (_, _) => await CheckForUpdatesAsync(silent: false);

        var miStartup = new ToolStripMenuItem("Start with Windows")
        {
            CheckOnClick = true,
            Checked = _settings.StartWithWindows == true,
        };
        miStartup.CheckedChanged += (_, _) =>
        {
            _settings.StartWithWindows = miStartup.Checked;
            StartupService.SetEnabled(miStartup.Checked, _settings.StartMinimized);
            SecureConfig.Save(_settings);
            _chkStartWithWindows.Checked = miStartup.Checked;
            _chkStartMinimized.Enabled = miStartup.Checked;
        };
        _trayMenuStartup = miStartup;

        var miExit = new ToolStripMenuItem("Exit");
        miExit.Click += (_, _) => { _forceClose = true; _trayIcon.Visible = false; Application.Exit(); };

        menu.Items.Add(miOpen);
        menu.Items.Add(miQuick);
        menu.Items.Add(miCopyLast);
        menu.Items.Add(miExtFolder);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(miStartup);
        menu.Items.Add(miCheck);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(miExit);
        _trayIcon.ContextMenuStrip = menu;

        _trayIcon.DoubleClick += (_, _) => { ShowInTaskbar = true; Show(); WindowState = FormWindowState.Normal; Activate(); };
        _trayIcon.BalloonTipClicked += TrayBalloon_Clicked;
    }

    private ReleaseInfo? _pendingRelease;

    private void TrayBalloon_Clicked(object? sender, EventArgs e)
    {
        if (_pendingRelease == null) return;
        var rel = _pendingRelease;
        ShowInTaskbar = true; Show(); WindowState = FormWindowState.Normal; Activate();
        using var dlg = new UpdateForm(rel);
        dlg.ShowDialog(this);
    }

    private async Task StartupUpdateCheckAsync()
    {
        await Task.Delay(5000); // Wait for app to fully load
        await CheckForUpdatesAsync(silent: true);
    }

    private async Task CheckForUpdatesAsync(bool silent)
    {
        if (!silent)
            _lblStatus.Text = "⏳  Checking for updates...";

        var release = await UpdateService.GetLatestReleaseAsync();

        if (release == null)
        {
            if (!silent)
                _lblStatus.Text = $"✅  You're up to date (v{UpdateService.CurrentVersion}).";
            return;
        }

        _pendingRelease = release;

        if (!silent)
        {
            using var dlg = new UpdateForm(release);
            dlg.ShowDialog(this);
            return;
        }

        // Silent: show tray balloon
        _trayIcon.BalloonTipTitle = "FB Link Tool Update Available";
        _trayIcon.BalloonTipText = $"Version {release.LatestVersion} is ready. Click to update.";
        _trayIcon.BalloonTipIcon = ToolTipIcon.Info;
        _trayIcon.ShowBalloonTip(8000);
    }

    protected override void SetVisibleCore(bool value)
    {
        if (_startMinimized && !IsHandleCreated)
        {
            CreateHandle();
            value = false;
            _startMinimized = false;
            _trayIcon.BalloonTipTitle = "FB Link Tool";
            _trayIcon.BalloonTipText = _lang == "vi"
                ? "Đang chạy nền. Nhấp đúp vào biểu tượng để mở."
                : "Running in tray. Double-click the icon to open.";
            _trayIcon.BalloonTipIcon = ToolTipIcon.Info;
            _trayIcon.ShowBalloonTip(4000);
        }
        base.SetVisibleCore(value);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (WindowState == FormWindowState.Minimized)
            Hide();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!_forceClose && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
            _trayIcon.BalloonTipTitle = "FB Link Tool";
            _trayIcon.BalloonTipText = "Still running. Right-click the tray icon to exit.";
            _trayIcon.BalloonTipIcon = ToolTipIcon.None;
            _trayIcon.ShowBalloonTip(3000);
            return;
        }
        _syncServer?.Dispose();
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _tip.Dispose();
        UnregisterHotKey(Handle, HOTKEY_ID);
        base.OnFormClosing(e);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Ctrl + Shift + L (MOD_CONTROL = 2, MOD_SHIFT = 4)
        RegisterHotKey(Handle, HOTKEY_ID, 2 | 4, (int)Keys.L);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID)
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
            SelectPage(0);
            try
            {
                if (string.IsNullOrWhiteSpace(_txtTargetUrl.Text) && Clipboard.ContainsText())
                {
                    var clip = Clipboard.GetText().Trim();
                    if (clip.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                        clip.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        _txtTargetUrl.Text = clip;
                        TxtTargetUrl_Leave(null, EventArgs.Empty);
                    }
                }
            }
            catch { }
        }
        base.WndProc(ref m);
    }

    // =========================================================
    // UI Build / Rebuild
    // =========================================================

    private void RebuildUi()
    {
        _currentPage = _pages.FindIndex(p => p.Visible);
        if (_currentPage < 0) _currentPage = 0;

        SendMessage(Handle, WM_SETREDRAW, false, 0);
        try
        {
            SuspendLayout();
            _root.SuspendLayout();

            _tip.RemoveAll();
            _pendingTips.Clear();
            _root.Controls.Clear();
            _pages.Clear();
            _navButtons.Clear();

            BuildUi();
            LoadSettingsIntoUi();
            ReloadHistory();
            SelectPage(_currentPage);

            _root.ResumeLayout(true);
            ResumeLayout(true);
        }
        finally
        {
            SendMessage(Handle, WM_SETREDRAW, true, 0);
            Invalidate(true);
            Update();
        }
    }

    private void BuildUi()
    {
        BackColor = C_Bg;
        _root.BackColor = C_Bg;

        // ========== Sidebar ==========
        var sidebar = new Guna2Panel
        {
            Dock = DockStyle.Left,
            Width = 220,
            FillColor = C_Sidebar,
        };
        sidebar.Paint += (_, e) =>
        {
            using var pen = new Pen(C_SidebarBorder);
            e.Graphics.DrawLine(pen, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
        };

        // -- Footer (add first, Dock.Bottom) --
        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 70,
            BackColor = Color.Transparent,
            Padding = new Padding(16, 8, 16, 10),
        };

        var footerVer = new Label
        {
            Text = "v1.0  ·  .NET 8",
            Dock = DockStyle.Bottom,
            ForeColor = C_TextMuted,
            Font = new Font("Segoe UI", 8F),
            TextAlign = ContentAlignment.MiddleLeft,
            Height = 18,
            BackColor = Color.Transparent,
        };

        var footerFlow = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 36,
            FlowDirection = FlowDirection.LeftToRight,
            BackColor = Color.Transparent,
            Padding = new Padding(0, 0, 0, 4),
        };

        var sidebarBtnFill = _isDark ? Color.FromArgb(0x33, 0x44, 0x63) : Color.FromArgb(0xF1, 0xF5, 0xF9);
        var sidebarBtnText = _isDark ? Color.FromArgb(0xCB, 0xD5, 0xE1) : Color.FromArgb(0x64, 0x74, 0x8B);

        var btnTheme = new Guna2Button
        {
            Text = _isDark ? "☀  Light" : "\U0001F319  Dark",
            Width = 100, Height = 32,
            FillColor = sidebarBtnFill,
            ForeColor = sidebarBtnText,
            BorderRadius = 8,
            Font = new Font("Segoe UI", 8.5F),
            Cursor = Cursors.Hand,
            Margin = new Padding(0, 0, 6, 0),
        };
        btnTheme.HoverState.FillColor = C_Accent;
        btnTheme.HoverState.ForeColor = Color.White;
        btnTheme.Click += (_, _) => { _isDark = !_isDark; _settings.IsDarkMode = _isDark; SecureConfig.Save(_settings); RebuildUi(); };

        var btnLang = new Guna2Button
        {
            Text = _lang == "vi" ? "EN" : "VI",
            Width = 56, Height = 32,
            FillColor = sidebarBtnFill,
            ForeColor = sidebarBtnText,
            BorderRadius = 8,
            Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
            Cursor = Cursors.Hand,
        };
        btnLang.HoverState.FillColor = C_Accent;
        btnLang.HoverState.ForeColor = Color.White;
        btnLang.Click += (_, _) => { _lang = _lang == "vi" ? "en" : "vi"; _settings.Language = _lang; SecureConfig.Save(_settings); RebuildUi(); };

        footerFlow.Controls.Add(btnTheme);
        footerFlow.Controls.Add(btnLang);

        footer.Controls.Add(footerFlow);
        footer.Controls.Add(footerVer);
        sidebar.Controls.Add(footer);

        // -- Nav (add second, Dock.Top) --
        var navHost = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            Padding = new Padding(16, 16, 16, 0),
            BackColor = Color.Transparent,
        };
        var navLabel = new Label
        {
            Text = L("menu"),
            Font = new Font("Segoe UI", 8F, FontStyle.Bold),
            ForeColor = C_TextMuted,
            AutoSize = true,
            Margin = new Padding(6, 0, 0, 10),
        };
        navHost.Controls.Add(navLabel);

        var navCreate = CreateNavButton(L("nav_create"));
        var navSettings = CreateNavButton(L("nav_settings"));
        var navHistory = CreateNavButton(L("nav_history"));
        var navHelp = CreateNavButton(L("nav_help"));
        navHost.Controls.Add(navCreate);
        navHost.Controls.Add(navSettings);
        navHost.Controls.Add(navHistory);
        navHost.Controls.Add(navHelp);
        _navButtons.AddRange(new[] { navCreate, navSettings, navHistory, navHelp });

        for (int i = 0; i < _navButtons.Count; i++)
        {
            int idx = i;
            _navButtons[i].Click += (_, _) => SelectPage(idx);
        }
        sidebar.Controls.Add(navHost);

        // -- Brand header (add last, Dock.Top → ends up at very top) --
        sidebar.Controls.Add(BuildBrandHeader());

        // ========== Content area ==========
        var contentHost = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = C_Bg,
            Padding = new Padding(20, 18, 20, 18),
        };

        var pageCreate = BuildCreatePage();
        var pageSettings = BuildSettingsPage();
        var pageHistory = BuildHistoryPage();
        var pageHelp = BuildHelpPage();

        foreach (var p in new[] { pageCreate, pageSettings, pageHistory, pageHelp })
        {
            p.Dock = DockStyle.Fill;
            contentHost.Controls.Add(p);
            _pages.Add(p);
        }

        _root.Controls.Add(contentHost);
        _root.Controls.Add(sidebar);
        ApplyTooltips();
    }

    private Panel BuildBrandHeader()
    {
        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 76,
            BackColor = Color.Transparent,
        };

        var badge = new Guna2Panel
        {
            Size = new Size(42, 42),
            Location = new Point(20, 17),
            FillColor = C_Accent,
            BorderRadius = 11,
        };
        badge.Controls.Add(new Label
        {
            Text = "FB", Dock = DockStyle.Fill,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 12F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
        });

        header.Controls.Add(badge);
        header.Controls.Add(new Label
        {
            Text = "FB Link Tool",
            Location = new Point(72, 17),
            AutoSize = true,
            Font = new Font("Segoe UI Semibold", 13F, FontStyle.Bold),
            ForeColor = C_Text,
            BackColor = Color.Transparent,
        });
        header.Controls.Add(new Label
        {
            Text = L("brand_sub"),
            Location = new Point(72, 41),
            AutoSize = true,
            Font = new Font("Segoe UI", 8.5F),
            ForeColor = C_TextMuted,
            BackColor = Color.Transparent,
        });

        header.Paint += (_, e) =>
        {
            using var pen = new Pen(C_SidebarBorder);
            e.Graphics.DrawLine(pen, 20, header.Height - 1, header.Width - 20, header.Height - 1);
        };
        return header;
    }

    private Guna2Button CreateNavButton(string text)
    {
        var btn = new Guna2Button
        {
            Text = "  " + text,
            Width = 188,
            Height = 44,
            TextAlign = HorizontalAlignment.Left,
            Margin = new Padding(0, 0, 0, 4),
            FillColor = Color.Transparent,
            ForeColor = C_SidebarText,
            BorderRadius = 10,
            Font = new Font("Segoe UI", 10F),
            Cursor = Cursors.Hand,
        };
        btn.HoverState.FillColor = C_SidebarHover;
        btn.HoverState.ForeColor = _isDark ? Color.White : C_Accent;
        return btn;
    }

    private void SelectPage(int index)
    {
        _currentPage = index;
        SendMessage(Handle, WM_SETREDRAW, false, 0);
        try
        {
            SuspendLayout();
            for (int i = 0; i < _pages.Count; i++)
            {
                bool active = i == index;
                if (active) _pages[i].Visible = true;
            }
            for (int i = 0; i < _pages.Count; i++)
            {
                bool active = i == index;
                if (!active) _pages[i].Visible = false;
                _navButtons[i].FillColor = active ? C_SidebarActive : Color.Transparent;
                _navButtons[i].ForeColor = active ? C_SidebarTextActive : C_SidebarText;
                _navButtons[i].Font = new Font("Segoe UI", 10F, active ? FontStyle.Bold : FontStyle.Regular);
            }
            ResumeLayout(true);
        }
        finally
        {
            SendMessage(Handle, WM_SETREDRAW, true, 0);
            Invalidate(true);
            Update();
        }
    }

    // ==================== Page: Create ====================

    private Panel BuildCreatePage()
    {
        var card = CreateCard();
        var outerLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 0,
            AutoSize = false,
        };

        AddHeader(outerLayout, L("create_title"), L("create_sub"));

        var splitLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 1,
            Margin = new Padding(0, 8, 0, 0),
        };
        splitLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
        splitLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
        splitLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var grpInfo = new Guna2GroupBox
        {
            Text = _lang == "vi" ? "Thông tin link" : "Link Details",
            Dock = DockStyle.Fill,
            BorderRadius = 10,
            BorderThickness = 1,
            BorderColor = C_Border,
            FillColor = C_Card,
            CustomBorderColor = C_Border,
            Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold),
            ForeColor = C_Text,
            Margin = new Padding(0, 0, 10, 0),
            Padding = new Padding(14, 42, 14, 14),
        };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            AutoSize = false,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 122));

        var btnBrowse = new Guna2Button();
        var btnRandom = new Guna2Button();

        AddFieldRow(layout, L("field_url"), _txtTargetUrl);
        AddFieldRow(layout, L("field_title"), _txtTitle);
        AddFieldRow(layout, L("field_desc"), _txtDescription);

        StyleSecondaryButton(btnBrowse, L("btn_browse"));
        btnBrowse.Click += (_, _) => BtnBrowseImage_Click(null, EventArgs.Empty);
        AddFieldRow(layout, L("field_image"), _txtImageSource, btnBrowse);

        StyleSecondaryButton(btnRandom, L("btn_random"));
        btnRandom.Click += (_, _) => _txtSlug.Text = !string.IsNullOrWhiteSpace(_txtTitle.Text) ? Slugify(_txtTitle.Text) : RandomSlug();
        AddFieldRow(layout, L("field_slug"), _txtSlug, btnRandom);

        _txtUtmCampaign.PlaceholderText = _lang == "vi" ? "Tùy chọn: tên chiến dịch (utm_campaign)" : "Optional: campaign name (utm_campaign)";
        AddFieldRow(layout, "UTM Campaign", _txtUtmCampaign);

        RegisterTip(_txtTargetUrl, _lang == "vi"
            ? "URL gốc của bài viết hoặc trang cần rút gọn. Dán vào đây — app tự lấy tiêu đề, mô tả và ảnh."
            : "Original URL of the article or page. Paste here — the app auto-fetches title, description and image.");
        RegisterTip(_txtTitle, _lang == "vi"
            ? "Tiêu đề hiển thị khi chia sẻ trên Facebook (og:title). Để trống = tự dùng title của trang gốc."
            : "Title shown when sharing on Facebook (og:title). Leave blank to use the source page's title.");
        RegisterTip(_txtDescription, _lang == "vi"
            ? "Mô tả ngắn hiển thị bên dưới tiêu đề khi chia sẻ (og:description)."
            : "Short description shown below the title when sharing (og:description).");
        RegisterTip(_txtImageSource, _lang == "vi"
            ? "URL ảnh thumbnail hoặc đường dẫn file local. App tải ảnh về và tự host — không lo bị chặn hotlink."
            : "Thumbnail image URL or local file path. The app downloads and self-hosts the image — no hotlink issues.");
        RegisterTip(btnBrowse, _lang == "vi"
            ? "Chọn file ảnh từ máy tính (JPG, PNG, WebP...)."
            : "Pick an image file from your computer (JPG, PNG, WebP...).");
        RegisterTip(_txtSlug, _lang == "vi"
            ? "Phần đường dẫn cuối URL (vd: slug → domain/slug/). Chỉ dùng a-z, 0-9, dấu - và _. Để trống = tự sinh ngẫu nhiên."
            : "URL path segment (e.g. slug → domain/slug/). Use a-z, 0-9, - and _ only. Leave blank for a random slug.");
        RegisterTip(btnRandom, _lang == "vi"
            ? "Tự sinh slug ngẫu nhiên từ tiêu đề (nếu có) hoặc 6 ký tự ngẫu nhiên."
            : "Auto-generate a slug from the title (if set) or 6 random characters.");

        // Options rows (2 clean rows so controls never clip or squeeze Column 1)
        int expRow = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var optionsPanel = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            RowCount = 2,
            Margin = new Padding(0, 4, 0, 4),
        };
        optionsPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        optionsPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        optionsPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var expFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 2, 0, 4) };
        _chkExpiry.Text = _lang == "vi" ? "  Hết hạn sau ngày:" : "  Expires after:";
        _chkExpiry.CheckedState.FillColor = C_Accent;
        _chkExpiry.ForeColor = C_Text;
        _chkExpiry.Font = new Font("Segoe UI", 9.5F);
        _chkExpiry.AutoSize = true;
        _dtpExpiry.Format = DateTimePickerFormat.Short;
        _dtpExpiry.Width = 120;
        _dtpExpiry.Enabled = _chkExpiry.Checked;
        expFlow.Controls.Add(_chkExpiry);
        expFlow.Controls.Add(_dtpExpiry);

        _cmbDelay.DropDownStyle = ComboBoxStyle.DropDownList;
        _cmbDelay.Items.AddRange(new object[] { "0s", "1s", "3s" });
        _cmbDelay.SelectedIndex = 1;
        _cmbDelay.Width = 65;
        _cmbDelay.Margin = new Padding(12, 0, 0, 0);
        expFlow.Controls.Add(new Label { Text = "Delay:", AutoSize = true, ForeColor = C_TextSec, Margin = new Padding(12, 4, 4, 0) });
        expFlow.Controls.Add(_cmbDelay);

        var flagsFlow = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 2, 0, 0) };
        _chkCleanUrl.Text = _lang == "vi" ? "  Sạch URL" : "  Clean URL";
        _chkCleanUrl.Checked = true;
        _chkCleanUrl.CheckedState.FillColor = C_Accent;
        _chkCleanUrl.ForeColor = C_Text;
        _chkCleanUrl.Font = new Font("Segoe UI", 9.5F);
        _chkCleanUrl.AutoSize = true;
        _chkCleanUrl.Margin = new Padding(0, 2, 0, 0);
        flagsFlow.Controls.Add(_chkCleanUrl);

        _chkQuickRedirect.Text = _lang == "vi" ? "  Chuyển hướng nhanh" : "  Quick Redirect";
        _chkQuickRedirect.CheckedState.FillColor = C_Accent;
        _chkQuickRedirect.ForeColor = C_Text;
        _chkQuickRedirect.Font = new Font("Segoe UI", 9.5F);
        _chkQuickRedirect.AutoSize = true;
        _chkQuickRedirect.Margin = new Padding(16, 2, 0, 0);
        flagsFlow.Controls.Add(_chkQuickRedirect);

        optionsPanel.Controls.Add(expFlow, 0, 0);
        optionsPanel.Controls.Add(flagsFlow, 0, 1);

        layout.Controls.Add(optionsPanel, 0, expRow);
        layout.SetColumnSpan(optionsPanel, 3);
        RegisterTip(_txtUtmCampaign, _lang == "vi" ? "Gắn utm_source=facebook&utm_medium=social&utm_campaign=... vào URL đích." : "Appends utm_source=facebook&utm_medium=social&utm_campaign=... to target URL.");
        RegisterTip(_chkExpiry, _lang == "vi" ? "Sau ngày này, link sẽ hiện thông báo hết hạn thay vì chuyển hướng." : "After this date, the link shows an expired notice instead of redirecting.");
        RegisterTip(_cmbDelay, _lang == "vi" ? "Thời gian chờ (giây) trước khi chuyển hướng người dùng sang URL đích." : "Delay in seconds before redirecting visitors to the target URL.");
        RegisterTip(_chkCleanUrl, _lang == "vi" ? "Tự động xóa fbclid, gclid, utm_*, s, t, si... khỏi URL đích." : "Automatically strips fbclid, gclid, utm_*, s, t, si... from target URL.");
        RegisterTip(_chkQuickRedirect, _lang == "vi" ? "Tạo trang chuyển hướng gọn nhẹ, bỏ qua lấy OG tags và ảnh thumbnail." : "Creates a minimal redirect page without scraping OG tags or uploading a thumbnail.");

        grpInfo.Controls.Add(layout);

        var grpPublish = new Guna2GroupBox
        {
            Text = _lang == "vi" ? "Xem trước & Xuất bản" : "Preview & Publish",
            Dock = DockStyle.Fill,
            BorderRadius = 10,
            BorderThickness = 1,
            BorderColor = C_Border,
            FillColor = C_Card,
            CustomBorderColor = C_Border,
            Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold),
            ForeColor = C_Text,
            Margin = new Padding(10, 0, 0, 0),
            Padding = new Padding(14, 42, 14, 14),
        };

        var rightLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
        };
        rightLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        // FB Card Preview
        var prevCard = new Guna2Panel
        {
            BorderRadius = 10,
            BorderThickness = 1,
            BorderColor = C_Border,
            FillColor = C_InputBg,
            Dock = DockStyle.Top,
            Height = 110,
            Margin = new Padding(0, 0, 0, 14),
            Padding = new Padding(10),
        };
        _picPreview.Size = new Size(130, 88);
        _picPreview.Location = new Point(10, 11);
        _picPreview.SizeMode = PictureBoxSizeMode.Zoom;
        _picPreview.BackColor = C_Bg;

        _lblPreviewDomain.Location = new Point(150, 12);
        _lblPreviewDomain.Size = new Size(prevCard.Width - 162, 16);
        _lblPreviewDomain.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _lblPreviewDomain.AutoEllipsis = true;
        _lblPreviewDomain.Font = new Font("Segoe UI", 8F);
        _lblPreviewDomain.ForeColor = C_TextMuted;

        _lblPreviewTitle.Location = new Point(150, 30);
        _lblPreviewTitle.Size = new Size(prevCard.Width - 162, 22);
        _lblPreviewTitle.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _lblPreviewTitle.Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold);
        _lblPreviewTitle.ForeColor = C_Text;
        _lblPreviewTitle.AutoEllipsis = true;

        _lblPreviewDesc.Location = new Point(150, 54);
        _lblPreviewDesc.Size = new Size(prevCard.Width - 162, 42);
        _lblPreviewDesc.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        _lblPreviewDesc.Font = new Font("Segoe UI", 8.5F);
        _lblPreviewDesc.ForeColor = C_TextSec;
        _lblPreviewDesc.AutoEllipsis = true;

        prevCard.Controls.Add(_picPreview);
        prevCard.Controls.Add(_lblPreviewDomain);
        prevCard.Controls.Add(_lblPreviewTitle);
        prevCard.Controls.Add(_lblPreviewDesc);
        rightLayout.Controls.Add(prevCard, 0, 0);

        // Status
        var statusWrap = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 1, AutoSize = true, Margin = new Padding(0, 0, 0, 8) };
        _progress.Style = ProgressBarStyle.Marquee;
        _progress.Height = 5;
        _progress.Dock = DockStyle.Top;
        _progress.Margin = new Padding(0, 0, 0, 8);
        _progress.ProgressColor = C_Accent;
        _progress.ProgressColor2 = Color.FromArgb(0x10, 0xB9, 0x81);
        _progress.BorderRadius = 3;
        _progress.Visible = false;
        _lblStatus.AutoSize = true;
        _lblStatus.ForeColor = C_TextSec;
        _lblStatus.Font = new Font("Segoe UI", 9.5F);
        _lblStatus.Text = L("status_ready");
        statusWrap.Controls.Add(_progress);
        statusWrap.Controls.Add(_lblStatus);
        rightLayout.Controls.Add(statusWrap, 0, 1);

        // Result banner (shown after a link is created)
        _resultPanel.BorderRadius = 8;
        _resultPanel.BorderThickness = 1;
        _resultPanel.BorderColor = Color.FromArgb(0x10, 0xB9, 0x81);
        _resultPanel.FillColor = Color.FromArgb(0xEC, 0xFD, 0xF5);
        _resultPanel.Dock = DockStyle.Top;
        _resultPanel.Height = 44;
        _resultPanel.Margin = new Padding(0, 0, 0, 12);
        _resultPanel.Padding = new Padding(12, 7, 10, 7);
        _resultPanel.Visible = false;

        _lblResultLink.AutoEllipsis = true;
        _lblResultLink.Dock = DockStyle.Fill;
        _lblResultLink.TextAlign = ContentAlignment.MiddleLeft;
        _lblResultLink.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        _lblResultLink.ForeColor = Color.FromArgb(0x06, 0x5F, 0x46);
        _lblResultLink.BackColor = Color.Transparent;
        _lblResultLink.Cursor = Cursors.Hand;
        _lblResultLink.Click += (_, _) => OpenUrl(_lastCreatedLink);

        _btnResultCopy.Text = "Copy";
        _btnResultCopy.BorderRadius = 6;
        _btnResultCopy.FillColor = Color.FromArgb(0x10, 0xB9, 0x81);
        _btnResultCopy.ForeColor = Color.White;
        _btnResultCopy.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        _btnResultCopy.Width = 64;
        _btnResultCopy.Dock = DockStyle.Right;
        _btnResultCopy.Margin = new Padding(6, 0, 0, 0);
        _btnResultCopy.Cursor = Cursors.Hand;
        _btnResultCopy.Click += (_, _) =>
        {
            if (string.IsNullOrEmpty(_lastCreatedLink)) return;
            try
            {
                Clipboard.SetText(_lastCreatedLink);
                _lblStatus.Text = L("status_done") + _lastCreatedLink;
            }
            catch { }
        };

        _btnResultOpen.Text = _lang == "vi" ? "Mở" : "Open";
        _btnResultOpen.BorderRadius = 6;
        _btnResultOpen.BorderThickness = 1;
        _btnResultOpen.BorderColor = Color.FromArgb(0x10, 0xB9, 0x81);
        _btnResultOpen.FillColor = Color.White;
        _btnResultOpen.ForeColor = Color.FromArgb(0x06, 0x5F, 0x46);
        _btnResultOpen.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
        _btnResultOpen.Width = 56;
        _btnResultOpen.Dock = DockStyle.Right;
        _btnResultOpen.Cursor = Cursors.Hand;
        _btnResultOpen.Click += (_, _) => OpenUrl(_lastCreatedLink);

        _resultPanel.Controls.Add(_lblResultLink);
        _resultPanel.Controls.Add(_btnResultCopy);
        _resultPanel.Controls.Add(_btnResultOpen);
        rightLayout.Controls.Add(_resultPanel, 0, 2);

        // Action buttons
        var actionWrap = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Margin = new Padding(0, 4, 0, 0) };
        StylePrimaryButton(_btnCreate, L("btn_create"));
        _btnCreate.Width = 175;
        _btnCreate.Height = 44;
        _btnCreate.Margin = new Padding(0, 0, 8, 8);
        StyleSecondaryButton(_btnBulk, _lang == "vi" ? "📦  Tạo hàng loạt" : "📦  Bulk Create");
        _btnBulk.Height = 44;
        _btnBulk.Width = 165;
        _btnBulk.Margin = new Padding(0, 0, 0, 8);
        actionWrap.Controls.Add(_btnCreate);
        actionWrap.Controls.Add(_btnBulk);
        rightLayout.Controls.Add(actionWrap, 0, 3);
        RegisterTip(_btnCreate, _lang == "vi"
            ? "Xử lý ảnh, tạo trang HTML với đầy đủ OG tags và upload lên GitHub Pages / FTP. Link được copy tự động sau khi xong."
            : "Process image, build a static HTML page with full OG tags, upload to GitHub Pages / FTP, and auto-copy the link.");
        RegisterTip(_btnBulk, _lang == "vi"
            ? "Tạo nhiều link cùng lúc từ danh sách URL (mỗi dòng 1 URL)."
            : "Create multiple links at once from a list of URLs (one per line).");

        grpPublish.Controls.Add(rightLayout);

        splitLayout.Controls.Add(grpInfo, 0, 0);
        splitLayout.Controls.Add(grpPublish, 1, 0);
        int splitRow = outerLayout.RowCount;
        outerLayout.RowCount++;
        outerLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        outerLayout.Controls.Add(splitLayout, 0, splitRow);

        UpdatePreview();

        int fillRow = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(new Panel { BackColor = Color.Transparent }, 0, fillRow);

        card.Controls.Add(outerLayout);
        return card;
    }

    // ==================== Page: Settings ====================

    private Panel BuildSettingsPage()
    {
        var card = CreateCard();
        var scrollHost = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.Transparent,
        };
        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 230));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        AddHeader(layout, L("settings_title"), L("settings_sub"));

        // Start with Windows checkbox
        _chkStartWithWindows.Text = L("field_startup");
        _chkStartWithWindows.CheckedState.FillColor = C_Accent;
        _chkStartWithWindows.ForeColor = C_Text;
        _chkStartWithWindows.Font = new Font("Segoe UI", 10F);
        _chkStartWithWindows.Dock = DockStyle.Fill;
        int startupRow = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Panel { BackColor = Color.Transparent }, 0, startupRow);
        layout.Controls.Add(_chkStartWithWindows, 1, startupRow);

        // Start minimized sub-option
        _chkStartMinimized.Text = L("field_start_minimized");
        _chkStartMinimized.CheckedState.FillColor = C_Accent;
        _chkStartMinimized.ForeColor = C_TextSec;
        _chkStartMinimized.Font = new Font("Segoe UI", 9.5F);
        _chkStartMinimized.Dock = DockStyle.Fill;
        _chkStartMinimized.Enabled = _settings.StartWithWindows == true;
        int minRow = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Panel { BackColor = Color.Transparent }, 0, minRow);
        layout.Controls.Add(_chkStartMinimized, 1, minRow);

        // Keep sub-option enabled state in sync
        _chkStartWithWindows.CheckedChanged += (_, _) =>
            _chkStartMinimized.Enabled = _chkStartWithWindows.Checked;

        // Use GitHub checkbox
        _chkUseGitHub.Text = L("field_use_github");
        _chkUseGitHub.CheckedState.FillColor = C_Accent;
        _chkUseGitHub.ForeColor = C_Text;
        _chkUseGitHub.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        _chkUseGitHub.Dock = DockStyle.Fill;
        int ghToggleRow = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Panel { BackColor = Color.Transparent }, 0, ghToggleRow);
        layout.Controls.Add(_chkUseGitHub, 1, ghToggleRow);

        // GitHub section header
        AddSectionLabel(layout, L("gh_section"));
        _txtGitHubToken.UseSystemPasswordChar = true;
        AddFieldRow(layout, L("field_gh_token"), _txtGitHubToken);
        AddFieldRow(layout, L("field_gh_repo"), _txtGitHubRepo);

        // GitHub Token Expiry reminder
        int ghExpRow = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var ghExpFlow = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 4, 0, 4) };
        _chkGhExpiry.Text = _lang == "vi" ? "  Nhắc hết hạn Token:" : "  Token expiry reminder:";
        _chkGhExpiry.CheckedState.FillColor = C_Accent;
        _chkGhExpiry.ForeColor = C_Text;
        _chkGhExpiry.Font = new Font("Segoe UI", 9.5F);
        _chkGhExpiry.AutoSize = true;
        _dtpGhExpiry.Format = DateTimePickerFormat.Short;
        _dtpGhExpiry.Width = 130;
        _dtpGhExpiry.Enabled = false;
        _chkGhExpiry.CheckedChanged += (_, _) => _dtpGhExpiry.Enabled = _chkGhExpiry.Checked;
        ghExpFlow.Controls.Add(_chkGhExpiry);
        ghExpFlow.Controls.Add(_dtpGhExpiry);
        layout.Controls.Add(new Panel { BackColor = Color.Transparent }, 0, ghExpRow);
        layout.Controls.Add(ghExpFlow, 1, ghExpRow);

        // Test GitHub button
        int testRow = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        StyleSecondaryButton(_btnTestGitHub, L("btn_test_gh"));
        _btnTestGitHub.Width = 180;
        _btnTestGitHub.Margin = new Padding(0, 4, 0, 8);
        layout.Controls.Add(new Panel { BackColor = Color.Transparent }, 0, testRow);
        layout.Controls.Add(_btnTestGitHub, 1, testRow);

        // FTP section header
        AddSectionLabel(layout, L("ftp_section"));
        AddFieldRow(layout, L("field_host"), _txtFtpHost);
        AddFieldRow(layout, L("field_user"), _txtFtpUser);
        _txtFtpPass.UseSystemPasswordChar = true;
        AddFieldRow(layout, L("field_pass"), _txtFtpPass);

        _chkUseSsl.Text = L("field_ssl");
        _chkUseSsl.CheckedState.FillColor = C_Accent;
        _chkUseSsl.ForeColor = C_Text;
        _chkUseSsl.Font = new Font("Segoe UI", 10F);
        _chkUseSsl.Dock = DockStyle.Fill;
        int sslRow = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.Controls.Add(new Panel { BackColor = Color.Transparent }, 0, sslRow);
        layout.Controls.Add(_chkUseSsl, 1, sslRow);

        // Common fields
        AddFieldRow(layout, L("field_dir"), _txtRemoteDir);
        AddFieldRow(layout, L("field_baseurl"), _txtBaseUrl);
        _txtFbAppToken.UseSystemPasswordChar = true;
        _txtFbAppToken.PlaceholderText = "AppID|AppSecret";
        AddFieldRow(layout, L("field_fb_token"), _txtFbAppToken);
        _txtAnalyticsId.PlaceholderText = "G-XXXXXXXXXX";
        AddFieldRow(layout, "Google Analytics ID", _txtAnalyticsId);
        RegisterTip(_txtFbAppToken, _lang == "vi" ? "Định dạng AppID|AppSecret để tự động gọi Facebook scrape cache ngầm." : "Format AppID|AppSecret to auto-scrape Facebook OG cache silently.");
        RegisterTip(_txtAnalyticsId, _lang == "vi" ? "Nhúng Google Analytics (gtag.js) vào trang tĩnh để đếm lượt click." : "Embeds Google Analytics (gtag.js) into the landing page to track clicks.");
        RegisterTip(_chkGhExpiry, _lang == "vi" ? "Nhắc trước 7 ngày khi GitHub Token sắp hết hạn." : "Reminds you 7 days before your GitHub Token expires.");

        int btnRow = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        StylePrimaryButton(_btnSaveSettings, L("btn_save"));
        _btnSaveSettings.Width = 200;
        _btnSaveSettings.Height = 46;
        _btnSaveSettings.Margin = new Padding(0, 22, 0, 0);
        layout.Controls.Add(new Panel { BackColor = Color.Transparent }, 0, btnRow);
        layout.Controls.Add(_btnSaveSettings, 1, btnRow);

        // Note panel
        int noteRow = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var notePanel = new Guna2Panel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            FillColor = C_NoteBg,
            BorderRadius = 10,
            Margin = new Padding(0, 20, 0, 0),
            Padding = new Padding(16, 12, 16, 12),
        };
        notePanel.Controls.Add(new Label
        {
            AutoSize = true,
            MaximumSize = new Size(500, 0),
            ForeColor = C_TextSec,
            Font = new Font("Segoe UI", 9F),
            Text = L("note_security"),
        });
        layout.Controls.Add(new Panel { BackColor = Color.Transparent }, 0, noteRow);
        layout.Controls.Add(notePanel, 1, noteRow);

        scrollHost.Controls.Add(layout);
        card.Controls.Add(scrollHost);
        return card;
    }

    private void AddSectionLabel(TableLayoutPanel layout, string text)
    {
        int row = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var lbl = new Label
        {
            Text = text,
            AutoSize = true,
            ForeColor = C_TextMuted,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Margin = new Padding(0, 14, 0, 4),
        };
        layout.Controls.Add(lbl, 0, row);
        layout.SetColumnSpan(lbl, 2);
    }

    // ==================== Page: History ====================

    private Panel BuildHistoryPage()
    {
        var card = CreateCard();
        var container = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3 };
        container.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        container.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        container.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var headerPanel = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            Margin = new Padding(0, 0, 0, 8),
        };
        headerPanel.Controls.Add(new Label
        {
            Text = L("history_title"),
            Font = new Font("Segoe UI", 15F, FontStyle.Bold),
            ForeColor = C_Text,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 4),
        });
        headerPanel.Controls.Add(new Label
        {
            Text = L("history_sub"),
            Font = new Font("Segoe UI", 9.5F),
            ForeColor = C_TextSec,
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 10),
        });
        container.Controls.Add(headerPanel, 0, 0);

        var toolbar = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 0, 0, 16) };
        _txtHistorySearch.PlaceholderText = _lang == "vi" ? "🔍 Tìm slug, URL..." : "🔍 Search slug, URL...";
        _txtHistorySearch.Width = 190;
        StyleTextBox(_txtHistorySearch);
        _txtHistorySearch.Height = 38;
        _txtHistorySearch.Margin = new Padding(0, 0, 10, 0);
        var btnCopy = new Guna2Button();
        var btnEdit = new Guna2Button();
        var btnOpen = new Guna2Button();
        var btnDebug = new Guna2Button();
        var btnQr = new Guna2Button();
        var btnCheck = new Guna2Button();
        var btnBio = new Guna2Button();
        var btnCleanup = new Guna2Button();
        var btnExport = new Guna2Button();
        var btnImport = new Guna2Button();
        var btnDel = new Guna2Button();
        StyleSecondaryButton(btnCopy, L("btn_copy"));
        StyleSecondaryButton(btnEdit, _lang == "vi" ? "✏️  Sửa" : "✏️  Edit");
        StyleSecondaryButton(btnOpen, L("btn_open"));
        StyleSecondaryButton(btnDebug, L("btn_debug"));
        StyleSecondaryButton(btnQr, "📱 QR");
        StyleSecondaryButton(btnCheck, "🩺 Check");
        StyleSecondaryButton(btnBio, "🌳 Bio");
        StyleSecondaryButton(btnCleanup, _lang == "vi" ? "🧹 Dọn" : "🧹 Clean");
        StyleSecondaryButton(btnExport, "Export");
        StyleSecondaryButton(btnImport, "Import");
        StyleDangerButton(btnDel, L("btn_delete"));
        btnCopy.Click += (_, _) => WithSelected(e => { Clipboard.SetText(e.PublicLink); _lblStatus.Text = L("status_copied"); });
        btnEdit.Click += (_, _) => WithSelected(LoadEntryForEdit);
        btnOpen.Click += (_, _) => WithSelected(e => OpenUrl(e.PublicLink));
        btnDebug.Click += (_, _) => WithSelected(e => OpenUrl("https://developers.facebook.com/tools/debug/?q=" + Uri.EscapeDataString(e.PublicLink)));
        btnQr.Click += (_, _) => WithSelected(ShowQrDialog);
        btnCheck.Click += async (_, _) => await CheckSelectedHealthAsync();
        btnBio.Click += async (_, _) => await CreateBioPageAsync();
        btnCleanup.Click += async (_, _) => await CleanupExpiredAsync();
        btnExport.Click += (_, _) => ExportHistory();
        btnImport.Click += (_, _) => ImportHistory();
        btnDel.Click += async (_, _) => await DeleteSelectedAsync();
        toolbar.Controls.Add(_txtHistorySearch);
        toolbar.Controls.Add(btnCopy);
        toolbar.Controls.Add(btnEdit);
        toolbar.Controls.Add(btnOpen);
        toolbar.Controls.Add(btnDebug);
        toolbar.Controls.Add(btnQr);
        toolbar.Controls.Add(btnCheck);
        toolbar.Controls.Add(btnBio);
        toolbar.Controls.Add(btnCleanup);
        toolbar.Controls.Add(btnExport);
        toolbar.Controls.Add(btnImport);
        toolbar.Controls.Add(btnDel);
        RegisterTip(_txtHistorySearch, _lang == "vi" ? "Lọc nhanh theo slug, URL hoặc tag." : "Filter by slug, URL or tag.");
        RegisterTip(btnCopy, _lang == "vi" ? "Sao chép link công khai của dòng đang chọn vào clipboard." : "Copy the selected link's public URL to clipboard.");
        RegisterTip(btnEdit, _lang == "vi" ? "Chỉnh sửa tiêu đề, mô tả, ảnh của link đang chọn rồi re-upload." : "Edit title, description or image of the selected link and re-upload.");
        RegisterTip(btnOpen, _lang == "vi" ? "Mở link công khai trong trình duyệt mặc định." : "Open the public link in your default browser.");
        RegisterTip(btnDebug, _lang == "vi" ? "Mở Facebook Sharing Debugger để kiểm tra OG tags và xóa cache thumbnail." : "Open Facebook Sharing Debugger to inspect OG tags and flush thumbnail cache.");
        RegisterTip(btnQr, _lang == "vi" ? "Tạo và lưu ảnh mã QR (PNG) cho link đang chọn." : "Generate and save a QR code PNG for the selected link.");
        RegisterTip(btnCheck, _lang == "vi" ? "Kiểm tra toàn bộ link xem còn sống (200 OK) hay bị 404/không truy cập được." : "Check all links for 200 OK vs 404/unreachable.");
        RegisterTip(btnBio, _lang == "vi" ? "Gom tối đa 20 link mới nhất thành 1 trang Link-in-Bio tĩnh tại /bio/." : "Bundle up to 20 recent links into a static Link-in-Bio page at /bio/.");
        RegisterTip(btnCleanup, _lang == "vi" ? "Xóa hàng loạt các link đã quá ngày hết hạn khỏi host và lịch sử." : "Bulk delete links that have passed their expiration date.");
        RegisterTip(btnExport, _lang == "vi" ? "Xuất toàn bộ lịch sử link ra file JSON." : "Export all link history to a JSON file.");
        RegisterTip(btnImport, _lang == "vi" ? "Nhập lịch sử link từ file JSON (merge vào dữ liệu hiện tại)." : "Import link history from a JSON file (merged into current data).");
        RegisterTip(btnDel, _lang == "vi" ? "Xóa link đang chọn khỏi host (GitHub/FTP) và lịch sử local." : "Delete the selected link from host (GitHub/FTP) and local history.");
        container.Controls.Add(toolbar, 0, 1);

        // Grid — columns only added once
        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.ReadOnly = true;
        _grid.RowHeadersVisible = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.ColumnHeadersHeight = 44;
        _grid.RowTemplate.Height = 40;
        _grid.BackgroundColor = C_Card;
        _grid.BorderStyle = BorderStyle.None;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _grid.GridColor = C_Border;

        var cellFont = new Font("Segoe UI", 9.5F);
        var selFore = _isDark ? Color.White : C_Accent;
        // Apply to all three style layers so no row ever shows white in dark mode
        ApplyGridRowStyle(_grid.DefaultCellStyle, cellFont, C_Card, C_Text, C_SelectionBg, selFore);
        ApplyGridRowStyle(_grid.RowsDefaultCellStyle, cellFont, C_Card, C_Text, C_SelectionBg, selFore);
        ApplyGridRowStyle(_grid.AlternatingRowsDefaultCellStyle, cellFont, C_Card, C_Text, C_SelectionBg, selFore);

        var headerFont = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold);
        _grid.ColumnHeadersDefaultCellStyle.Font = headerFont;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = C_TextSec;
        _grid.ColumnHeadersDefaultCellStyle.BackColor = C_GridHeaderBg;
        _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = C_GridHeaderBg;
        _grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = C_TextSec;
        _grid.ThemeStyle.HeaderStyle.Font = headerFont;
        _grid.ThemeStyle.HeaderStyle.ForeColor = C_TextSec;
        _grid.ThemeStyle.HeaderStyle.BackColor = C_GridHeaderBg;
        _grid.EnableHeadersVisualStyles = false;

        if (_grid.Columns.Count == 0)
        {
            _grid.Columns.Add("Slug", L("col_slug"));
            _grid.Columns.Add("Tag", "Tag");
            _grid.Columns.Add("PublicLink", L("col_link"));
            _grid.Columns.Add("TargetUrl", L("col_target"));
            _grid.Columns.Add("Created", L("col_date"));
            _grid.Columns["Slug"].FillWeight = 14;
            _grid.Columns["Tag"].FillWeight = 12;
            _grid.Columns["PublicLink"].FillWeight = 28;
            _grid.Columns["TargetUrl"].FillWeight = 32;
            _grid.Columns["Created"].FillWeight = 14;
        }
        else
        {
            _grid.Columns["Slug"].HeaderText = L("col_slug");
            _grid.Columns["PublicLink"].HeaderText = L("col_link");
            _grid.Columns["TargetUrl"].HeaderText = L("col_target");
            _grid.Columns["Created"].HeaderText = L("col_date");
        }

        container.Controls.Add(_grid, 0, 2);
        card.Controls.Add(container);
        return card;
    }

    // ==================== Page: Help ====================

    private Panel BuildHelpPage()
    {
        var card = CreateCard();
        var scrollHost = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Color.Transparent };
        var layout = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoSize = true,
            BackColor = Color.Transparent,
            Padding = new Padding(0),
        };

        layout.Controls.Add(HelpHeading(_lang == "vi" ? "❓  Hướng dẫn sử dụng" : "❓  How to Use"));
        layout.Controls.Add(HelpSub(_lang == "vi"
            ? "FB Link Tool tạo link rút gọn kèm thumbnail đảm bảo hiển thị khi chia sẻ trên Facebook."
            : "FB Link Tool creates short links with guaranteed thumbnails when shared on Facebook."));

        // Version + update check
        var verFlow = new FlowLayoutPanel
        {
            AutoSize = true, FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false, BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 16),
        };
        verFlow.Controls.Add(new Label
        {
            Text = $"v{UpdateService.CurrentVersion}",
            Font = new Font("Segoe UI", 9.5F),
            ForeColor = C_TextMuted, AutoSize = true,
            Margin = new Padding(0, 6, 12, 0),
        });
        var btnCheckUpdate = new Guna2Button();
        StyleSecondaryButton(btnCheckUpdate, _lang == "vi" ? "🔄  Kiểm tra cập nhật" : "🔄  Check for Updates");
        btnCheckUpdate.Width = 210;
        btnCheckUpdate.Height = 34;
        btnCheckUpdate.Click += async (_, _) => await CheckForUpdatesAsync(silent: false);
        verFlow.Controls.Add(btnCheckUpdate);
        layout.Controls.Add(verFlow);

        // Step 1
        layout.Controls.Add(HelpStep("1", _lang == "vi" ? "Cấu hình Upload" : "Configure Upload",
            _lang == "vi"
                ? "Vào tab Cấu hình Upload. Tích chọn \"Dùng GitHub Pages\" (khuyến nghị — miễn phí).\n• GitHub Token: tạo tại github.com → Settings → Developer Settings → Personal Access Tokens → repo scope.\n• Repository: nhập dạng owner/repo (vd: ThanhNguyenVN93/ThanhNguyenVN93.github.io).\n• Base URL: đường dẫn công khai, vd: https://thanhnguyenvn93.github.io/go\n• Nhấn Test kết nối để xác nhận, rồi Lưu cấu hình."
                : "Go to Upload Settings. Enable \"Use GitHub Pages\" (recommended — free).\n• GitHub Token: create at github.com → Settings → Developer Settings → Personal Access Tokens → repo scope.\n• Repository: enter as owner/repo (e.g. ThanhNguyenVN93/ThanhNguyenVN93.github.io).\n• Base URL: public URL, e.g. https://thanhnguyenvn93.github.io/go\n• Click Test Connection to verify, then Save Settings."));

        // Step 2
        layout.Controls.Add(HelpStep("2", _lang == "vi" ? "Tạo link mới" : "Create a New Link",
            _lang == "vi"
                ? "Vào tab Tạo link mới:\n1. Dán URL bài viết gốc vào ô URL → app tự động lấy tiêu đề, mô tả và ảnh thumbnail.\n2. Chỉnh sửa tiêu đề/mô tả nếu muốn.\n3. Nhấn ✨ Tạo và Upload — app sẽ:\n   • Tải ảnh về và host trên server của bạn.\n   • Tạo trang HTML tĩnh với đầy đủ OG tags.\n   • Upload lên GitHub Pages.\n   • Chờ GitHub Pages deploy (khoảng 1–2 phút lần đầu).\n   • Tự động copy link vào clipboard."
                : "Go to Create Link:\n1. Paste the original post URL → app auto-fetches title, description and thumbnail image.\n2. Edit title/description if needed.\n3. Click ✨ Create & Upload — the app will:\n   • Download and host the image on your server.\n   • Generate a static HTML page with full OG tags.\n   • Upload to GitHub Pages.\n   • Wait for GitHub Pages to deploy (~1–2 min first time).\n   • Auto-copy the short link to clipboard."));

        // Step 3
        layout.Controls.Add(HelpStep("3", _lang == "vi" ? "Chia sẻ lên Facebook" : "Share to Facebook",
            _lang == "vi"
                ? "Dán link vừa tạo vào Facebook.\n• Thumbnail sẽ hiển thị đúng vì ảnh được host trực tiếp — Facebook không bị chặn hotlink.\n• Tiêu đề và mô tả lấy từ og:title / og:description bạn đã điền.\n\nNếu Facebook vẫn hiện cache cũ: vào developers.facebook.com/tools/debug, dán link và nhấn \"Scrape Again\"."
                : "Paste the generated link into Facebook.\n• Thumbnail shows correctly because the image is self-hosted — no hotlink blocking.\n• Title and description come from the og:title / og:description you entered.\n\nIf Facebook shows stale cache: go to developers.facebook.com/tools/debug, paste the link and click \"Scrape Again\"."));

        // Step 4
        layout.Controls.Add(HelpStep("4", _lang == "vi" ? "Quản lý link (Lịch sử)" : "Manage Links (History)",
            _lang == "vi"
                ? "Tab Lịch sử link liệt kê tất cả link đã tạo.\n• Copy link: sao chép link công khai.\n• Mở trình duyệt: mở link để kiểm tra.\n• FB Debugger: kiểm tra OG tags trực tiếp trên Facebook.\n• Xoá: xoá file khỏi GitHub Pages và khỏi lịch sử local."
                : "The Link History tab lists all created links.\n• Copy Link: copies the public link.\n• Open Browser: opens the link to verify.\n• FB Debugger: check OG tags on Facebook's tool.\n• Delete: removes files from GitHub Pages and local history."));

        // Tips
        layout.Controls.Add(HelpTips(_lang == "vi"));

        scrollHost.Controls.Add(layout);
        card.Controls.Add(scrollHost);
        return card;
    }

    private Label HelpHeading(string text) => new Label
    {
        Text = text,
        Font = new Font("Segoe UI", 15F, FontStyle.Bold),
        ForeColor = C_Text,
        AutoSize = true,
        Margin = new Padding(0, 0, 0, 6),
    };

    private Label HelpSub(string text) => new Label
    {
        Text = text,
        Font = new Font("Segoe UI", 10F),
        ForeColor = C_TextSec,
        AutoSize = true,
        MaximumSize = new Size(680, 0),
        Margin = new Padding(0, 0, 0, 20),
    };

    private Guna2Panel HelpStep(string num, string title, string body)
    {
        var panel = new Guna2Panel
        {
            AutoSize = true,
            FillColor = C_NoteBg,
            BorderRadius = 12,
            Margin = new Padding(0, 0, 0, 12),
            Padding = new Padding(16, 14, 16, 14),
        };

        var inner = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.Transparent,
            Padding = new Padding(0),
        };

        var titleFlow = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            BackColor = Color.Transparent,
            Margin = new Padding(0, 0, 0, 6),
        };

        var badge = new Guna2Panel
        {
            Size = new Size(28, 28),
            FillColor = C_Accent,
            BorderRadius = 8,
            Margin = new Padding(0, 0, 10, 0),
        };
        badge.Controls.Add(new Label
        {
            Text = num,
            Dock = DockStyle.Fill,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter,
        });

        titleFlow.Controls.Add(badge);
        titleFlow.Controls.Add(new Label
        {
            Text = title,
            Font = new Font("Segoe UI Semibold", 10.5F, FontStyle.Bold),
            ForeColor = C_Text,
            AutoSize = true,
            Margin = new Padding(0, 4, 0, 0),
        });
        inner.Controls.Add(titleFlow);
        inner.Controls.Add(new Label
        {
            Text = body,
            Font = new Font("Segoe UI", 9.5F),
            ForeColor = C_TextSec,
            AutoSize = true,
            MaximumSize = new Size(640, 0),
        });

        panel.Controls.Add(inner);
        return panel;
    }

    private Guna2Panel HelpTips(bool isVi)
    {
        var tips = isVi ? new[]
        {
            "💡  Bấm Ctrl+Shift+L ở bất kỳ đâu để bật nhanh app và tự dán URL từ Clipboard.",
            "💡  Tự động lấy OG cho YouTube (Full HD), X/Twitter, TikTok, Threads, Instagram; nếu trống ảnh sẽ tự vẽ ảnh 1200×630.",
            "💡  Nhập FB App Token (AppID|AppSecret) trong Cấu hình để tự động scrape cache Facebook ngầm.",
            "💡  Tab Lịch sử hỗ trợ: Tìm kiếm, Sửa link, QR Code, trang Bio, Check link sống/chết, Dọn link hết hạn và Export/Import.",
            "💡  GitHub Token cần quyền repo — có thể đặt ngày nhắc gia hạn trong Cấu hình.",
        } : new[]
        {
            "💡  Press Ctrl+Shift+L anywhere to quick-open the app and auto-paste URL from Clipboard.",
            "💡  Auto-fetches OG for YouTube (Full HD), X/Twitter, TikTok, Threads, Instagram; generates a 1200×630 card if image is blank.",
            "💡  Add FB App Token (AppID|AppSecret) in Settings to auto-scrape Facebook cache silently.",
            "💡  History tab supports: Search, Edit, QR Code, Bio page, Health Check, Cleanup expired, and Export/Import.",
            "💡  GitHub Token needs 'repo' scope — set an expiry reminder in Settings.",
        };

        var panel = new Guna2Panel
        {
            AutoSize = true,
            FillColor = _isDark ? Color.FromArgb(0x1A, 0x2E, 0x1A) : Color.FromArgb(0xF0, 0xFD, 0xF4),
            BorderRadius = 12,
            Margin = new Padding(0, 4, 0, 0),
            Padding = new Padding(16, 14, 16, 14),
        };

        var inner = new FlowLayoutPanel
        {
            AutoSize = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = Color.Transparent,
        };
        inner.Controls.Add(new Label
        {
            Text = isVi ? "Mẹo & Lưu ý" : "Tips & Notes",
            Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold),
            ForeColor = _isDark ? Color.FromArgb(0x4A, 0xDE, 0x80) : Color.FromArgb(0x16, 0xA3, 0x4A),
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 8),
        });
        foreach (var tip in tips)
        {
            inner.Controls.Add(new Label
            {
                Text = tip,
                Font = new Font("Segoe UI", 9.5F),
                ForeColor = C_TextSec,
                AutoSize = true,
                MaximumSize = new Size(640, 0),
                Margin = new Padding(0, 0, 0, 4),
            });
        }
        panel.Controls.Add(inner);
        return panel;
    }

    // ==================== UI Helpers ====================

    private Panel CreateCard()
    {
        var card = new Guna2Panel
        {
            FillColor = C_Card,
            BorderRadius = 16,
            Padding = new Padding(22, 20, 22, 20),
        };
        card.ShadowDecoration.Enabled = true;
        card.ShadowDecoration.Color = Color.FromArgb(_isDark ? 40 : 20, 0, 0, 0);
        card.ShadowDecoration.Depth = 20;
        card.ShadowDecoration.BorderRadius = 16;
        return card;
    }

    private void AddHeader(TableLayoutPanel layout, string title, string subtitle)
    {
        int row = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var wrap = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 1, AutoSize = true, Margin = new Padding(0, 0, 0, 12) };
        wrap.Controls.Add(new Label
        {
            Text = title,
            Font = new Font("Segoe UI", 15F, FontStyle.Bold),
            ForeColor = C_Text,
            AutoSize = true,
        });
        wrap.Controls.Add(new Label
        {
            Text = subtitle,
            Font = new Font("Segoe UI", 9.5F),
            ForeColor = C_TextSec,
            AutoSize = true,
            MaximumSize = new Size(600, 0),
            Margin = new Padding(0, 6, 0, 0),
        });
        layout.Controls.Add(wrap, 0, row);
        layout.SetColumnSpan(wrap, layout.ColumnCount);
    }

    private void AddFieldRow(TableLayoutPanel layout, string label, Control input, Control? extra = null)
    {
        int row = layout.RowCount;
        layout.RowCount++;
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        layout.Controls.Add(new Label
        {
            Text = label,
            AutoSize = true,
            ForeColor = C_TextSec,
            Font = new Font("Segoe UI", 9.5F),
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 16, 12, 0),
        }, 0, row);

        StyleTextBox(input);
        input.Dock = DockStyle.Fill;
        input.Margin = new Padding(0, 8, extra != null ? 10 : 0, 8);
        layout.Controls.Add(input, 1, row);

        if (extra != null)
        {
            if (extra is Guna2Button eb) eb.AutoSize = false;
            extra.Dock = DockStyle.Fill;
            extra.Margin = new Padding(0, 8, 0, 8);
            layout.Controls.Add(extra, 2, row);
        }
    }

    private void StyleTextBox(Control input)
    {
        if (input is Guna2TextBox tb)
        {
            tb.BorderRadius = 10;
            tb.BorderThickness = 1;
            tb.BorderColor = C_Border;
            tb.FocusedState.BorderColor = C_Accent;
            tb.Font = new Font("Segoe UI", 10F);
            tb.FillColor = C_InputBg;
            tb.ForeColor = C_Text;
            tb.Height = 42;
        }
    }

    private void StylePrimaryButton(Guna2Button btn, string text)
    {
        btn.Text = text.Replace("&", "&&");
        btn.Height = 46;
        btn.FillColor = C_Accent;
        btn.ForeColor = Color.White;
        btn.BorderRadius = 10;
        btn.Font = new Font("Segoe UI Semibold", 10.5F, FontStyle.Bold);
        btn.Cursor = Cursors.Hand;
        btn.HoverState.FillColor = C_AccentHover;
    }

    private void StyleSecondaryButton(Guna2Button btn, string text)
    {
        btn.Text = text.Replace("&", "&&");
        btn.Height = 38;
        btn.AutoSize = false;
        btn.Padding = new Padding(12, 0, 12, 0);
        btn.FillColor = C_Card;
        btn.ForeColor = C_Text;
        btn.BorderRadius = 10;
        btn.BorderThickness = 1;
        btn.BorderColor = C_Border;
        btn.Font = new Font("Segoe UI", 9.5F);
        btn.Cursor = Cursors.Hand;
        btn.HoverState.FillColor = C_SidebarHover;
        btn.HoverState.BorderColor = C_Accent;
        btn.Margin = new Padding(0, 0, 10, 8);
    }

    private void StyleDangerButton(Guna2Button btn, string text)
    {
        StyleSecondaryButton(btn, text);
        btn.ForeColor = C_Danger;
        btn.BorderColor = C_Danger;
        btn.HoverState.FillColor = C_DangerSoft;
        btn.HoverState.BorderColor = C_Danger;
    }

    private static void ApplyGridRowStyle(
        DataGridViewCellStyle style, Font font, Color back, Color fore, Color selBack, Color selFore)
    {
        style.Font = font;
        style.BackColor = back;
        style.ForeColor = fore;
        style.SelectionBackColor = selBack;
        style.SelectionForeColor = selFore;
    }

    private void RegisterTip(Control control, string text) => _pendingTips.Add((control, text));

    private void ApplyTooltips()
    {
        foreach (var (control, text) in _pendingTips)
            ApplyToolTipRecursive(control, text);
        _pendingTips.Clear();
    }

    private void ApplyToolTipRecursive(Control control, string text)
    {
        // Guna2 owner-drawn controls don't relay WM_MOUSEMOVE to ToolTip internals,
        // so we use explicit Show/Hide via MouseEnter/Leave instead of SetToolTip.
        control.MouseEnter += (s, _) =>
        {
            if (s is Control c) _tip.Show(text, c, 0, c.Height + 4, 8000);
        };
        control.MouseLeave += (s, _) =>
        {
            if (s is Control c) _tip.Hide(c);
        };
    }

    // =========================================================
    // Events (attached once)
    // =========================================================

    private void AttachEvents()
    {
        if (_eventsAttached) return;
        _eventsAttached = true;
        _btnCreate.Click += BtnCreate_Click;
        _btnBulk.Click += async (_, _) => await BulkCreateAsync();
        _chkExpiry.CheckedChanged += (_, _) => _dtpExpiry.Enabled = _chkExpiry.Checked;
        _chkQuickRedirect.CheckedChanged += (_, _) =>
        {
            if (_settings.QuickRedirect != _chkQuickRedirect.Checked)
            {
                _settings.QuickRedirect = _chkQuickRedirect.Checked;
                SecureConfig.Save(_settings);
            }
        };
        _btnSaveSettings.Click += BtnSaveSettings_Click;
        _btnTestGitHub.Click += BtnTestGitHub_Click;
        _txtTargetUrl.Leave += TxtTargetUrl_Leave;
        _txtTargetUrl.TextChanged += (_, _) => UpdatePreview();
        _txtTitle.TextChanged += (_, _) => UpdatePreview();
        _txtDescription.TextChanged += (_, _) => UpdatePreview();
        _txtImageSource.TextChanged += (_, _) => UpdatePreview();
        _txtHistorySearch.TextChanged += (_, _) => ReloadHistory();
    }

    // =========================================================
    // Business Logic
    // =========================================================

    private void LoadSettingsIntoUi()
    {
        _chkStartWithWindows.Checked = _settings.StartWithWindows == true;
        _chkStartMinimized.Checked = _settings.StartMinimized;
        _chkStartMinimized.Enabled = _settings.StartWithWindows == true;
        if (_trayMenuStartup != null)
            _trayMenuStartup.Checked = _settings.StartWithWindows == true;
        _chkUseGitHub.Checked = _settings.UseGitHub;
        _txtGitHubToken.Text = _settings.GitHub.Token;
        _txtGitHubRepo.Text = string.IsNullOrEmpty(_settings.GitHub.Owner)
            ? ""
            : $"{_settings.GitHub.Owner}/{_settings.GitHub.Repo}";
        _txtFtpHost.Text = _settings.Ftp.Host;
        _txtFtpUser.Text = _settings.Ftp.Username;
        _txtFtpPass.Text = _settings.Ftp.Password;
        _txtRemoteDir.Text = _settings.UseGitHub
            ? (_settings.GitHub.BasePath is { Length: > 0 } bp ? bp : "go")
            : _settings.Ftp.RemoteBaseDir;
        _chkUseSsl.Checked = _settings.Ftp.UseSsl;
        _txtBaseUrl.Text = _settings.BaseUrl;
        _txtFbAppToken.Text = _settings.FbAppToken;
        _txtAnalyticsId.Text = _settings.AnalyticsId;
        _chkGhExpiry.Checked = _settings.GitHubTokenExpiry.HasValue;
        _chkQuickRedirect.Checked = _settings.QuickRedirect;
        if (_settings.GitHubTokenExpiry.HasValue)
            _dtpGhExpiry.Value = _settings.GitHubTokenExpiry.Value;
    }

    private void BtnSaveSettings_Click(object? sender, EventArgs e)
    {
        _settings.StartWithWindows = _chkStartWithWindows.Checked;
        _settings.StartMinimized = _chkStartMinimized.Checked;
        if (_chkStartWithWindows.Checked)
        {
            StartupService.SetEnabled(true, _chkStartMinimized.Checked);
            if (_trayMenuStartup != null)
                _trayMenuStartup.Checked = true;
        }
        else
        {
            StartupService.SetEnabled(false);
            if (_trayMenuStartup != null)
                _trayMenuStartup.Checked = false;
        }

        _settings.UseGitHub = _chkUseGitHub.Checked;

        // GitHub
        _settings.GitHub.Token = _txtGitHubToken.Text.Trim();
        var repoParts = _txtGitHubRepo.Text.Trim().Split('/');
        if (repoParts.Length >= 2)
        {
            _settings.GitHub.Owner = repoParts[0].Trim();
            _settings.GitHub.Repo = repoParts[1].Trim();
        }
        _settings.GitHub.BasePath = _txtRemoteDir.Text.Trim().Trim('/');

        // FTP
        _settings.Ftp.Host = _txtFtpHost.Text.Trim();
        _settings.Ftp.Username = _txtFtpUser.Text.Trim();
        _settings.Ftp.Password = _txtFtpPass.Text;
        _settings.Ftp.RemoteBaseDir = _txtRemoteDir.Text.Trim();
        _settings.Ftp.UseSsl = _chkUseSsl.Checked;

        _settings.BaseUrl = _txtBaseUrl.Text.Trim().TrimEnd('/');
        _settings.FbAppToken = _txtFbAppToken.Text.Trim();
        _settings.AnalyticsId = _txtAnalyticsId.Text.Trim();
        _settings.GitHubTokenExpiry = _chkGhExpiry.Checked ? _dtpGhExpiry.Value.Date : null;
        SecureConfig.Save(_settings);
        MessageBox.Show(this, L("msg_saved"), L("msg_info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async void BtnTestGitHub_Click(object? sender, EventArgs e)
    {
        var token = _txtGitHubToken.Text.Trim();
        var repoParts = _txtGitHubRepo.Text.Trim().Split('/');
        if (repoParts.Length < 2 || string.IsNullOrEmpty(token))
        {
            MessageBox.Show(this, L("msg_gh_fail"), L("msg_err"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var testSettings = new GitHubSettings { Token = token, Owner = repoParts[0].Trim(), Repo = repoParts[1].Trim() };
        _btnTestGitHub.Enabled = false;
        try
        {
            var ok = await GitHubUploader.TestConnectionAsync(testSettings);
            MessageBox.Show(this, ok ? L("msg_gh_ok") : L("msg_gh_fail"),
                L("msg_info"), MessageBoxButtons.OK, ok ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        catch
        {
            MessageBox.Show(this, L("msg_gh_fail"), L("msg_err"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _btnTestGitHub.Enabled = true;
        }
    }

    private static readonly System.Net.Http.HttpClient _checkHttp = new() { Timeout = TimeSpan.FromSeconds(8) };

    private async Task WaitUntilLiveAsync(string url)
    {
        var deadline = DateTime.UtcNow.AddMinutes(3);
        int attempt = 0;
        while (DateTime.UtcNow < deadline)
        {
            attempt++;
            try
            {
                var resp = await _checkHttp.GetAsync(url);
                if (resp.IsSuccessStatusCode) return;
            }
            catch { }
            int waited = attempt * 5;
            SetBusy(true, $"⏳  Chờ GitHub Pages deploy... ({waited}s)");
            await Task.Delay(5000);
        }
        // Timeout — cứ tiếp tục, link có thể sắp live
    }

    private async void TxtTargetUrl_Leave(object? sender, EventArgs e)
    {
        if (!UrlSanitizer.TryCleanAndValidate(_txtTargetUrl.Text, out var url, out _))
            return;

        if (!string.Equals(_txtTargetUrl.Text, url, StringComparison.Ordinal))
            _txtTargetUrl.Text = url;

        if (_chkQuickRedirect.Checked)
            return;

        // Chỉ fetch nếu các ô còn trống
        if (!string.IsNullOrWhiteSpace(_txtTitle.Text) &&
            !string.IsNullOrWhiteSpace(_txtImageSource.Text))
            return;

        _lblStatus.Text = "⏳  Đang lấy thông tin từ URL...";
        _btnCreate.Enabled = false;
        try
        {
            var og = await OgFetcher.FetchAsync(url);
            if (string.IsNullOrWhiteSpace(_txtTitle.Text) && !string.IsNullOrEmpty(og.Title))
                _txtTitle.Text = og.Title;
            if (string.IsNullOrWhiteSpace(_txtDescription.Text) && !string.IsNullOrEmpty(og.Description))
                _txtDescription.Text = og.Description;
            if (string.IsNullOrWhiteSpace(_txtImageSource.Text) && !string.IsNullOrEmpty(og.ImageUrl))
                _txtImageSource.Text = og.ImageUrl;
            _lblStatus.Text = "✅  Đã lấy thông tin tự động.";
        }
        catch
        {
            _lblStatus.Text = L("status_ready");
        }
        finally
        {
            _btnCreate.Enabled = true;
        }
    }

    private void BtnBrowseImage_Click(object? sender, EventArgs e)
    {
        using var dlg = new OpenFileDialog
        {
            Filter = "Images|*.jpg;*.jpeg;*.png;*.webp;*.bmp",
            Title = L("btn_browse"),
        };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            _txtImageSource.Text = dlg.FileName;
    }

    private bool HasValidUploadConfig()
    {
        bool hasConfig = _settings.UseGitHub
            ? (!string.IsNullOrWhiteSpace(_settings.GitHub.Token) && !string.IsNullOrWhiteSpace(_settings.GitHub.Owner))
            : (!string.IsNullOrWhiteSpace(_settings.Ftp.Host));
        return hasConfig && LinkStore.IsSafeHttpUrl(_settings.BaseUrl);
    }

    private async void BtnCreate_Click(object? sender, EventArgs e)
    {
        if (!_btnCreate.Enabled) return;
        if (!UrlSanitizer.TryCleanAndValidate(_txtTargetUrl.Text, out var targetUrl, out var urlErr))
        {
            MessageBox.Show(this, string.IsNullOrEmpty(urlErr) ? L("msg_url_invalid") : urlErr, L("msg_err"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (!string.Equals(_txtTargetUrl.Text, targetUrl, StringComparison.Ordinal))
            _txtTargetUrl.Text = targetUrl;
        if (!HasValidUploadConfig())
        {
            MessageBox.Show(this, L("msg_no_ftp"), L("msg_no_ftp_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var slug = _txtSlug.Text.Trim();
        slug = Regex.Replace(slug, "[^a-zA-Z0-9_-]", "");
        if (slug == "")
        {
            do { slug = RandomSlug(); } while (_store.SlugExists(slug));
        }
        bool isEditing = !string.IsNullOrEmpty(_editingSlug) && _editingSlug.Equals(slug, StringComparison.OrdinalIgnoreCase);
        if (!isEditing && _store.SlugExists(slug))
        {
            MessageBox.Show(this, L("msg_slug_exists"), L("msg_err"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        targetUrl = _chkCleanUrl.Checked ? CleanTrackingParams(targetUrl) : targetUrl;
        targetUrl = AppendUtm(targetUrl, _txtUtmCampaign.Text.Trim());
        if (!isEditing && _store.FindByTargetUrl(targetUrl) is { } existingEntry)
        {
            var res = MessageBox.Show(
                this,
                string.Format(L("msg_url_exists"), existingEntry.PublicLink),
                L("msg_url_exists_title"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (res != DialogResult.Yes)
            {
                Clipboard.SetText(existingEntry.PublicLink);
                _lblStatus.Text = L("status_copied") + " " + existingEntry.PublicLink;
                return;
            }
        }
        DateTime? expiresAt = _chkExpiry.Checked ? _dtpExpiry.Value.Date.AddDays(1).AddSeconds(-1) : null;
        int delaySec = _cmbDelay.SelectedIndex switch { 0 => 0, 2 => 3, _ => 1 };
        bool quickMode = _chkQuickRedirect.Checked;

        SetBusy(true, L("status_checking_url"));
        var (isAlive, aliveErr) = await UrlSanitizer.CheckAliveAsync(targetUrl);
        if (!isAlive)
        {
            SetBusy(false, L("status_ready"));
            var deadRes = MessageBox.Show(
                this,
                string.Format(L("msg_url_dead"), aliveErr ?? "Unreachable"),
                L("msg_url_dead_title"),
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (deadRes != DialogResult.Yes)
                return;
        }

        SetBusy(true, quickMode ? (L("status_upload")) : L("status_img"));
        var tempDir = Path.Combine(Path.GetTempPath(), "FbLinkTool_" + slug);
        try
        {
            string imageFileName = "";
            int imgW = 0, imgH = 0;
            if (!quickMode)
            {
                var imageSource = _txtImageSource.Text.Trim();
                if (imageSource != "")
                {
                    try
                    {
                        var fetched = await ImageFetcher.FetchAsync(imageSource, tempDir, slug);
                        imageFileName = fetched.FileName;
                        imgW = fetched.Width;
                        imgH = fetched.Height;
                    }
                    catch
                    {
                        // Ảnh không tải được (hotlink protection, 404,...) → tiếp tục không có ảnh
                        _lblStatus.Text = "⚠️  Không tải được ảnh, tạo link không có thumbnail...";
                        await Task.Delay(800);
                    }
                }
            }

            var entry = new LinkEntry
            {
                Slug = slug,
                TargetUrl = targetUrl,
                Title = _txtTitle.Text.Trim() is { Length: > 0 } t ? t : targetUrl,
                Description = _txtDescription.Text.Trim(),
                ImageUrl = imageFileName,
                PublicLink = $"{_settings.BaseUrl.TrimEnd('/')}/{slug}/",
                Tag = DetectTag(targetUrl),
                ExpiresAt = expiresAt,
                Created = DateTime.Now,
            };

            if (!quickMode && imageFileName == "")
            {
                var domain = Uri.TryCreate(_settings.BaseUrl, UriKind.Absolute, out var bu) ? bu.Host : "FB Link Tool";
                var fallback = ImageFetcher.GenerateFallbackOgImage(entry.Title, domain, tempDir, slug);
                imageFileName = fallback.FileName;
                imgW = fallback.Width;
                imgH = fallback.Height;
                entry.ImageUrl = imageFileName;
            }

            var html = quickMode
                ? HtmlGenerator.BuildMinimalRedirectHtml(targetUrl)
                : HtmlGenerator.BuildLandingHtml(entry, imageFileName, imgW, imgH, delaySec, expiresAt, _settings.AnalyticsId);
            var htmlPath = Path.Combine(tempDir, "index.html");
            Directory.CreateDirectory(tempDir);
            await File.WriteAllTextAsync(htmlPath, html);

            if (_settings.UseGitHub)
            {
                SetBusy(true, L("status_upload_gh"));
                await GitHubUploader.UploadFileAsync(_settings.GitHub, $"{slug}/index.html", htmlPath);
                if (imageFileName != "")
                    await GitHubUploader.UploadFileAsync(_settings.GitHub, $"{slug}/{imageFileName}", Path.Combine(tempDir, imageFileName));
            }
            else
            {
                SetBusy(true, L("status_upload"));
                await FtpUploader.EnsureDirectoryAsync(_settings.Ftp, slug);
                await FtpUploader.UploadFileAsync(_settings.Ftp, $"{slug}/index.html", htmlPath);
                if (imageFileName != "")
                    await FtpUploader.UploadFileAsync(_settings.Ftp, $"{slug}/{imageFileName}", Path.Combine(tempDir, imageFileName));
            }

            if (isEditing)
                _store.Update(entry);
            else
                _store.Add(entry);
            _editingSlug = null;
            ReloadHistory();

            // Nếu dùng GitHub Pages, chờ URL live trước khi copy
            if (_settings.UseGitHub)
                await WaitUntilLiveAsync(entry.PublicLink);

            // Nếu có FB App Token, gọi Graph API scrape ngầm để Facebook nhận OG tags mới ngay
            if (!string.IsNullOrWhiteSpace(_settings.FbAppToken))
                await FbScraper.ScrapeAsync(entry.PublicLink, _settings.FbAppToken);

            try { Invoke(() => Clipboard.SetText(entry.PublicLink)); } catch { }
            _lastCreatedLink = entry.PublicLink;
            _lblResultLink.Text = "✅  " + entry.PublicLink;
            _resultPanel.Visible = true;
            SetBusy(false, L("status_done") + entry.PublicLink);
            ClearInputs();
        }
        catch (Exception ex)
        {
            SetBusy(false, L("status_error"));
            MessageBox.Show(this, "Error: " + ex.Message, L("msg_err"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { }
        }
    }

    private async Task DeleteSelectedAsync()
    {
        var slug = GetSelectedSlug();
        if (slug == null) return;
        if (MessageBox.Show(this, string.Format(L("confirm_delete"), slug), L("confirm_title"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        SetBusy(true, L("status_deleting"));
        try
        {
            var entries = _store.Load();
            var entry = entries.FirstOrDefault(x => x.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase));
            if (LinkStore.IsValidSlug(slug))
            {
                var files = new List<string> { "index.html" };
                if (entry != null && LinkStore.IsSafeFileName(entry.ImageUrl)) files.Add(entry.ImageUrl);
                if (_settings.UseGitHub)
                    await GitHubUploader.DeleteDirectoryBestEffortAsync(_settings.GitHub, slug, files);
                else
                    await FtpUploader.DeleteDirectoryBestEffortAsync(_settings.Ftp, slug, files);
            }
            _store.Remove(slug);
            ReloadHistory();
            SetBusy(false, L("status_deleted"));
        }
        catch (Exception ex)
        {
            SetBusy(false, L("status_del_err"));
            MessageBox.Show(this, "Error: " + ex.Message, L("msg_err"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private string? GetSelectedSlug()
    {
        if (_grid.SelectedRows.Count == 0) return null;
        return _grid.SelectedRows[0].Cells["Slug"].Value?.ToString();
    }

    private void WithSelected(Action<LinkEntry> action)
    {
        var slug = GetSelectedSlug();
        if (slug == null) return;
        var entry = _store.Load().FirstOrDefault(x => x.Slug == slug);
        if (entry != null) action(entry);
    }

    private void ReloadHistory()
    {
        var q = _txtHistorySearch.Text.Trim();
        _grid.Rows.Clear();
        foreach (var e in _store.Load())
        {
            if (!string.IsNullOrEmpty(q) &&
                !e.Slug.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !e.Tag.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !e.PublicLink.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !e.TargetUrl.Contains(q, StringComparison.OrdinalIgnoreCase) &&
                !e.Title.Contains(q, StringComparison.OrdinalIgnoreCase))
                continue;
            _grid.Rows.Add(e.Slug, e.Tag, e.PublicLink, e.TargetUrl, e.Created.ToString("yyyy-MM-dd HH:mm"));
        }
    }

    private void ClearInputs()
    {
        _editingSlug = null;
        _txtTargetUrl.Text = "";
        _txtTitle.Text = "";
        _txtDescription.Text = "";
        _txtImageSource.Text = "";
        _txtSlug.Text = "";
        _txtUtmCampaign.Text = "";
        _chkExpiry.Checked = false;
    }

    private void SetBusy(bool busy, string status)
    {
        if (busy) _resultPanel.Visible = false;
        _progress.Visible = busy;
        _btnCreate.Enabled = !busy;
        _btnBulk.Enabled = !busy;
        _lblStatus.Text = status;
    }

    private static void OpenUrl(string url)
    {
        if (!LinkStore.IsSafeHttpUrl(url)) return;
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch { }
    }

    private static string RandomSlug()
    {
        const string chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
        return new string(Enumerable.Range(0, 6).Select(_ => chars[Random.Shared.Next(chars.Length)]).ToArray());
    }

    private void UpdatePreview()
    {
        var domain = Uri.TryCreate(_settings.BaseUrl, UriKind.Absolute, out var u)
            ? u.Host.ToUpperInvariant()
            : "PREVIEW";
        _lblPreviewDomain.Text = domain;

        var title = _txtTitle.Text.Trim();
        _lblPreviewTitle.Text = title.Length > 0 ? title : (_txtTargetUrl.Text.Trim() is { Length: > 0 } t ? t : "Tiêu đề bài viết");
        _lblPreviewDesc.Text = _txtDescription.Text.Trim();

        var img = _txtImageSource.Text.Trim();
        if (string.IsNullOrEmpty(img))
        {
            _picPreview.Image = null;
            return;
        }
        if (File.Exists(img))
        {
            try { _picPreview.ImageLocation = img; } catch { _picPreview.Image = null; }
        }
        else if (img.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                 img.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            _picPreview.ImageLocation = img;
        }
        else
        {
            _picPreview.Image = null;
        }
    }

    private static string AppendUtm(string url, string campaign)
    {
        if (string.IsNullOrWhiteSpace(campaign)) return url;
        int hashIdx = url.IndexOf('#');
        var basePart = hashIdx >= 0 ? url[..hashIdx] : url;
        var fragment = hashIdx >= 0 ? url[hashIdx..] : "";

        int qIdx = basePart.IndexOf('?');
        if (qIdx >= 0)
        {
            var path = basePart[..qIdx];
            var query = basePart[(qIdx + 1)..];
            var kept = query.Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Where(p =>
                {
                    var key = p.Split('=', 2)[0];
                    return !key.Equals("utm_source", StringComparison.OrdinalIgnoreCase)
                        && !key.Equals("utm_medium", StringComparison.OrdinalIgnoreCase)
                        && !key.Equals("utm_campaign", StringComparison.OrdinalIgnoreCase);
                });
            var joined = string.Join("&", kept);
            basePart = string.IsNullOrEmpty(joined) ? path : $"{path}?{joined}";
        }

        var sep = basePart.Contains('?') ? "&" : "?";
        return $"{basePart}{sep}utm_source=facebook&utm_medium=social&utm_campaign={Uri.EscapeDataString(campaign)}{fragment}";
    }

    private void LoadEntryForEdit(LinkEntry entry)
    {
        _editingSlug = entry.Slug;
        _txtTargetUrl.Text = entry.TargetUrl;
        _txtTitle.Text = entry.Title;
        _txtDescription.Text = entry.Description;
        _txtImageSource.Text = string.IsNullOrEmpty(entry.ImageUrl)
            ? ""
            : (LinkStore.IsSafeHttpUrl(entry.ImageUrl)
                ? entry.ImageUrl
                : (LinkStore.IsSafeHttpUrl(entry.PublicLink) ? entry.PublicLink.TrimEnd('/') + "/" + entry.ImageUrl : ""));
        _txtSlug.Text = entry.Slug;
        _txtUtmCampaign.Text = "";
        _chkExpiry.Checked = false;
        SelectPage(0);
    }

    private void ExportHistory()
    {
        using var dlg = new SaveFileDialog { Filter = "JSON|*.json", FileName = $"FbLinkTool_backup_{DateTime.Now:yyyyMMdd}.json" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            File.WriteAllText(dlg.FileName, System.Text.Json.JsonSerializer.Serialize(_store.Load(), new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            MessageBox.Show(this, L("msg_saved"), L("msg_info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, L("msg_err"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ImportHistory()
    {
        using var dlg = new OpenFileDialog { Filter = "JSON|*.json" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            int added = _store.ImportFrom(dlg.FileName);
            ReloadHistory();
            MessageBox.Show(this, $"Imported {added} link(s).", L("msg_info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, L("msg_err"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ShowQrDialog(LinkEntry entry)
    {
        if (!LinkStore.IsSafeHttpUrl(entry.PublicLink))
        {
            MessageBox.Show(this, L("msg_url_invalid"), L("msg_err"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var safeSlug = Regex.Replace(entry.Slug ?? "", "[^a-zA-Z0-9_-]", "");
        if (safeSlug == "") safeSlug = "link";

        var qrUrl = $"https://api.qrserver.com/v1/create-qr-code/?size=280x280&data={Uri.EscapeDataString(entry.PublicLink)}";
        using var dlg = new Form
        {
            Text = $"QR Code — {safeSlug}",
            Width = 340, Height = 400,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = C_Bg,
        };
        var pic = new PictureBox { Size = new Size(280, 280), Location = new Point(22, 16), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Color.White };
        var btnSave = new Guna2Button();
        StylePrimaryButton(btnSave, "Save PNG...");
        btnSave.Width = 280; btnSave.Height = 40; btnSave.Location = new Point(22, 308);
        btnSave.Enabled = false;
        pic.LoadCompleted += (_, args) =>
        {
            if (!btnSave.IsDisposed)
                btnSave.Enabled = args.Error == null && !args.Cancelled && pic.Image != null && !ReferenceEquals(pic.Image, pic.ErrorImage);
        };
        pic.ImageLocation = qrUrl;
        btnSave.Click += (_, _) =>
        {
            if (pic.Image == null || ReferenceEquals(pic.Image, pic.ErrorImage) || ReferenceEquals(pic.Image, pic.InitialImage))
                return;
            using var sfd = new SaveFileDialog { Filter = "PNG|*.png", FileName = $"{safeSlug}_qr.png" };
            if (sfd.ShowDialog(dlg) != DialogResult.OK) return;
            try
            {
                using var bmp = new Bitmap(pic.Image);
                bmp.Save(sfd.FileName, System.Drawing.Imaging.ImageFormat.Png);
            }
            catch (Exception ex)
            {
                MessageBox.Show(dlg, ex.Message, L("msg_err"), MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        };
        dlg.FormClosing += (_, _) => pic.CancelAsync();
        dlg.Controls.Add(pic);
        dlg.Controls.Add(btnSave);
        try
        {
            dlg.ShowDialog(this);
        }
        finally
        {
            if (pic.Image != null && !ReferenceEquals(pic.Image, pic.ErrorImage) && !ReferenceEquals(pic.Image, pic.InitialImage))
                pic.Image.Dispose();
        }
    }

    private async Task BulkCreateAsync()
    {
        if (!_btnBulk.Enabled) return;
        if (!HasValidUploadConfig())
        {
            MessageBox.Show(this, L("msg_no_ftp"), L("msg_no_ftp_title"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dlg = new Form
        {
            Text = _lang == "vi" ? "Tạo link hàng loạt (1 URL mỗi dòng)" : "Bulk Create Links (1 URL per line)",
            Width = 520, Height = 360,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false,
            StartPosition = FormStartPosition.CenterParent,
            BackColor = C_Bg,
        };
        var txt = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, Location = new Point(16, 16), Size = new Size(472, 230), Font = new Font("Segoe UI", 9.5F) };
        var btnGo = new Guna2Button();
        StylePrimaryButton(btnGo, _lang == "vi" ? "Bắt đầu tạo" : "Start");
        btnGo.Width = 160; btnGo.Height = 40; btnGo.Location = new Point(328, 260);
        btnGo.Click += (_, _) => { dlg.DialogResult = DialogResult.OK; dlg.Close(); };
        dlg.Controls.Add(txt);
        dlg.Controls.Add(btnGo);
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        var urls = txt.Text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(raw => UrlSanitizer.TryCleanAndValidate(raw, out var clean, out _) ? clean : null)
            .Where(u => u != null)
            .Cast<string>()
            .ToList();
        if (urls.Count == 0) return;

        var campaign = _txtUtmCampaign.Text.Trim();
        DateTime? expiresAt = _chkExpiry.Checked ? _dtpExpiry.Value.Date.AddDays(1).AddSeconds(-1) : null;
        bool quickMode = _chkQuickRedirect.Checked;
        var created = new List<string>();
        SetBusy(true, $"⏳  Bulk 0/{urls.Count}...");
        try
        {
            for (int i = 0; i < urls.Count; i++)
            {
                SetBusy(true, $"⏳  Bulk {i + 1}/{urls.Count}...");
                var url = AppendUtm(urls[i], campaign);
                string slug;
                do { slug = RandomSlug(); } while (_store.SlugExists(slug));
                var tempDir = Path.Combine(Path.GetTempPath(), "FbLinkTool_" + slug);
                try
                {
                    OgData og = new OgData(url, "", "");
                    string imgName = ""; int w = 0, h = 0;
                    if (!quickMode)
                    {
                        try { og = await OgFetcher.FetchAsync(url); } catch { }
                        if (!string.IsNullOrEmpty(og.ImageUrl))
                        {
                            try { var f = await ImageFetcher.FetchAsync(og.ImageUrl, tempDir, slug); imgName = f.FileName; w = f.Width; h = f.Height; } catch { }
                        }
                    }
                    var entry = new LinkEntry
                    {
                        Slug = slug, TargetUrl = url,
                        Title = string.IsNullOrWhiteSpace(og.Title) ? url : og.Title,
                        Description = og.Description, ImageUrl = imgName,
                        PublicLink = $"{_settings.BaseUrl.TrimEnd('/')}/{slug}/", Created = DateTime.Now,
                    };
                    var html = quickMode
                        ? HtmlGenerator.BuildMinimalRedirectHtml(url)
                        : HtmlGenerator.BuildLandingHtml(entry, imgName, w, h, 1, expiresAt);
                    Directory.CreateDirectory(tempDir);
                    var htmlPath = Path.Combine(tempDir, "index.html");
                    await File.WriteAllTextAsync(htmlPath, html);
                    if (_settings.UseGitHub)
                    {
                        await GitHubUploader.UploadFileAsync(_settings.GitHub, $"{slug}/index.html", htmlPath);
                        if (imgName != "") await GitHubUploader.UploadFileAsync(_settings.GitHub, $"{slug}/{imgName}", Path.Combine(tempDir, imgName));
                    }
                    else
                    {
                        await FtpUploader.EnsureDirectoryAsync(_settings.Ftp, slug);
                        await FtpUploader.UploadFileAsync(_settings.Ftp, $"{slug}/index.html", htmlPath);
                        if (imgName != "") await FtpUploader.UploadFileAsync(_settings.Ftp, $"{slug}/{imgName}", Path.Combine(tempDir, imgName));
                    }
                    _store.Add(entry);
                    created.Add(entry.PublicLink);
                }
                catch { }
                finally { try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { } }
            }
            ReloadHistory();
            if (created.Count > 0) try { Invoke(() => Clipboard.SetText(string.Join(Environment.NewLine, created))); } catch { }
        }
        finally
        {
            SetBusy(false, $"✅  Bulk done: {created.Count}/{urls.Count} links copied.");
        }
    }

    private async Task CheckSelectedHealthAsync()
    {
        var entries = _store.Load();
        if (entries.Count == 0) return;
        int ok = 0, fail = 0;
        SetBusy(true, $"🩺  Checking {entries.Count} link(s)...");
        foreach (var e in entries)
        {
            try
            {
                using var resp = await _checkHttp.GetAsync(e.PublicLink);
                if (resp.IsSuccessStatusCode) ok++; else fail++;
            }
            catch { fail++; }
        }
        SetBusy(false, $"🩺  Health Check: {ok} OK, {fail} unreachable.");
        MessageBox.Show(this, $"OK: {ok}\nUnreachable / 404: {fail}", "Health Check", MessageBoxButtons.OK,
            fail == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
    }

    private static string CleanTrackingParams(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || string.IsNullOrEmpty(uri.Query))
            return url;
        var drop = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "fbclid", "gclid", "igshid", "si", "s", "t", "ref", "utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content" };
        var kept = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => !drop.Contains(p.Split('=')[0])).ToArray();
        var b = new UriBuilder(uri) { Query = string.Join("&", kept) };
        return b.Uri.ToString();
    }

    private static string Slugify(string text)
    {
        var norm = text.Normalize(System.Text.NormalizationForm.FormD);
        var sb = new System.Text.StringBuilder();
        foreach (var ch in norm)
        {
            if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)
                sb.Append(ch == 'đ' ? 'd' : ch == 'Đ' ? 'D' : ch);
        }
        var s = Regex.Replace(sb.ToString().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        if (s.Length > 40) s = s[..40].TrimEnd('-');
        return string.IsNullOrEmpty(s) ? RandomSlug() : s;
    }

    private static string DetectTag(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return "Web";
        var h = uri.Host.ToLowerInvariant();
        if (h.Contains("shopee") || h.Contains("lazada") || h.Contains("tiki")) return "E-com";
        if (h.Contains("youtube") || h.Contains("youtu.be")) return "YouTube";
        if (h.Contains("x.com") || h.Contains("twitter.com")) return "X/Twitter";
        if (h.Contains("facebook") || h.Contains("fb.com")) return "Facebook";
        if (h.Contains("tiktok")) return "TikTok";
        if (h.Contains("threads")) return "Threads";
        return "Web";
    }

    private void CheckGitHubTokenExpiry()
    {
        if (!_settings.UseGitHub || !_settings.GitHubTokenExpiry.HasValue) return;
        var daysLeft = (_settings.GitHubTokenExpiry.Value.Date - DateTime.Now.Date).TotalDays;
        if (daysLeft <= 7)
        {
            var msg = daysLeft < 0
                ? "⚠️  GitHub Token đã hết hạn! Vui lòng tạo lại token mới trong Cấu hình."
                : $"⚠️  GitHub Token sắp hết hạn (còn {(int)daysLeft} ngày).";
            _lblStatus.Text = msg;
            _trayIcon.ShowBalloonTip(5000, "FB Link Tool", msg, ToolTipIcon.Warning);
        }
    }

    private async Task CleanupExpiredAsync()
    {
        var expired = _store.Load().Where(e => e.ExpiresAt.HasValue && e.ExpiresAt.Value < DateTime.Now).ToList();
        if (expired.Count == 0)
        {
            MessageBox.Show(this, _lang == "vi" ? "Không có link nào hết hạn." : "No expired links found.", L("msg_info"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (MessageBox.Show(this, $"Xoá {expired.Count} link đã hết hạn?", L("confirm_title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        SetBusy(true, $"🧹  Cleaning {expired.Count} expired link(s)...");
        foreach (var e in expired)
        {
            var files = new List<string> { "index.html" };
            if (!string.IsNullOrEmpty(e.ImageUrl)) files.Add(e.ImageUrl);
            try
            {
                if (_settings.UseGitHub)
                    await GitHubUploader.DeleteDirectoryBestEffortAsync(_settings.GitHub, e.Slug, files);
                else
                    await FtpUploader.DeleteDirectoryBestEffortAsync(_settings.Ftp, e.Slug, files);
                _store.Remove(e.Slug);
            }
            catch { }
        }
        ReloadHistory();
        SetBusy(false, $"🧹  Cleaned {expired.Count} expired link(s).");
    }

    private async Task CreateBioPageAsync()
    {
        var entries = _store.Load().Take(20).ToList();
        if (entries.Count == 0 || !HasValidUploadConfig()) return;
        var slug = "bio";
        var html = HtmlGenerator.BuildBioHtml("My Links", entries);
        var tempDir = Path.Combine(Path.GetTempPath(), "FbLinkTool_bio");
        Directory.CreateDirectory(tempDir);
        var htmlPath = Path.Combine(tempDir, "index.html");
        SetBusy(true, "🌳  Uploading Link-in-Bio...");
        try
        {
            await File.WriteAllTextAsync(htmlPath, html);
            if (_settings.UseGitHub)
                await GitHubUploader.UploadFileAsync(_settings.GitHub, $"{slug}/index.html", htmlPath);
            else
            {
                await FtpUploader.EnsureDirectoryAsync(_settings.Ftp, slug);
                await FtpUploader.UploadFileAsync(_settings.Ftp, $"{slug}/index.html", htmlPath);
            }
            var bioUrl = $"{_settings.BaseUrl.TrimEnd('/')}/{slug}/";
            try { Invoke(() => Clipboard.SetText(bioUrl)); } catch { }
            SetBusy(false, $"✅  Bio page copied: {bioUrl}");
        }
        catch (Exception ex)
        {
            SetBusy(false, L("status_error"));
            MessageBox.Show(this, ex.Message, L("msg_err"), MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { try { if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true); } catch { } }
    }
}
