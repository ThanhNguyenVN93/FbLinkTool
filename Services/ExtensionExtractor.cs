using System.Reflection;

namespace FbLinkTool.Services;

/// <summary>
/// Extracts the bundled browser extension from embedded assembly resources
/// into %AppData%\FbLinkTool\extension so a single-file .exe carries the extension.
/// </summary>
public static class ExtensionExtractor
{
    public static string ExtensionDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "FbLinkTool",
        "extension");

    public static string ExtractToAppData()
    {
        var targetRoot = ExtensionDir;
        var asm = Assembly.GetExecutingAssembly();
        const string prefixSlash = "extension/";
        const string prefixBack = "extension\\";

        foreach (var resName in asm.GetManifestResourceNames())
        {
            string? relPath = null;
            if (resName.StartsWith(prefixSlash, StringComparison.OrdinalIgnoreCase))
                relPath = resName.Substring(prefixSlash.Length);
            else if (resName.StartsWith(prefixBack, StringComparison.OrdinalIgnoreCase))
                relPath = resName.Substring(prefixBack.Length);

            if (string.IsNullOrWhiteSpace(relPath)) continue;

            var normalizedRel = relPath.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            var outPath = Path.Combine(targetRoot, normalizedRel);
            var outDir = Path.GetDirectoryName(outPath);
            if (!string.IsNullOrEmpty(outDir)) Directory.CreateDirectory(outDir);

            using var stream = asm.GetManifestResourceStream(resName);
            if (stream == null) continue;

            using var fs = File.Create(outPath);
            stream.CopyTo(fs);
        }

        return targetRoot;
    }
}
