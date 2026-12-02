using System.Text.Json;
using System.Text.RegularExpressions;
using FbLinkTool.Models;

namespace FbLinkTool.Services;

/// <summary>
/// Luu lich su link da tao tren may local (khong lien quan den file se upload
/// len host). Dung de hien thi danh sach, copy lai link, xoa link.
/// </summary>
public class LinkStore
{
    private static readonly Regex SafeSlugRegex = new("^[a-zA-Z0-9_-]+$", RegexOptions.Compiled);
    private static readonly Regex SafeFileNameRegex = new("^[a-zA-Z0-9_.-]+$", RegexOptions.Compiled);

    private readonly string _path;
    private readonly object _lock = new();

    public LinkStore(string path)
    {
        _path = path;
    }

    public List<LinkEntry> Load()
    {
        lock (_lock)
        {
            return LoadCore();
        }
    }

    public void Save(List<LinkEntry> entries)
    {
        lock (_lock)
        {
            SaveCore(entries);
        }
    }

    public void Add(LinkEntry entry)
    {
        lock (_lock)
        {
            var entries = LoadCore();
            entries.Insert(0, entry);
            SaveCore(entries);
        }
    }

    public void Remove(string slug)
    {
        lock (_lock)
        {
            var entries = LoadCore();
            entries.RemoveAll(e => e.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase));
            SaveCore(entries);
        }
    }

    public void Update(LinkEntry entry)
    {
        lock (_lock)
        {
            var entries = LoadCore();
            var idx = entries.FindIndex(e => e.Slug.Equals(entry.Slug, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
                entries[idx] = entry;
            else
                entries.Insert(0, entry);
            SaveCore(entries);
        }
    }

    public int ImportFrom(string path)
    {
        var json = File.ReadAllText(path);
        var imported = JsonSerializer.Deserialize<List<LinkEntry>>(json) ?? new List<LinkEntry>();

        lock (_lock)
        {
            var existing = LoadCore();
            var existingSlugs = new HashSet<string>(existing.Select(e => e.Slug), StringComparer.OrdinalIgnoreCase);
            int added = 0;
            foreach (var item in imported)
            {
                if (item == null) continue;
                NormalizeEntry(item);
                item.Slug = item.Slug.Trim();
                if (!IsValidSlug(item.Slug) || existingSlugs.Contains(item.Slug)) continue;
                if (!IsSafeHttpUrl(item.TargetUrl) || !IsSafeHttpUrl(item.PublicLink)) continue;
                if (!string.IsNullOrEmpty(item.ImageUrl) && !IsSafeFileName(item.ImageUrl))
                    item.ImageUrl = "";

                existing.Add(item);
                existingSlugs.Add(item.Slug);
                added++;
            }
            if (added > 0) SaveCore(existing);
            return added;
        }
    }

    public bool SlugExists(string slug)
    {
        lock (_lock)
        {
            return LoadCore().Any(e => e.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase));
        }
    }

    public LinkEntry? FindByTargetUrl(string targetUrl)
    {
        lock (_lock)
        {
            return LoadCore().FirstOrDefault(e => e.TargetUrl.Equals(targetUrl, StringComparison.OrdinalIgnoreCase));
        }
    }

    private List<LinkEntry> LoadCore()
    {
        if (!File.Exists(_path)) return new List<LinkEntry>();
        var json = File.ReadAllText(_path);
        if (string.IsNullOrWhiteSpace(json)) return new List<LinkEntry>();
        var list = JsonSerializer.Deserialize<List<LinkEntry>>(json) ?? new List<LinkEntry>();
        var result = new List<LinkEntry>(list.Count);
        foreach (var item in list)
        {
            if (item == null) continue;
            NormalizeEntry(item);
            result.Add(item);
        }
        return result;
    }

    private void SaveCore(List<LinkEntry> entries)
    {
        var dir = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var json = JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
        var tmpPath = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, _path, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
            throw;
        }
    }

    private static void NormalizeEntry(LinkEntry item)
    {
        item.Slug ??= "";
        item.TargetUrl ??= "";
        item.Title ??= "";
        item.Description ??= "";
        item.ImageUrl ??= "";
        item.PublicLink ??= "";
    }

    public static bool IsValidSlug(string? slug) =>
        !string.IsNullOrEmpty(slug) && SafeSlugRegex.IsMatch(slug);

    public static bool IsSafeFileName(string? name) =>
        !string.IsNullOrEmpty(name) &&
        name != "." &&
        !name.Contains("..", StringComparison.Ordinal) &&
        SafeFileNameRegex.IsMatch(name);

    public static bool IsSafeHttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
