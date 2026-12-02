namespace FbLinkTool;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        using var mutex = new Mutex(true, "FbLinkTool_SingleInstance_Mutex", out bool createdNew);
        if (!createdNew)
            return;

        ApplicationConfiguration.Initialize();
        bool startMinimized = Array.Exists(args, a =>
            a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));
        Application.Run(new MainForm(startMinimized));
    }
}
