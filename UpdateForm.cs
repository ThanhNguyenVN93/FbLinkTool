using FbLinkTool.Services;
using Guna.UI2.WinForms;

namespace FbLinkTool;

public class UpdateForm : Form
{
    private readonly ReleaseInfo _release;
    private CancellationTokenSource _cts = new();

    private readonly Label _lblTitle = new();
    private readonly Label _lblStatus = new();
    private readonly Guna2ProgressBar _progress = new();
    private readonly Guna2Button _btnOk = new();
    private readonly Guna2Button _btnCancel = new();

    private static readonly Color C_Bg = Color.FromArgb(0xF1, 0xF5, 0xF9);
    private static readonly Color C_Text = Color.FromArgb(0x1E, 0x29, 0x3B);
    private static readonly Color C_TextSec = Color.FromArgb(0x64, 0x74, 0x8B);
    private static readonly Color C_Accent = Color.FromArgb(0x38, 0x82, 0xF6);
    private static readonly Color C_AccentHover = Color.FromArgb(0x2B, 0x6C, 0xB0);
    private static readonly Color C_Border = Color.FromArgb(0xE2, 0xE8, 0xF0);

    public UpdateForm(ReleaseInfo release)
    {
        _release = release;
        BuildUi();
    }

    private void BuildUi()
    {
        Text = "Update Available";
        Width = 460;
        Height = 240;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BackColor = C_Bg;
        Font = new Font("Segoe UI", 10F);

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Resources", "app.ico");
        if (File.Exists(iconPath)) Icon = new Icon(iconPath);

        _lblTitle.Text = $"FB Link Tool {_release.LatestVersion} is available";
        _lblTitle.Font = new Font("Segoe UI Semibold", 12F, FontStyle.Bold);
        _lblTitle.ForeColor = C_Text;
        _lblTitle.AutoSize = true;
        _lblTitle.Location = new Point(24, 24);

        _lblStatus.Text = $"Current version: {UpdateService.CurrentVersion}  →  New: {_release.LatestVersion}";
        _lblStatus.Font = new Font("Segoe UI", 9.5F);
        _lblStatus.ForeColor = C_TextSec;
        _lblStatus.AutoSize = true;
        _lblStatus.Location = new Point(24, 54);

        _progress.Location = new Point(24, 90);
        _progress.Width = 400;
        _progress.Height = 8;
        _progress.ProgressColor = C_Accent;
        _progress.ProgressColor2 = Color.FromArgb(0x10, 0xB9, 0x81);
        _progress.BorderRadius = 4;
        _progress.Style = ProgressBarStyle.Continuous;
        _progress.Value = 0;
        _progress.Visible = false;

        _btnOk.Text = "⬇  Download & Update";
        _btnOk.Location = new Point(24, 155);
        _btnOk.Width = 200;
        _btnOk.Height = 42;
        _btnOk.FillColor = C_Accent;
        _btnOk.ForeColor = Color.White;
        _btnOk.BorderRadius = 10;
        _btnOk.Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold);
        _btnOk.Cursor = Cursors.Hand;
        _btnOk.HoverState.FillColor = C_AccentHover;
        _btnOk.Click += BtnOk_Click;

        _btnCancel.Text = "Later";
        _btnCancel.Location = new Point(236, 155);
        _btnCancel.Width = 100;
        _btnCancel.Height = 42;
        _btnCancel.FillColor = Color.White;
        _btnCancel.ForeColor = C_Text;
        _btnCancel.BorderRadius = 10;
        _btnCancel.BorderThickness = 1;
        _btnCancel.BorderColor = C_Border;
        _btnCancel.Font = new Font("Segoe UI", 10F);
        _btnCancel.Cursor = Cursors.Hand;
        _btnCancel.HoverState.FillColor = C_Bg;
        _btnCancel.Click += (_, _) => { _cts.Cancel(); Close(); };

        Controls.AddRange(new Control[] { _lblTitle, _lblStatus, _progress, _btnOk, _btnCancel });
    }

    private async void BtnOk_Click(object? sender, EventArgs e)
    {
        _btnOk.Enabled = false;
        _btnCancel.Enabled = false;
        _progress.Visible = true;

        try
        {
            var prog = new Progress<(int Percent, string Status)>(r =>
            {
                _progress.Value = Math.Clamp(r.Percent, 0, 100);
                _lblStatus.Text = r.Status;
            });

            await UpdateService.DownloadAndApplyAsync(_release, prog, _cts.Token);
            // If we get here, something went wrong (ApplyUpdate should exit the app)
        }
        catch (OperationCanceledException)
        {
            _lblStatus.Text = "Update cancelled.";
            _btnOk.Enabled = true;
            _btnCancel.Enabled = true;
            _progress.Visible = false;
        }
        catch (Exception ex)
        {
            _lblStatus.Text = "Update failed.";
            MessageBox.Show(this, ex.Message, "Update Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _btnOk.Enabled = true;
            _btnCancel.Enabled = true;
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _cts.Cancel();
        _cts.Dispose();
        base.OnFormClosed(e);
    }
}
