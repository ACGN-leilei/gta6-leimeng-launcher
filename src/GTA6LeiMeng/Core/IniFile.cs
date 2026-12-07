using System.Text;

namespace LeiMeng.Core;

/// <summary>保留键顺序与未知键的极简 INI（Foxhound launcher.ini 用）。</summary>
public sealed class IniFile
{
    private readonly List<KeyValuePair<string, string>> _lines = new();

    public IReadOnlyList<KeyValuePair<string, string>> Entries => _lines;

    public static IniFile Load(string path)
    {
        var ini = new IniFile();
        if (!File.Exists(path)) return ini;
        foreach (var raw in File.ReadAllLines(path, Encoding.UTF8))
        {
            var line = raw.TrimEnd();
            if (line.Length == 0) continue;
            var idx = line.IndexOf('=');
            if (idx <= 0) { ini._lines.Add(new(line, "")); continue; }
            ini._lines.Add(new(line[..idx].Trim(), line[(idx + 1)..]));
        }
        return ini;
    }

    public string Get(string key, string fallback = "")
    {
        foreach (var kv in _lines)
            if (string.Equals(kv.Key, key, StringComparison.OrdinalIgnoreCase))
                return kv.Value;
        return fallback;
    }

    public bool GetBool(string key, bool fallback = false)
        => Get(key, fallback ? "1" : "0") is "1" or "true" or "True";

    public void Set(string key, string value)
    {
        for (int i = 0; i < _lines.Count; i++)
        {
            if (string.Equals(_lines[i].Key, key, StringComparison.OrdinalIgnoreCase))
            {
                _lines[i] = new(_lines[i].Key, value);
                return;
            }
        }
        _lines.Add(new(key, value));
    }

    public void SetAll(IEnumerable<KeyValuePair<string, string>> pairs)
    {
        foreach (var kv in pairs) Set(kv.Key, kv.Value);
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var sb = new StringBuilder();
        foreach (var kv in _lines)
        {
            if (string.IsNullOrEmpty(kv.Value) && kv.Key.Contains('=')) sb.AppendLine(kv.Key);
            else sb.AppendLine($"{kv.Key}={kv.Value}");
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }
}
