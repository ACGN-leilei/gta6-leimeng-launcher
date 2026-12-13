using System;
using System.Collections.Generic;
using System.IO;

namespace LeiMeng.Core;

/// <summary>
/// v1.34.15（玩家 m39929）：层更新一直下载失败时，先在玩家自己的电脑上找 —— 浏览器下好的 zip / exe
/// 大多就躺在「下载」目录、桌面或某个盘的根目录里，没必要再让他跑一遍浏览器。
/// 这里只做「找 + 打分」，装不装由人决定。
/// </summary>
public sealed class LocalPack
{
    public string Path = "";
    public string Name = "";
    public long Bytes;
    public DateTime Time;
    public int Score;
    public string Why = "";

    public string SizeText => GitHubService.HumanSize(Bytes);
    public string TimeText => Time.Year <= 1900 ? "" : Time.ToString("yy/MM/dd HH:mm");
}

public static class LocalPacks
{
    /// <summary>目标包名（下载目录里该有的名字）+ 层名 + 仓库，一起用来打分。</summary>
    public static List<LocalPack> Find(string layer, string repo, string wantName, int max = 12)
    {
        var keys = new List<string>();
        void Key(string? s)
        {
            s = (s ?? "").Trim().ToLowerInvariant();
            if (s.Length >= 3 && !keys.Contains(s)) keys.Add(s);
        }
        Key(layer);
        var parts = (repo ?? "").Split('/');
        if (parts.Length >= 2) { Key(parts[1]); Key(parts[0]); }
        // 层名与仓库名对不上时（ReVIctory / victory.exe）再补几个常见词
        Key("vodka"); Key("larp"); Key("darner"); Key("foxhound"); Key("victory");

        var want = (wantName ?? "").ToLowerInvariant();
        var self = "";
        try { self = System.Windows.Forms.Application.ExecutablePath ?? ""; } catch { }

        var found = new List<LocalPack>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var dir in Dirs())
        {
            string[] files;
            try
            {
                files = Directory.GetFiles(dir);
            }
            catch { continue; }
            int scanned = 0;
            foreach (var f in files)
            {
                if (++scanned > 4000) break;
                var name = Path.GetFileName(f);
                var low = name.ToLowerInvariant();
                if (low.EndsWith(".part") || low.Contains(".previous.exe")) continue;
                if (!(low.EndsWith(".zip") || low.EndsWith(".7z") || low.EndsWith(".rar") || low.EndsWith(".exe"))) continue;
                // 启动器自己的包不算层包
                if (low.Contains("蕾萌启动器") || low.Contains("leimenglauncher") || low.Contains("sha256sums")) continue;
                if (self.Length > 0 && string.Equals(f, self, StringComparison.OrdinalIgnoreCase)) continue;
                long bytes = 0; DateTime when = DateTime.MinValue;
                try { var fi = new FileInfo(f); bytes = fi.Length; when = fi.LastWriteTime; } catch { continue; }
                if (bytes < 256 * 1024) continue;

                int score = 0;
                string why = "";
                if (want.Length > 0 && low == want) { score += 8; why = I18n.T("文件名正好对得上"); }
                foreach (var k in keys)
                {
                    if (low.Contains(k)) { score += 4; if (why.Length == 0) why = I18n.F("文件名里有 {0}", k); break; }
                }
                if (low.EndsWith(".zip")) score += 2;
                else score += 1;
                if (bytes >= 4L * 1024 * 1024) score += 1;
                if (when > DateTime.Now.AddDays(-30)) score += 1;
                if (score < 4) continue;   // 低于这个分数基本是噪音（别的游戏的包）

                if (!seen.Add(f)) continue;
                found.Add(new LocalPack { Path = f, Name = name, Bytes = bytes, Time = when, Score = score, Why = why });
            }
        }

        found.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : b.Time.CompareTo(a.Time));
        // 名字命中（vodka-win64.zip / larp-...-FULL.zip / victory.exe 这种）优先：
        // 只要有一个对得上，就不再列「只是个大 zip」的噪音（别的游戏的包、测试残留）
        var named = found.FindAll(p => p.Why.Length > 0);
        var list = named.Count > 0 ? named : found;
        if (list.Count > max) list.RemoveRange(max, list.Count - max);
        return list;
    }

    /// <summary>要找的地方：下载 / 桌面 / 文档 / 临时目录 / 启动器自己的目录 / 各固定盘的根与 Downloads。</summary>
    private static IEnumerable<string> Dirs()
    {
        var set = new List<string>();
        void Add(string? p)
        {
            if (string.IsNullOrWhiteSpace(p)) return;
            try
            {
                if (Directory.Exists(p) && !set.Contains(p, StringComparer.OrdinalIgnoreCase)) set.Add(p);
            }
            catch { }
        }
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
        Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "下载"));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        Add(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        Add(Path.GetTempPath());
        Add(AppPaths.BaseDir);
        try { Add(AppPaths.DownloadDir()); } catch { }
        try
        {
            foreach (var d in DriveInfo.GetDrives())
            {
                if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                var root = d.RootDirectory.FullName;
                Add(root);
                Add(Path.Combine(root, "Downloads"));
                Add(Path.Combine(root, "下载"));
            }
        }
        catch { }
        return set;
    }
}
