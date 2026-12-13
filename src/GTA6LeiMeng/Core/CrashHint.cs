using System.Text.RegularExpressions;

namespace LeiMeng.Core;

/// <summary>v1.34.12（玩家 m39104 反馈续）：崩溃栈翻译。
/// 玩家的 play.log 末尾长这样： #3 nvngx_dlss.dll+0x1d6a9 —— 一堆 DLL 名，没人看得懂。
/// 这里把模块名翻成「哪套组件崩了、该动哪一项运行库」，早退弹窗直接给出能点的下一步。</summary>
public static class CrashHint
{
    public sealed class Hit
    {
        public string Module = "";
        public string What = "";
        public string Hint = "";
        /// <summary>对应 Runtimes.All 里的 Id；空 = 不是启动器装的运行库。</summary>
        public string RtId = "";
    }

    private static readonly Regex Rx = new(@"([A-Za-z0-9_.\-]+\.(?:dll|exe))\+0x[0-9a-fA-F]+", RegexOptions.Compiled);

    // 模块名（不区分大小写）→ 组件名 / 一句人话 / 对应运行库 Id
    private static readonly Dictionary<string, (string what, string hint, string rt)> Map =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["nvngx_dlss.dll"] = ("DLSS 超分辨率组件",
                "崩在这一份上，多半是层目录 dlss 子目录里的 DLL 与显卡驱动/游戏期望的版本不配套（310.x 属于 DLSS 4，驱动太旧会直接报访问冲突）", "dlss"),
            ["nvngx_dlssd.dll"] = ("DLSS 光线重建组件",
                "光线重建要跟超分组件同版本，单独换一份就会崩", "dlssrr"),
            ["nvngx_dlssg.dll"] = ("DLSS 帧生成组件",
                "帧生成组件由 Streamline 与解锁器共同决定，版本错配会在初始化时崩", "streamline"),
            ["_nvngx.dll"] = ("NVIDIA NGX 分发器",
                "这一层由显卡驱动提供，不是启动器装的；它和 dlss 子目录里的组件版本对不上时就会崩，先更新显卡驱动再还原运行库", ""),
            ["nvngx.dll"] = ("NVIDIA NGX 分发器",
                "这一层由显卡驱动提供；它和 dlss 子目录里的组件版本对不上时就会崩，先更新显卡驱动再还原运行库", ""),
            ["sl.interposer.dll"] = ("NVIDIA Streamline 拦截层", "Streamline 要跟 DLSS 组件整套配套，混版本会崩", "streamline"),
            ["sl.common.dll"] = ("NVIDIA Streamline 公共层", "Streamline 要跟 DLSS 组件整套配套", "streamline"),
            ["sl.reflex.dll"] = ("NVIDIA Reflex 组件", "Reflex 由 Streamline 带出来，版本不对会在初始化时崩", "streamline"),
            ["sl.dlss_g.dll"] = ("DLSS 帧生成（Streamline 侧）", "帧生成要 DLSS 组件 + Streamline 同版本", "streamline"),
            ["mfgUnlocker.dll"] = ("MFG 解锁器", "解锁器是改帧生成的第三方组件，显卡系列不匹配就会崩（RTX 20/30 尤其容易）", "mfg"),
            ["libxess.dll"] = ("Intel XeSS 组件", "XeSS 是非 N 卡也能跑的路径，装在 N 卡层里容易被误加载", "xess"),
            ["libxess_dx12.dll"] = ("Intel XeSS 组件", "XeSS 是非 N 卡也能跑的路径，装在 N 卡层里容易被误加载", "xess"),
            ["libxess_fg.dll"] = ("Intel XeSS 帧生成", "XeSS 帧生成在 N 卡层里通常用不到", "xess"),
            ["libxell.dll"] = ("Intel XeSS 附加组件", "XeSS 附加组件，N 卡层里用不到", "xess"),
            ["sdl3.dll"] = ("SDL3 窗口与输入库",
                "这一份放在层根目录，会顶掉游戏自己带的同名 DLL（出问题可改回同名的 .bak-runtime 备份）", "sdl3"),
            ["d3d12core.dll"] = ("Direct3D 12 Agility SDK 核心", "D3D12 核心版本与游戏期望不一致时会在创建设备时崩", "d3d12"),
            ["d3d12sdklayers.dll"] = ("D3D12 验证层", "这是调试层，正式跑游戏不该带", "d3d12"),
        };

    /// <summary>从日志尾巴里挑出崩溃过的模块（按首次出现顺序去重）。</summary>
    public static List<Hit> Analyze(string logTail)
    {
        var list = new List<Hit>();
        if (string.IsNullOrWhiteSpace(logTail)) return list;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match m in Rx.Matches(logTail))
        {
            var mod = m.Groups[1].Value;
            if (!seen.Add(mod)) continue;
            if (Map.TryGetValue(mod, out var r))
            {
                list.Add(new Hit { Module = mod, What = r.what, Hint = r.hint, RtId = r.rt });
            }
            else if (mod.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)
                     && !mod.StartsWith("KERNEL", StringComparison.OrdinalIgnoreCase)
                     && !mod.StartsWith("ntdll", StringComparison.OrdinalIgnoreCase)
                     && !mod.StartsWith("ucrtbase", StringComparison.OrdinalIgnoreCase))
            {
                list.Add(new Hit { Module = mod, What = "", Hint = "", RtId = "" });
            }
        }
        return list;
    }

    /// <summary>退出码说人话。</summary>
    public static string CodeText(int code)
    {
        uint u = (uint)code;
        return u switch
        {
            0xC0000005 => I18n.T("访问冲突（读写非法内存）"),
            0xC000001D => I18n.T("非法指令"),
            0xC0000094 => I18n.T("整数除零"),
            0xC0000135 => I18n.T("找不到所需的 DLL"),
            0xC0000142 => I18n.T("DLL 初始化失败"),
            0xC000007B => I18n.T("映像格式不对（32 位与 64 位混用）"),
            0xC0000409 => I18n.T("栈溢出或安全 cookie 被改写"),
            0xC0000374 => I18n.T("堆被写坏了"),
            0xC00000FD => I18n.T("栈溢出（递归太深）"),
            0xC0000022 => I18n.T("没有权限访问文件或内存"),
            0xE0434352 => I18n.T(".NET 未处理异常"),
            // v1.34.13：玩家 m39527 的退出码 -529697949 —— 游戏本体自己 throw 的 C++ 异常
            0xE06D7363 => I18n.T("游戏本体抛出的 C++ 异常（不是运行库崩的）"),
            _ => ""
        };
    }

    /// <summary>「崩溃位置：DLSS 超分辨率组件（nvngx_dlss.dll）→ NGX 分发器（_nvngx.dll）」。</summary>
    public static string Summary(List<Hit> hits)
    {
        var parts = new List<string>();
        foreach (var h in hits)
        {
            if (h.What.Length == 0) continue;
            parts.Add(h.What + "（" + h.Module + "）");
            if (parts.Count == 2) break;
        }
        if (parts.Count == 0)
        {
            foreach (var h in hits)
            {
                parts.Add(h.Module);
                if (parts.Count == 2) break;
            }
        }
        return parts.Count == 0 ? "" : string.Join(" → ", parts);
    }

    /// <summary>命中到的运行库项 Id（去重）。</summary>
    public static List<string> RtIds(List<Hit> hits)
    {
        var ids = new List<string>();
        foreach (var h in hits)
            if (h.RtId.Length > 0 && !ids.Contains(h.RtId)) ids.Add(h.RtId);
        return ids;
    }

    /// <summary>第一句可执行的建议（没命中已知组件就返回空串）。</summary>
    public static string Advice(List<Hit> hits)
    {
        foreach (var h in hits)
            if (h.Hint.Length > 0) return h.Hint;
        return "";
    }
}
