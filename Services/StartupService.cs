using Microsoft.Win32;

namespace FbLinkTool.Services;

public static class StartupService
{
    private const string AppName = "FbLinkTool";
    private const string RegRun = @"Software\Microsoft\Windows\CurrentVersion\Run";

    private static string ExePath =>
        Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "FbLinkTool.exe");

    private static string StartupLnkPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Startup),
        AppName + ".lnk");

    public static bool IsEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegRun);
            if (key?.GetValue(AppName) is string v && !string.IsNullOrEmpty(v))
                return true;
        }
        catch { }
        return File.Exists(StartupLnkPath);
    }

    /// <summary>Returns true if the change succeeded.</summary>
    public static bool SetEnabled(bool enable, bool minimized = true)
    {
        if (TrySetRegistry(enable, minimized)) return true;
        return TrySetStartupFolder(enable, minimized);
    }

    private static bool TrySetRegistry(bool enable, bool minimized)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegRun, writable: true);
            if (key == null) return false;
            if (enable)
            {
                var args = minimized ? " --minimized" : "";
                key.SetValue(AppName, $"\"{ExePath}\"{args}");
            }
            else
                key.DeleteValue(AppName, throwOnMissingValue: false);
            return true;
        }
        catch { return false; }
    }

    private static bool TrySetStartupFolder(bool enable, bool minimized)
    {
        try
        {
            if (!enable)
            {
                if (File.Exists(StartupLnkPath)) File.Delete(StartupLnkPath);
                return true;
            }

            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return false;

            dynamic shell = Activator.CreateInstance(shellType)!;
            dynamic lnk = shell.CreateShortcut(StartupLnkPath);
            lnk.TargetPath = ExePath;
            lnk.Arguments = minimized ? "--minimized" : "";
            lnk.WorkingDirectory = Path.GetDirectoryName(ExePath) ?? "";
            lnk.Save();
            return true;
        }
        catch { return false; }
    }
}
