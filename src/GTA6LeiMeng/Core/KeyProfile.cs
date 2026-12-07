using System.Text.Encodings.Web;
using System.Text.Json;

namespace LeiMeng.Core;

/// <summary>v1.18.0：按键配置的导出 / 导入 —— 一个 json 装下全部东西：
/// 8 套控制方案（动作 + 最多 4 个键鼠键）、手柄按钮表（xA / xLB …）、键鼠表、鼠标手感（灵敏度 / 死区 / 反转 Y / 鼠标视角）。
/// 换机器或重装系统后导回去就能接着用，不用再一个键一个键敲。</summary>
public sealed class KeyProfile
{
    public string App { get; set; } = "GTA6 蕾萌启动器";
    public int Format { get; set; } = 1;
    public string Exported { get; set; } = "";
    public string Note { get; set; } = "";

    public List<ControlScheme> Schemes { get; set; } = new();
    public Dictionary<string, string> KeyboardMap { get; set; } = new();
    public Dictionary<string, string> XboxMap { get; set; } = new();

    public double Sensitivity { get; set; } = 1.0;
    public double Deadzone { get; set; } = 0.2;
    public bool InvertY { get; set; }
    public bool MouseLook { get; set; } = true;

    private static readonly JsonSerializerOptions Opts = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>默认文件名：蕾萌按键配置-20261205-2315.json</summary>
    public static string DefaultFileName => "蕾萌按键配置-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".json";

    public static string DefaultDir => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

    /// <summary>把当前 8 套方案 + 两份映射表 + 鼠标手感写成一个 json。返回是否成功与给人看的话。</summary>
    public static (bool ok, string message) Export(string path, IEnumerable<ControlScheme> schemes, InputMap map)
    {
        try
        {
            var p = new KeyProfile
            {
                Exported = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                Schemes = schemes.ToList(),
                KeyboardMap = new Dictionary<string, string>(map.KeyboardMap),
                XboxMap = new Dictionary<string, string>(map.XboxMap),
                Sensitivity = map.Sensitivity,
                Deadzone = map.Deadzone,
                InvertY = map.InvertY,
                MouseLook = map.MouseLook,
            };
            var dir = System.IO.Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) System.IO.Directory.CreateDirectory(dir);
            System.IO.File.WriteAllText(path, JsonSerializer.Serialize(p, Opts));
            return (true, "已导出按键配置：" + System.IO.Path.GetFileName(path));
        }
        catch (Exception ex) { return (false, "导出失败：" + ex.Message); }
    }

    /// <summary>读一个配置文件。不是按键配置（没有控制方案）就拒掉，免得把别的 json 套进来把键位清空。</summary>
    public static (bool ok, string message, KeyProfile? profile) Import(string path)
    {
        try
        {
            if (!System.IO.File.Exists(path)) return (false, "找不到这个文件：" + path, null);
            var p = JsonSerializer.Deserialize<KeyProfile>(System.IO.File.ReadAllText(path), Opts);
            if (p == null) return (false, "这个文件是空的，读不出按键配置", null);
            if (p.Schemes == null || p.Schemes.Count == 0)
                return (false, "这个 json 里没有控制方案 —— 不是蕾萌导出的按键配置", null);
            int acts = 0;
            foreach (var s in p.Schemes)
            {
                if (s == null) continue;
                s.Left ??= new List<SchemeAction>();
                s.Right ??= new List<SchemeAction>();
                foreach (var a in s.All) { if (a != null) a.Keys ??= new List<string>(); }
                acts += s.Left.Count + s.Right.Count;
            }
            if (acts == 0) return (false, "这个配置里的方案是空的，没有可导入的键位", null);
            return (true, "已读取配置文件 · " + p.Schemes.Count + " 套方案 · " + acts + " 个动作", p);
        }
        catch (Exception ex) { return (false, "导入失败：" + ex.Message, null); }
    }

    /// <summary>把配置文件套进正在用的方案列表与按键映射（原地替换，界面上的引用不会失效）。</summary>
    public string ApplyTo(List<ControlScheme> schemes, InputMap map)
    {
        var list = new List<ControlScheme>();
        foreach (var s in Schemes)
        {
            if (s == null) continue;
            s.Left ??= new List<SchemeAction>();
            s.Right ??= new List<SchemeAction>();
            if (s.Left.Count + s.Right.Count == 0) continue;
            list.Add(s);
        }
        if (list.Count > 0)
        {
            schemes.Clear();
            schemes.AddRange(list);
        }

        if (KeyboardMap is { Count: > 0 })
        {
            map.KeyboardMap.Clear();
            foreach (var kv in KeyboardMap) map.KeyboardMap[kv.Key] = kv.Value;
        }
        if (XboxMap is { Count: > 0 })
        {
            map.XboxMap.Clear();
            foreach (var kv in XboxMap) map.XboxMap[kv.Key] = kv.Value;
        }
        map.Sensitivity = Sensitivity;
        map.Deadzone = Deadzone;
        map.InvertY = InvertY;
        map.MouseLook = MouseLook;

        return "已套用 " + schemes.Count + " 套方案 · " + map.XboxMap.Count + " 个手柄按钮 · " + map.KeyboardMap.Count + " 个键鼠键";
    }
}
