using System.Text.Json;
using FbLinkTool.Models;

namespace FbLinkTool.Services;

/// <summary>
/// Luu lich su link da tao tren may local (khong lien quan den file se upload
/// len host). Dung de hien thi danh sach, copy lai link, xoa link.
/// </summary>
public class LinkStore
{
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
            if (!File.Exists(_path)) return new List<LinkEntry>();
            var json = File.ReadAllText(_path);
            if (string.IsNullOrWhiteSpace(json)) return new List<LinkEntry>();
            return JsonSerializer.Deserialize<List<LinkEntry>>(json) ?? new List<LinkEntry>();
        }
    }

    public void Save(List<LinkEntry> entries)
    {
        lock (_lock)
        {
            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_path, json);
        }
    }

    public void Add(LinkEntry entry)
    {
        var entries = Load();
        entries.Insert(0, entry);
        Save(entries);
    }

    public void Remove(string slug)
    {
        var entries = Load();
        entries.RemoveAll(e => e.Slug == slug);
        Save(entries);
    }

    public bool SlugExists(string slug)
    {
        return Load().Any(e => e.Slug.Equals(slug, StringComparison.OrdinalIgnoreCase));
    }
}
