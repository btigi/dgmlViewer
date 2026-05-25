using System.IO;
using System.Text.Json;

namespace DgmlViewer.Services;

public sealed class RecentFilesService
{
    public const int MaxEntries = 10;

    readonly string _filePath;

    public RecentFilesService()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DgmlViewer");
        Directory.CreateDirectory(dir);
        _filePath = Path.Combine(dir, "recent-files.json");
    }

    public List<string> Read()
    {
        try
        {
            if (!File.Exists(_filePath))
            { 
                return [];
            }

            var json = File.ReadAllText(_filePath);
            var arr = JsonSerializer.Deserialize<List<string>>(json);
            return DedupeExisting(arr);
        }
        catch
        {
            return [];
        }
    }

    public void Add(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        { 
            return;
        }

        string? full = TryFullPath(path.Trim()) ?? path.Trim();
        var list = Read();
        list.RemoveAll(p => PathsEqual(p, full));
        list.Insert(0, full);
        if (list.Count > MaxEntries)
        { 
            list.RemoveRange(MaxEntries, list.Count - MaxEntries);
        }

        Persist(list);
    }

    List<string> DedupeExisting(IEnumerable<string>? source)
    {
        var ordered = source?.Where(static p => !string.IsNullOrWhiteSpace(p)) ?? Enumerable.Empty<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        foreach (var p in ordered)
        {
            string? normalized = TryFullPath(p.Trim());

            if (normalized == null || !seen.Add(normalized))
            { 
                continue;
            }

            if (File.Exists(normalized))
            { 
                result.Add(normalized);
            }
        }

        while (result.Count > MaxEntries)
        { 
            result.RemoveAt(result.Count - 1);
        }

        return result;
    }

    static string? TryFullPath(string p)
    {
        try
        {
            return Path.GetFullPath(p);
        }
        catch
        {
            return null;
        }
    }

    static bool PathsEqual(string a, string b)
    {
        try
        {
            return PathsEqualUnchecked(Path.GetFullPath(a), Path.GetFullPath(b));
        }
        catch
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }

    static bool PathsEqualUnchecked(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    void Persist(List<string> entries)
    {
        try
        {
            var json = JsonSerializer.Serialize(entries, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_filePath, json);
        }
        catch
        {
            // :(
        }
    }
}