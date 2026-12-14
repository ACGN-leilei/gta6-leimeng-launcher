using System.IO.Compression;
using System.Text.Json;

namespace LeiMeng.Core;

public sealed class SaveEntry
{
    public string Source = "";        // ReVIctory / Darner
    public string Home = "";          // E:\ReVIctory-Data
    public string DataRoot = "";      // ...\data
    public string ProfileId = "";     // 7952987A
    public string TitleId = "";       // 0009000000000001
    public string Container = "";     // ...\saves\<title>\<guid>
    public DateTime Time = DateTime.MinValue;
    public long Bytes;
    public int Files;
    public string GameVersion = "";

    public string Platform => "Xbox Series X|S";
    public string SizeText => GitHubService.HumanSize(Bytes);
    public string TimeText => Time == DateTime.MinValue ? "—" : Time.ToString("yyyy-MM-dd HH:mm");
    public string Name => $"{Source} · {ProfileId}";

    // v1.7.7：游玩时间（启动器统计，累计到本存档保存时间为止）/ 当前章节 / 通关情况
    public double PlayedSeconds;
    public bool HasProgress;
    public string PlayedText => PlayedSeconds < 60 ? I18n.T("未记录") : PlayTime.Human(PlayedSeconds);
    public double TotalSeconds;                       // v1.7.7：启动器累计游玩时长（不截止到存档时间）
    public string TotalText => PlayTime.Human(TotalSeconds);
    public string PlayLine => PlayedSeconds < 60 ? TotalText : PlayedText + I18n.T("（保存时）· 累计 ") + TotalText;
    public string ChapterText => HasProgress ? LeiMeng.Core.I18n.T("读不到 · 存档正文加密") : LeiMeng.Core.I18n.T("这份容器还没有进度");
    public string ClearText => HasProgress ? LeiMeng.Core.I18n.T("读不到 · 存档正文加密") : LeiMeng.Core.I18n.T("未开始 · 空存档");
}

public sealed class SaveBackup
{
    public string Source = "";
    public string ProfileId = "";
    public string TitleId = "";
    public string Dir = "";
    public DateTime Time = DateTime.MinValue;
    public long Bytes;
    public int Files;
    public string GameVersion = "";
    // v1.34.3：这份备份里含几个存档槽（游戏内加载界面的一行 = 一个 SARC 槽）；旧备份没有这两个字段，运行时补算
    public int Slots;
    public string SlotKeys = "";

    public string SizeText => GitHubService.HumanSize(Bytes);
    // 与存档页统一成游戏内那种时间写法
    public string TimeText => Time == DateTime.MinValue ? "—" : Time.ToString("yy/MM/dd HH:mm");
    public string TitleText => I18n.F("备份 · {0}", TimeText);
    public string SlotText => Slots <= 0 ? I18n.T("容器副本") : I18n.F("{0} 个存档槽", Slots);
}


/// <summary>v1.34.2：按「存档槽」看存档 —— 游戏内加载界面里一条存档就是一个 SARC000x 槽。
/// 各兼容层跑的是同一个游戏本体、同一份存档，所以这里按槽归并去重，只留最新的那份。</summary>
public sealed class SaveSlot
{
    public string Layer = "";          // 内部键：larp / vodka / Darner ...
    public string Home = "";
    public string DataRoot = "";
    public string ProfileId = "";
    public string TitleId = "";
    public string Container = "";      // ...\\saves\\<title>\\<guid>
    public string SlotDir = "";        // ...\\<guid>\\SARC0015~xxxx
    public string SlotKey = "";        // SARC0015
    public int Index;                  // 15
    public string Version = "";        // v540
    public DateTime Time = DateTime.MinValue;
    public long Bytes;
    public int Files;
    public List<string> Layers = new();   // 哪些层里有同一份槽（去重后多于 1 个说明都存过）

    public string Platform => "Xbox Series X|S";
    public bool Auto => Index >= 10;
    public string SlotLabel => Auto ? I18n.T("自动保存") : I18n.F("存档槽 {0}", Index + 1);
    // 游戏内加载界面的时间写法就是 26/12/12 20:16，这里对齐同一格式
    public string TimeText => Time == DateTime.MinValue ? "—" : Time.ToString("yy/MM/dd HH:mm");
    public string SizeText => GitHubService.HumanSize(Bytes);
    public string LayerText => Layers.Count == 0 ? AutoBoot.Label(Layer) : I18n.F("所有层共用 · {0} 份副本", Layers.Count);
}

/// <summary>v1.34.28：导出 zip 里的一个存档槽（导入时也按它让用户选全部 / 单个）。</summary>
public sealed class SaveZipSlot
{
    public string Key = "";
    public string Folder = "";
    public DateTime Time = DateTime.MinValue;
    public long Bytes;
    public int Files;
    public string TimeText => Time == DateTime.MinValue ? "—" : Time.ToString("yy/MM/dd HH:mm");
    public string SizeText => GitHubService.HumanSize(Bytes);
}

/// <summary>v1.34.28：一个存档 zip 的结构检查结果 —— 里面有哪些槽、是不是整份容器。</summary>
public sealed class SaveZipInfo
{
    public List<SaveZipSlot> Slots = new();
    public bool FullContainer;
    public string Error = "";
    public bool Ok => Error.Length == 0;
}

/// <summary>
/// 存档管理器：扫描各兼容层 data 目录下的 Xbox GDK 容器存档，
/// 支持查看目录 / 一键删除 / 一键备份 / 一键替换 / 跨兼容层互转。
/// </summary>
public static class SaveManager
{
    public static readonly (string name, string home)[] Sources = Array.Empty<(string, string)>();

    public static (string name, string home)[] HomesOf(AppConfig cfg) => new[]
    {
        // v1.33.8：顺序与启动方式下拉一致（vodka → larp → Darner → Foxhound → ReVIctory）
        ("vodka", cfg.VodkaHome),
        ("larp", cfg.LarpHome),
        ("Darner", cfg.DarnerHome),
        ("Foxhound", cfg.FoxhoundHome),
        ("ReVIctory", cfg.RevictoryHome)
    };

    /// <summary>v1.24.0：启动器自己的「通用存档库」—— 所有层共用同一份存档。
    /// 放在启动器目录下（不放在任何层的数据目录里），各层启动前由 SyncUniversal 同步进当前层，
    /// 这样换层、换兼容层版本、重装层都不会丢进度。</summary>
    public static string UniversalRoot(AppConfig cfg) =>
        string.IsNullOrWhiteSpace(cfg.SaveUniversalDir)
            ? Path.Combine(AppPaths.BaseDir, "saves-universal")
            : cfg.SaveUniversalDir;

    /// <summary>扫描根：三层各自的 data 目录 + 启动器通用存档库。</summary>
    public static (string name, string home, string data)[] RootsOf(AppConfig cfg) => new[]
    {
        ("vodka", cfg.VodkaHome, Path.Combine(cfg.VodkaHome, "data")),
        ("larp", cfg.LarpHome, Path.Combine(cfg.LarpHome, "data")),
        ("Darner", cfg.DarnerHome, Path.Combine(cfg.DarnerHome, "data")),
        ("Foxhound", cfg.FoxhoundHome, Path.Combine(cfg.FoxhoundHome, "data")),
        ("ReVIctory", cfg.RevictoryHome, Path.Combine(cfg.RevictoryHome, "data")),
        (LeiMeng.Core.I18n.T("通用库"), UniversalRoot(cfg), UniversalRoot(cfg))
    };

    public static string BackupRoot(AppConfig cfg) =>
        string.IsNullOrWhiteSpace(cfg.SaveBackupDir)
            ? Path.Combine(AppPaths.BaseDir, "saves-backup")
            : cfg.SaveBackupDir;

    public static List<SaveEntry> Scan(AppConfig cfg)
    {
        var list = new List<SaveEntry>();
        var version = GameVersion.Detect(cfg.ResolvedGameDir()).Version;
        var playedTotal = PlayTime.Total();
        foreach (var (name, home, data) in RootsOf(cfg))
        {
            try
            {
                if (!Directory.Exists(data)) continue;
                foreach (var profileDir in Directory.GetDirectories(data))
                {
                    var savesDir = Path.Combine(profileDir, "saves");
                    if (!Directory.Exists(savesDir)) continue;
                    foreach (var titleDir in Directory.GetDirectories(savesDir))
                    {
                        foreach (var container in Directory.GetDirectories(titleDir))
                        {
                            var (bytes, files, time) = Measure(container);
                            list.Add(new SaveEntry
                            {
                                Source = name,
                                Home = home,
                                DataRoot = data,
                                ProfileId = Path.GetFileName(profileDir),
                                TitleId = Path.GetFileName(titleDir),
                                Container = container,
                                Bytes = bytes,
                                Files = files,
                                Time = time,
                                GameVersion = version,
                                PlayedSeconds = PlayTime.Before(time),
                                TotalSeconds = playedTotal,
                                HasProgress = SaveProgress.Inspect(container).HasArc
                            });
                        }
                    }
                }
            }
            catch (Exception ex) { Logger.Warn($"扫描 {name} 存档失败：" + ex.Message); }
        }
        return list.OrderByDescending(e => e.Time).ToList();
    }

    private static (long bytes, int files, DateTime time) Measure(string dir)
    {
        long bytes = 0; int files = 0; var time = Directory.GetLastWriteTime(dir);
        try
        {
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
            {
                try
                {
                    var fi = new FileInfo(f);
                    bytes += fi.Length; files++;
                    if (fi.LastWriteTime > time) time = fi.LastWriteTime;
                }
                catch { }
            }
        }
        catch { }
        return (bytes, files, time);
    }

    public static (bool ok, string message) Delete(SaveEntry e)
    {
        try
        {
            if (!Directory.Exists(e.Container)) return (false, LeiMeng.Core.I18n.T("存档目录已不存在"));
            Directory.Delete(e.Container, true);
            return (true, LeiMeng.Core.I18n.T("已删除存档：") + e.Container);
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("删除失败：") + ex.Message); }
    }

    public static (bool ok, string message) Backup(AppConfig cfg, SaveEntry e)
    {
        try
        {
            if (!Directory.Exists(e.Container)) return (false, LeiMeng.Core.I18n.T("存档目录已不存在"));
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var dest = Path.Combine(BackupRoot(cfg), $"{e.Source}-{e.ProfileId}-{stamp}");
            Directory.CreateDirectory(dest);
            CopyDir(e.Container, dest);

            var meta = new SaveBackup
            {
                Source = e.Source, ProfileId = e.ProfileId, TitleId = e.TitleId, Dir = dest,
                Time = DateTime.Now, GameVersion = e.GameVersion
            };
            var (bytes, files, _) = Measure(dest);
            meta.Bytes = bytes; meta.Files = files;
            System.IO.File.WriteAllText(Path.Combine(dest, "backup.json"), JsonSerializer.Serialize(meta,
                new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            return (true, LeiMeng.Core.I18n.F("已备份到 {0}（{1}）", (dest), (GitHubService.HumanSize(bytes))));
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("备份失败：") + ex.Message); }
    }

    public static List<SaveBackup> Backups(AppConfig cfg)
    {
        var list = new List<SaveBackup>();
        try
        {
            var root = BackupRoot(cfg);
            if (!Directory.Exists(root)) return list;
            foreach (var dir in Directory.GetDirectories(root))
            {
                var metaFile = Path.Combine(dir, "backup.json");
                SaveBackup? meta = null;
                if (System.IO.File.Exists(metaFile))
                {
                    try { meta = JsonSerializer.Deserialize<SaveBackup>(System.IO.File.ReadAllText(metaFile)); } catch { }
                }
                meta ??= new SaveBackup { Source = LeiMeng.Core.I18n.T("未知"), Dir = dir, Time = Directory.GetLastWriteTime(dir) };
                meta.Dir = dir;
                var (bytes, files, time) = Measure(dir);
                meta.Bytes = bytes; meta.Files = files;
                var (slots, keys) = SlotsIn(dir);
                meta.Slots = slots; meta.SlotKeys = keys;
                if (meta.Time == DateTime.MinValue) meta.Time = time;
                list.Add(meta);
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("读备份列表失败：") + ex.Message); }
        return list.OrderByDescending(b => b.Time).ToList();
    }

    /// <summary>一键替换：把备份内容还原到目标存档目录（还原前先自动备份当前存档）。</summary>
    public static (bool ok, string message) Restore(AppConfig cfg, SaveBackup backup, SaveEntry target)
    {
        try
        {
            if (!Directory.Exists(backup.Dir)) return (false, LeiMeng.Core.I18n.T("备份目录不存在"));
            if (Directory.Exists(target.Container))
            {
                var (ok, msg) = Backup(cfg, target);
                if (!ok) return (false, LeiMeng.Core.I18n.T("还原前备份失败：") + msg);
                Directory.Delete(target.Container, true);
            }
            Directory.CreateDirectory(target.Container);
            CopyDir(backup.Dir, target.Container);
            var skip = Path.Combine(target.Container, "backup.json");
            if (System.IO.File.Exists(skip)) System.IO.File.Delete(skip);
            return (true, LeiMeng.Core.I18n.F("已用 {0} 的备份替换 {1} 存档", (backup.TimeText), (target.Source)));
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("替换失败：") + ex.Message); }
    }

    /// <summary>v1.34.3：一份备份里含几个存档槽 —— 备份是整份容器的副本，槽就是目录里的 SARC* 子目录。</summary>
    public static (int slots, string keys) SlotsIn(string dir)
    {
        var keys = new List<string>();
        try
        {
            if (!Directory.Exists(dir)) return (0, "");
            foreach (var slot in Directory.GetDirectories(dir))
            {
                var key = Path.GetFileName(slot).Split('~')[0];
                if (key.StartsWith("SARC", StringComparison.OrdinalIgnoreCase)) keys.Add(key);
            }
        }
        catch { }
        keys.Sort(StringComparer.OrdinalIgnoreCase);
        return (keys.Count, string.Join(" · ", keys));
    }

    /// <summary>v1.34.3：一份备份能还原到哪些容器 —— 各层跑同一个游戏本体、共用同一份存档，
    /// 所以每层 data 里那个同名容器都要覆盖，否则进另一层看到的还是旧进度。</summary>
    public static List<SaveEntry> TargetsOf(AppConfig cfg, SaveBackup b) =>
        Scan(cfg).Where(e => string.Equals(e.ProfileId, b.ProfileId, StringComparison.OrdinalIgnoreCase)
                          && string.Equals(e.TitleId, b.TitleId, StringComparison.OrdinalIgnoreCase)).ToList();

    /// <summary>v1.34.3：一键还原 —— 把备份覆盖回每一层里的同一个容器（每覆盖一份前都自动再备份当前存档）。</summary>
    public static (bool ok, string message) RestoreAll(AppConfig cfg, SaveBackup backup)
    {
        try
        {
            if (!Directory.Exists(backup.Dir)) return (false, LeiMeng.Core.I18n.T("备份目录不存在"));
            var targets = TargetsOf(cfg, backup);
            if (targets.Count == 0)
                return (false, LeiMeng.Core.I18n.T("找不到可还原的容器 —— 先启动一次游戏让它生成存档容器，再回来还原"));
            var names = new List<string>();
            foreach (var t in targets)
            {
                if (Directory.Exists(t.Container))
                {
                    var (bok, bmsg) = Backup(cfg, t);
                    if (!bok) return (false, LeiMeng.Core.I18n.T("还原前备份失败：") + bmsg);
                    Directory.Delete(t.Container, true);
                }
                Directory.CreateDirectory(t.Container);
                CopyDir(backup.Dir, t.Container);
                var skip = Path.Combine(t.Container, "backup.json");
                if (System.IO.File.Exists(skip)) System.IO.File.Delete(skip);
                names.Add(AutoBoot.Label(t.Source));
            }
            return (true, LeiMeng.Core.I18n.F("已用 {0} 的备份还原到 {1} 处：{2}", (backup.TimeText), (names.Count), (string.Join(" / ", names))));
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("还原失败：") + ex.Message); }
    }

    /// <summary>v1.29.4：删掉一份备份目录 —— 只动 saves-backup 里的副本，存档本体不受影响。
    /// 会先确认目标确实在备份根下，避免参数被改坏时删到别的目录。</summary>
    public static (bool ok, string message) DeleteBackup(AppConfig cfg, SaveBackup b)
    {
        try
        {
            var root = Path.GetFullPath(BackupRoot(cfg));
            var full = Path.GetFullPath(b.Dir);
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return (false, LeiMeng.Core.I18n.T("备份目录不在备份根下，已拒绝删除"));
            if (!Directory.Exists(full)) return (false, LeiMeng.Core.I18n.T("备份目录已不存在"));
            Directory.Delete(full, true);
            return (true, LeiMeng.Core.I18n.T("已删除备份：") + full);
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("删除失败：") + ex.Message); }
    }

    /// <summary>把存档复制到另一个兼容层（同 platform 的 Xbox 容器可直接互转）。</summary>
    public static (bool ok, string message) CopyTo(SaveEntry e, string targetHome)
    {
        try
        {
            if (!Directory.Exists(e.Container)) return (false, LeiMeng.Core.I18n.T("存档目录已不存在"));
            var dest = Path.Combine(targetHome, "data", e.ProfileId, "saves", e.TitleId, Path.GetFileName(e.Container));
            Directory.CreateDirectory(dest);
            CopyDir(e.Container, dest);
            return (true, LeiMeng.Core.I18n.T("已复制到：") + dest);
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("复制失败：") + ex.Message); }
    }

    /// <summary>v1.24.0：按「目标层」名字复制 —— 支持 Darner / Foxhound / ReVIctory / 通用库。
    /// 通用库的目录结构刻意和层的 data 目录一模一样，同步时可以直接整棵拷。</summary>
    public static (bool ok, string message) CopyToTarget(AppConfig cfg, SaveEntry e, string targetName)
    {
        try
        {
            var hit = RootsOf(cfg).FirstOrDefault(r => string.Equals(r.name, targetName, StringComparison.OrdinalIgnoreCase));
            if (hit.name == null) return (false, LeiMeng.Core.I18n.T("没有这个目标层：") + targetName);
            if (!Directory.Exists(e.Container)) return (false, LeiMeng.Core.I18n.T("存档目录已不存在"));
            var dest = Path.Combine(hit.data, e.ProfileId, "saves", e.TitleId, Path.GetFileName(e.Container));
            Directory.CreateDirectory(dest);
            CopyDir(e.Container, dest);
            var note = hit.name == LeiMeng.Core.I18n.T("通用库") ? LeiMeng.Core.I18n.T("（通用库是所有层共用的一份，下次进任何层都会自动同步过去）") : "";
            return (true, LeiMeng.Core.I18n.F("已复制 {0} 存档到 {1}{2}：{3}", (e.Source), (hit.name), (note), (dest)));
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("复制失败：") + ex.Message); }
    }

    /// <summary>v1.24.0：从「目标层」里删掉这一份存档（只删那层的副本，不动别的层）。</summary>
    public static (bool ok, string message) DeleteFromTarget(AppConfig cfg, SaveEntry e, string targetName)
    {
        try
        {
            var hit = RootsOf(cfg).FirstOrDefault(r => string.Equals(r.name, targetName, StringComparison.OrdinalIgnoreCase));
            if (hit.name == null) return (false, LeiMeng.Core.I18n.T("没有这个目标层：") + targetName);
            var dest = Path.Combine(hit.data, e.ProfileId, "saves", e.TitleId, Path.GetFileName(e.Container));
            if (!Directory.Exists(dest)) return (false, LeiMeng.Core.I18n.F("{0} 里没有这份存档：{1}", (hit.name), (dest)));
            Directory.Delete(dest, true);
            return (true, LeiMeng.Core.I18n.F("已从 {0} 删除：{1}", (hit.name), (dest)));
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("删除失败：") + ex.Message); }
    }

    /// <summary>v1.24.0：把一份存档「升级」成启动器通用存档 —— 写进通用库并同步到所有层。
    /// 升级后换层、换兼容层版本、重装层都不会丢，新层启动时会自动带上。</summary>
    public static (bool ok, string message) Promote(AppConfig cfg, SaveEntry e)
    {
        try
        {
            if (!Directory.Exists(e.Container)) return (false, LeiMeng.Core.I18n.T("存档目录已不存在"));
            var root = UniversalRoot(cfg);
            var dest = Path.Combine(root, e.ProfileId, "saves", e.TitleId, Path.GetFileName(e.Container));
            Directory.CreateDirectory(dest);
            CopyDir(e.Container, dest);
            var n = SyncAll(cfg);
            return (true, LeiMeng.Core.I18n.F("已把 {0} · {1} 升级为通用存档（{2}）· 同步到 {3} 处", (e.Source), (e.ProfileId), (dest), (n)));
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("升级失败：") + ex.Message); }
    }

    /// <summary>v1.24.0：合并「所有层 + 通用库」里的同一份存档，取最新的一份，写回通用库与每一层。
    /// 这样任一层里存过的进度都不会被别的层覆盖，进哪层都是同一份存档。</summary>
    public static int SyncAll(AppConfig cfg)
    {
        int writes = 0;
        try
        {
            var roots = RootsOf(cfg);
            var root = UniversalRoot(cfg);
            Directory.CreateDirectory(root);
            // profile / title / container → 最新的那份（容器目录, 时间, 字节）
            var best = new Dictionary<string, (string dir, DateTime time, long bytes)>(StringComparer.OrdinalIgnoreCase);
            foreach (var r in roots)
            {
                if (!Directory.Exists(r.data)) continue;
                foreach (var profile in Directory.GetDirectories(r.data))
                {
                    var saves = Path.Combine(profile, "saves");
                    if (!Directory.Exists(saves)) continue;
                    foreach (var title in Directory.GetDirectories(saves))
                    foreach (var container in Directory.GetDirectories(title))
                    {
                        var key = Path.GetFileName(profile) + "/" + Path.GetFileName(title) + "/" + Path.GetFileName(container);
                        var (bytes, _, time) = Measure(container);
                        if (best.TryGetValue(key, out var old) && time <= old.time && bytes <= old.bytes) continue;
                        best[key] = (container, time, bytes);
                    }
                }
            }
            foreach (var kv in best)
            {
                var parts = kv.Key.Split('/');
                if (parts.Length != 3) continue;
                var rel = Path.Combine(parts[0], "saves", parts[1], parts[2]);
                foreach (var r in roots)
                {
                    // 只用过的层才有 data 目录；没跑过的层别替它建，等它自己第一次起来时再同步进去
                    if (!Directory.Exists(r.data)) continue;
                    var dest = Path.Combine(r.data, rel);
                    if (string.Equals(Path.GetFullPath(dest), Path.GetFullPath(kv.Value.dir), StringComparison.OrdinalIgnoreCase)) continue;
                    try
                    {
                        var (db, _, dt) = Directory.Exists(dest) ? Measure(dest) : (0L, 0, DateTime.MinValue);
                        if (Directory.Exists(dest) && dt >= kv.Value.time && db >= kv.Value.bytes) continue;
                        if (Directory.Exists(dest)) Directory.Delete(dest, true);
                        Directory.CreateDirectory(dest);
                        CopyDir(kv.Value.dir, dest);
                        writes++;
                    }
                    catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("同步存档到 ") + r.name + LeiMeng.Core.I18n.T(" 失败：") + ex.Message); }
                }
            }
            if (writes > 0) Logger.Info($"[存档] 通用存档同步：写了 {writes} 处（层与通用库取最新一份）");
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("通用存档同步失败：") + ex.Message); }
        return writes;
    }

    /// <summary>v1.12.0：把选中的存档容器打包成一个 zip，方便换机 / 分享 / 长期留档。</summary>
    public static (bool ok, string message, string path) Export(SaveEntry e, string? zipPath = null)
    {
        try
        {
            if (!Directory.Exists(e.Container)) return (false, LeiMeng.Core.I18n.T("存档目录已不存在"), "");
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var dest = string.IsNullOrWhiteSpace(zipPath)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                               $"{e.Source}-{e.ProfileId}-{stamp}.zip")
                : zipPath!;
            if (System.IO.File.Exists(dest)) System.IO.File.Delete(dest);
            System.IO.Compression.ZipFile.CreateFromDirectory(e.Container, dest,
                System.IO.Compression.CompressionLevel.Optimal, false);
            var size = new FileInfo(dest).Length;
            return (true, LeiMeng.Core.I18n.F("已导出 {0}（{1}）", (dest), (GitHubService.HumanSize(size))), dest);
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("导出失败：") + ex.Message, ""); }
    }

    /// <summary>v1.12.0：把导出的 zip 解回目标存档容器（覆盖前先自动备份当前存档）。
    /// v1.15.0：先认格式 —— PS5 存档（PPSA38500 / sdimg_* / memory.dat）与 Darner、Foxhound 跑的 Xbox Series 版
    /// 容器格式完全不同，导进去游戏读不到，直接拦下并说明；zip 里若所有文件同处一个顶层目录（别人的压缩包常见），
    /// 自动剥掉这一层再解，否则会解出 PPSA38500/xxx 这种游戏不认的多余子目录。</summary>
    public static (bool ok, string message) Import(AppConfig cfg, SaveEntry target, string zipPath)
    {
        try
        {
            if (!System.IO.File.Exists(zipPath)) return (false, LeiMeng.Core.I18n.T("找不到 zip：") + zipPath);

            // ① 先扫一遍条目：认 PS5 格式、找公共顶层目录
            int files = 0, ps5 = 0;
            string root = "";
            bool sameRoot = true;
            using (var zip = System.IO.Compression.ZipFile.OpenRead(zipPath))
            {
                foreach (var en in zip.Entries)
                {
                    var name = en.FullName.Replace('\\', '/');
                    if (name.EndsWith("/", StringComparison.Ordinal)) continue;
                    files++;
                    var up = name.ToUpperInvariant();
                    if (up.Contains("SDIMG_") || up.Contains("PPSA") || up.EndsWith("/MEMORY.DAT", StringComparison.Ordinal)) ps5++;

                    var cut = name.IndexOf('/');
                    var top = cut > 0 ? name.Substring(0, cut) : "";
                    if (top.Length == 0) sameRoot = false;
                    if (root.Length == 0) root = top;
                    else if (!string.Equals(top, root, StringComparison.OrdinalIgnoreCase)) sameRoot = false;
                }
            }
            if (files == 0) return (false, LeiMeng.Core.I18n.T("这个 zip 是空的，里面没有存档文件"));
            if (ps5 > 0)
                return (false,
                    "这是 PS5 存档（内部是 PPSA38500 / sdimg_* 与 memory.dat），导进去游戏读不到 —— "
                    + LeiMeng.Core.I18n.T("Darner 与 Foxhound 跑的是 Xbox Series 版，存档容器格式完全不同，两者不通用。")
                    + LeiMeng.Core.I18n.T("需要用 GTA6 的 Xbox 存档包（解压后是 Player~xxxx / SettingsProfileSettings~xxxx 这种 7 个文件）。"));
            var strip = sameRoot && root.Length > 0 ? root + "/" : "";

            if (Directory.Exists(target.Container))
            {
                var (bok, bmsg) = Backup(cfg, target);
                if (!bok) return (false, LeiMeng.Core.I18n.T("导入前备份失败：") + bmsg);
                Directory.Delete(target.Container, true);
            }
            Directory.CreateDirectory(target.Container);

            if (strip.Length == 0)
            {
                System.IO.Compression.ZipFile.ExtractToDirectory(zipPath, target.Container, true);
            }
            else
            {
                using var zip = System.IO.Compression.ZipFile.OpenRead(zipPath);
                foreach (var en in zip.Entries)
                {
                    var name = en.FullName.Replace('\\', '/');
                    if (name.EndsWith("/", StringComparison.Ordinal)) continue;
                    if (!name.StartsWith(strip, StringComparison.OrdinalIgnoreCase)) continue;
                    var rel = name.Substring(strip.Length);
                    if (rel.Length == 0) continue;
                    var dest = Path.Combine(target.Container, rel.Replace('/', Path.DirectorySeparatorChar));
                    var dir = Path.GetDirectoryName(dest);
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir!);
                    en.ExtractToFile(dest, true);
                }
            }

            // ② 顺手清掉以前误导入留下的 PS5 残留（游戏扫到不认识的容器会当成损坏存档）
            foreach (var dir in Directory.GetDirectories(target.Container))
            {
                var n = Path.GetFileName(dir);
                if (n.StartsWith("PPSA", StringComparison.OrdinalIgnoreCase) || n.StartsWith("sdimg_", StringComparison.OrdinalIgnoreCase))
                {
                    try { Directory.Delete(dir, true); Logger.Warn(LeiMeng.Core.I18n.T("[存档] 清掉上次误导入的 PS5 残留目录 ") + n); }
                    catch { }
                }
            }

            var note = strip.Length > 0 ? LeiMeng.Core.I18n.T("（已剥掉压缩包里的 ") + strip.TrimEnd('/') + LeiMeng.Core.I18n.T(" 这一层）") : "";
            return (true, LeiMeng.Core.I18n.F("已导入 {0}{1} → {2} · {3}", (Path.GetFileName(zipPath)), (note), (target.Source), (target.ProfileId)));
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("导入失败：") + ex.Message); }
    }


    /// <summary>v1.34.28：把容器里的全部存档槽或单个槽导出成 zip。slotKey 为空 = 整份容器（含全部槽与设置文件）。</summary>
    public static (bool ok, string message, string path) ExportSlots(string container, string? slotKey, string? zipPath = null)
    {
        try
        {
            if (!Directory.Exists(container)) return (false, I18n.T("存档目录已不存在"), "");
            var slotDirs = Directory.GetDirectories(container).Where(d => IsSlotFolder(Path.GetFileName(d))).ToList();
            if (slotKey == null && slotDirs.Count == 0) return (false, I18n.T("这个容器里没有存档槽"), "");
            string? one = null;
            if (slotKey != null)
            {
                one = slotDirs.FirstOrDefault(d => string.Equals(SlotKeyOf(Path.GetFileName(d)), slotKey, StringComparison.OrdinalIgnoreCase));
                if (one == null) return (false, I18n.F("没有找到存档槽 {0}", slotKey), "");
            }
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var dest = string.IsNullOrWhiteSpace(zipPath)
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    (slotKey ?? "all") + "-" + stamp + ".zip")
                : zipPath!;
            if (System.IO.File.Exists(dest)) System.IO.File.Delete(dest);
            if (one == null)
            {
                ZipFile.CreateFromDirectory(container, dest, CompressionLevel.Optimal, false);
                var size = new FileInfo(dest).Length;
                return (true, I18n.F("已导出全部存档（{0} 个槽）：{1}（{2}）", slotDirs.Count, dest, GitHubService.HumanSize(size)), dest);
            }
            using (var fs = new FileStream(dest, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                var root = Path.GetFullPath(container).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                foreach (var file in Directory.GetFiles(one, "*", SearchOption.AllDirectories))
                {
                    var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
                    zip.CreateEntryFromFile(file, rel, CompressionLevel.Optimal);
                }
            }
            var sz = new FileInfo(dest).Length;
            return (true, I18n.F("已导出单个存档 {0}：{1}（{2}）", slotKey, dest, GitHubService.HumanSize(sz)), dest);
        }
        catch (Exception ex) { return (false, I18n.T("导出失败：") + ex.Message, ""); }
    }

    /// <summary>v1.34.28：读 zip 结构 —— 列出里面的 SARC 存档槽，并判断是不是整份容器（含 Player / 设置文件）。</summary>
    public static SaveZipInfo InspectSaveZip(string zipPath)
    {
        var info = new SaveZipInfo();
        try
        {
            if (!System.IO.File.Exists(zipPath))
            {
                info.Error = I18n.T("找不到 zip：") + zipPath;
                return info;
            }
            var entries = new List<(string name, long len, DateTime time)>();
            int ps5 = 0;
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                foreach (var en in zip.Entries)
                {
                    var name = en.FullName.Replace('\\', '/').TrimStart('/');
                    if (name.Length == 0 || name.EndsWith("/", StringComparison.Ordinal)) continue;
                    long len = 0; try { len = en.Length; } catch { }
                    DateTime t = DateTime.MinValue; try { t = en.LastWriteTime.LocalDateTime; } catch { }
                    entries.Add((name, len, t));
                    var up = name.ToUpperInvariant();
                    if (up.Contains("SDIMG_") || up.Contains("PPSA") || up.EndsWith("/MEMORY.DAT", StringComparison.Ordinal)) ps5++;
                }
            }
            if (entries.Count == 0) { info.Error = I18n.T("这个 zip 是空的，里面没有存档文件"); return info; }
            if (ps5 > 0)
            {
                info.Error = "这是 PS5 存档（内部是 PPSA38500 / sdimg_* 与 memory.dat），导进去游戏读不到 —— "
                    + I18n.T("Darner 与 Foxhound 跑的是 Xbox Series 版，存档容器格式完全不同，两者不通用。")
                    + I18n.T("需要用 GTA6 的 Xbox 存档包（解压后是 Player~xxxx / SettingsProfileSettings~xxxx 这种 7 个文件）。");
                return info;
            }
            var strip = CommonStripOf(entries);
            var slots = new Dictionary<string, SaveZipSlot>(StringComparer.OrdinalIgnoreCase);
            foreach (var (name0, len, t) in entries)
            {
                var name = name0;
                if (strip.Length > 0)
                {
                    if (!name.StartsWith(strip, StringComparison.OrdinalIgnoreCase)) { info.FullContainer = true; continue; }
                    name = name.Substring(strip.Length);
                }
                var cut = name.IndexOf('/');
                if (cut <= 0) { info.FullContainer = true; continue; }
                var top = name.Substring(0, cut);
                if (!IsSlotFolder(top)) { info.FullContainer = true; continue; }
                var key = SlotKeyOf(top);
                if (!slots.TryGetValue(key, out var s)) slots[key] = s = new SaveZipSlot { Key = key, Folder = top };
                s.Files++; s.Bytes += len; if (t > s.Time) s.Time = t;
            }
            info.Slots = slots.Values.OrderBy(s => SlotIndex(s.Key)).ThenBy(s => s.Key, StringComparer.OrdinalIgnoreCase).ToList();
            if (info.Slots.Count == 0) info.Error = I18n.T("压缩包里没有找到存档槽（SARC0000 这种目录）");
        }
        catch (Exception ex) { info.Error = I18n.T("读取 zip 失败：") + ex.Message; }
        return info;
    }

    /// <summary>v1.34.28：导入全部存档。整份容器 zip 覆盖整个容器；只含槽的 zip 则把其中每个槽写进目标容器。</summary>
    public static (bool ok, string message) ImportAll(AppConfig cfg, SaveEntry target, string zipPath) =>
        ImportZip(cfg, target, zipPath, true, null);

    /// <summary>v1.34.28：只导入 zip 里的一个存档槽（按 SARC 编号覆盖目标容器里的同名槽）。</summary>
    public static (bool ok, string message) ImportSlot(AppConfig cfg, SaveEntry target, string zipPath, string slotKey) =>
        ImportZip(cfg, target, zipPath, false, slotKey);

    private static (bool ok, string message) ImportZip(AppConfig cfg, SaveEntry target, string zipPath, bool all, string? slotKey)
    {
        try
        {
            if (!System.IO.File.Exists(zipPath)) return (false, I18n.T("找不到 zip：") + zipPath);
            var info = InspectSaveZip(zipPath);
            if (!info.Ok) return (false, info.Error);
            if (info.Slots.Count == 0) return (false, I18n.T("压缩包里没有找到存档槽（SARC0000 这种目录）"));
            if (!all && (string.IsNullOrWhiteSpace(slotKey) || !info.Slots.Any(s => string.Equals(s.Key, slotKey, StringComparison.OrdinalIgnoreCase))))
                return (false, I18n.F("压缩包里没有存档槽 {0}", slotKey ?? ""));
            if (!Directory.Exists(target.Container)) Directory.CreateDirectory(target.Container);
            else
            {
                var (bok, bmsg) = Backup(cfg, target);
                if (!bok) return (false, I18n.T("导入前备份失败：") + bmsg);
            }

            var entries = new List<(string name, long len, DateTime time)>();
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                foreach (var en in zip.Entries)
                {
                    var name = en.FullName.Replace('\\', '/').TrimStart('/');
                    if (name.Length == 0 || name.EndsWith("/", StringComparison.Ordinal)) continue;
                    entries.Add((name, 0, DateTime.MinValue));
                }
            }
            var strip = CommonStripOf(entries);
            var fullReplace = all && info.FullContainer;
            if (fullReplace)
            {
                if (Directory.Exists(target.Container)) Directory.Delete(target.Container, true);
                Directory.CreateDirectory(target.Container);
                ExtractZipFiles(zipPath, strip, target.Container, null);
            }
            else
            {
                var chosen = all
                    ? info.Slots
                    : info.Slots.Where(s => string.Equals(s.Key, slotKey, StringComparison.OrdinalIgnoreCase)).ToList();
                foreach (var slot in chosen)
                {
                    foreach (var dir in Directory.GetDirectories(target.Container))
                    {
                        var dn = Path.GetFileName(dir);
                        if (IsSlotFolder(dn) && string.Equals(SlotKeyOf(dn), slot.Key, StringComparison.OrdinalIgnoreCase))
                        {
                            try { Directory.Delete(dir, true); } catch { }
                        }
                    }
                    var destSlot = Path.Combine(target.Container, slot.Folder);
                    Directory.CreateDirectory(destSlot);
                    ExtractZipFiles(zipPath, strip, destSlot, slot.Folder);
                }
            }

            // 顺手清掉以前误导入留下的 PS5 残留
            foreach (var dir in Directory.GetDirectories(target.Container))
            {
                var n = Path.GetFileName(dir);
                if (n.StartsWith("PPSA", StringComparison.OrdinalIgnoreCase) || n.StartsWith("sdimg_", StringComparison.OrdinalIgnoreCase))
                {
                    try { Directory.Delete(dir, true); Logger.Warn(I18n.T("[存档] 清掉上次误导入的 PS5 残留目录 ") + n); } catch { }
                }
            }

            if (all)
                return (true, I18n.F("已导入全部存档（{0} 个槽）→ {1} · {2}", info.Slots.Count, target.Source, target.ProfileId));
            return (true, I18n.F("已导入单个存档 {0} → {1} · {2}", slotKey ?? "", target.Source, target.ProfileId));
        }
        catch (Exception ex) { return (false, I18n.T("导入失败：") + ex.Message); }
    }

    private static void ExtractZipFiles(string zipPath, string strip, string destination, string? onlySlotFolder)
    {
        var destRoot = Path.GetFullPath(destination).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        using var zip = ZipFile.OpenRead(zipPath);
        foreach (var en in zip.Entries)
        {
            var name = en.FullName.Replace('\\', '/').TrimStart('/');
            if (name.Length == 0 || name.EndsWith("/", StringComparison.Ordinal)) continue;
            if (strip.Length > 0)
            {
                if (!name.StartsWith(strip, StringComparison.OrdinalIgnoreCase)) continue;
                name = name.Substring(strip.Length);
            }
            if (onlySlotFolder != null)
            {
                if (!name.StartsWith(onlySlotFolder + "/", StringComparison.OrdinalIgnoreCase)) continue;
                name = name.Substring(onlySlotFolder.Length + 1);
            }
            if (name.Length == 0) continue;
            var full = Path.GetFullPath(Path.Combine(destRoot, name.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(destRoot, StringComparison.OrdinalIgnoreCase)) continue; // 防 zip-slip
            var dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir!);
            en.ExtractToFile(full, true);
        }
    }

    private static string CommonStripOf(List<(string name, long len, DateTime time)> entries)
    {
        string root = ""; bool same = entries.Count > 0;
        foreach (var (name, _, _) in entries)
        {
            var cut = name.IndexOf('/');
            var top = cut > 0 ? name.Substring(0, cut) : "";
            if (top.Length == 0) same = false;
            if (root.Length == 0) root = top;
            else if (!string.Equals(top, root, StringComparison.OrdinalIgnoreCase)) same = false;
        }
        // 单个槽的 zip 顶层就是 SARCxxxx~guid，不能把槽目录当成外层剥掉
        return same && root.Length > 0 && !IsSlotFolder(root) ? root + "/" : "";
    }

    private static bool IsSlotFolder(string name)
    {
        if (name.Length <= 4 || !name.StartsWith("SARC", StringComparison.OrdinalIgnoreCase)) return false;
        var key = name.Split('~')[0];
        return key.Length > 4 && int.TryParse(key.Substring(4), out _);
    }

    private static string SlotKeyOf(string folder) => folder.Split('~')[0];

    private static int SlotIndex(string key) =>
        key.Length > 4 && int.TryParse(key.Substring(4), out var idx) ? idx : int.MaxValue;

    public static string SlotLabelOfKey(string key)
    {
        var idx = SlotIndex(key);
        if (idx == int.MaxValue) return key;
        return idx >= 10 ? I18n.T("自动保存") : I18n.F("存档槽 {0}", idx + 1);
    }

    private static int VersionNum(string dir)
    {
        var n = Path.GetFileName(dir);
        return n.Length > 1 && (n[0] == 'v' || n[0] == 'V') && int.TryParse(n.Substring(1), out var v) ? v : -1;
    }

    /// <summary>v1.34.2：扫描所有层里的存档槽（游戏内加载界面的一行 = 这里的一条）。
    /// 同一个容器槽在多层都有时只留时间最新的那份，层名记进 Layers 供显示。</summary>
    public static List<SaveSlot> ScanSlots(AppConfig cfg)
    {
        var best = new Dictionary<string, SaveSlot>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, home, data) in RootsOf(cfg))
        {
            try
            {
                if (!Directory.Exists(data)) continue;
                foreach (var profileDir in Directory.GetDirectories(data))
                {
                    var savesDir = Path.Combine(profileDir, "saves");
                    if (!Directory.Exists(savesDir)) continue;
                    foreach (var titleDir in Directory.GetDirectories(savesDir))
                    foreach (var container in Directory.GetDirectories(titleDir))
                    {
                        foreach (var slotDir in Directory.GetDirectories(container))
                        {
                            var slotKey = Path.GetFileName(slotDir).Split('~')[0];
                            if (!slotKey.StartsWith("SARC", StringComparison.OrdinalIgnoreCase)) continue;
                            if (!int.TryParse(slotKey.Substring(4), out var idx)) continue;

                            var verDir = Directory.GetDirectories(slotDir).OrderBy(VersionNum).LastOrDefault() ?? slotDir;
                            var zero = Path.Combine(verDir, "0");
                            var time = System.IO.File.Exists(zero) ? System.IO.File.GetLastWriteTime(zero) : Directory.GetLastWriteTime(slotDir);
                            var (bytes, files, _) = Measure(slotDir);

                            var key = Path.GetFileName(profileDir) + "/" + Path.GetFileName(titleDir) + "/" +
                                      Path.GetFileName(container) + "/" + slotKey;
                            best.TryGetValue(key, out var old);
                            if (old != null && time <= old.Time)
                            {
                                if (!old.Layers.Contains(name)) old.Layers.Add(name);
                                continue;
                            }
                            var slot = new SaveSlot
                            {
                                Layer = name, Home = home, DataRoot = data,
                                ProfileId = Path.GetFileName(profileDir), TitleId = Path.GetFileName(titleDir),
                                Container = container, SlotDir = slotDir, SlotKey = slotKey, Index = idx,
                                Version = Path.GetFileName(verDir), Time = time, Bytes = bytes, Files = files
                            };
                            if (old != null) slot.Layers.AddRange(old.Layers);
                            if (!slot.Layers.Contains(name)) slot.Layers.Add(name);
                            best[key] = slot;
                        }
                    }
                }
            }
            catch (Exception ex) { Logger.Warn("扫描 " + name + " 存档槽失败：" + ex.Message); }
        }
        return best.Values.OrderByDescending(s => s.Time).ToList();
    }

    /// <summary>v1.34.2：槽所属整个容器（备份 / 导出 / 导入都按容器做）。</summary>
    public static SaveEntry EntryOf(AppConfig cfg, SaveSlot s)
    {
        var (bytes, files, time) = Measure(s.Container);
        if (!Directory.Exists(s.Container)) { bytes = s.Bytes; files = s.Files; time = s.Time; }
        return new SaveEntry
        {
            Source = s.Layer, Home = s.Home, DataRoot = s.DataRoot,
            ProfileId = s.ProfileId, TitleId = s.TitleId, Container = s.Container,
            Bytes = bytes, Files = files, Time = time,
            GameVersion = GameVersion.Detect(cfg.ResolvedGameDir()).Version,
            PlayedSeconds = PlayTime.Before(s.Time),
            TotalSeconds = PlayTime.Total(),
            HasProgress = true
        };
    }

    /// <summary>v1.34.2：删掉游戏内的一个存档槽（删除前先把整个容器备份一份）。</summary>
    public static (bool ok, string message) DeleteSlot(AppConfig cfg, SaveSlot s)
    {
        try
        {
            if (!Directory.Exists(s.SlotDir)) return (false, LeiMeng.Core.I18n.T("这个存档槽已经不存在"));
            var (bok, bmsg) = Backup(cfg, EntryOf(cfg, s));
            if (!bok) return (false, LeiMeng.Core.I18n.T("删除前备份失败：") + bmsg);
            Directory.Delete(s.SlotDir, true);
            return (true, LeiMeng.Core.I18n.F("已删除 {0}（{1}）· 删除前自动备份：{2}", (s.SlotLabel), (s.TimeText), (bmsg)));
        }
        catch (Exception ex) { return (false, LeiMeng.Core.I18n.T("删除失败：") + ex.Message); }
    }

    /// <summary>v1.34.2：缩略图路径 —— 游戏把存档截图放在 ASAV 加密负载里，外部读不出，
    /// 这里用启动器自己抓的那张（<BaseDir>\\saves-thumbs\\&lt;容器 guid&gt;_&lt;槽&gt;.png）。</summary>
    public static string ThumbOf(SaveSlot s) =>
        Path.Combine(AppPaths.BaseDir, "saves-thumbs", Path.GetFileName(s.Container) + "_" + s.SlotKey + ".png");

    private static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var dir in Directory.GetDirectories(from, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(dir.Replace(from, to));
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var dest = file.Replace(from, to);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            System.IO.File.Copy(file, dest, true);
        }
    }
}
