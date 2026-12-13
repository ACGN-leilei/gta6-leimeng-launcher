using System.Diagnostics;

namespace LeiMeng.Core;

/// <summary>v1.34.9（用户 m38729）：运行库环境 —— 清单与 Vodka 启动器「运行库」页逐项一致（9 项）。
/// 这里只描述「哪一项、什么版本、装到层目录的哪个子目录、从哪个源取」；
/// 检测在 Check、安装下载在 RuntimeInstaller、界面在 RuntimeDialog。</summary>
public static class Runtimes
{
    public sealed class Rt
    {
        public string Id = "";
        public string Name = "";
        public string Version = "";
        /// <summary>Vodka 启动器上的灰底小标签，如「D3D12 核心组件」。</summary>
        public string Tag = "";
        /// <summary>装到层目录的哪个子目录；"." = 层根目录。</summary>
        public string Dir = ".";
        public string Desc = "";
        public string Url = "";
        /// <summary>zip / nupkg 型的落地文件名；空 = 远端是 raw 目录，按 Files 逐个取。</summary>
        public string File = "";
        public string Sha = "";
        public bool Recommended;
        /// <summary>解压后要落到目标目录的文件名通配（递归找）。</summary>
        public string[] Pick = Array.Empty<string>();
        /// <summary>raw 目录型：直接按文件名取。dlss / dlss-rr 共用同一个目录。</summary>
        public string[] Files = Array.Empty<string>();
        /// <summary>检测：这些相对路径（可用 * 通配）里有任意一个就算已就位。</summary>
        public string[] Probe = Array.Empty<string>();

        public string Title => (Name + " " + Version).Trim();
        public string DirText => Dir == "." ? I18n.T("层根目录") : Dir;
        public bool IsZip => File.Length > 0;
    }

    /// <summary>与 Vodka 启动器「运行库」页同一份清单（3 项推荐 + 6 项其他）。</summary>
    public static readonly List<Rt> All = new()
    {
        new Rt
        {
            Id = "d3d12", Name = "Direct3D 12 Agility SDK", Version = "1.620.2",
            Tag = "D3D12 核心组件", Dir = "D3D12", Recommended = true,
            Desc = "Microsoft 的 Direct3D 12 运行库。",
            Url = "https://api.nuget.org/v3-flatcontainer/microsoft.direct3d.d3d12/1.620.2/microsoft.direct3d.d3d12.1.620.2.nupkg",
            File = "microsoft.direct3d.d3d12.1.620.2.nupkg",
            Pick = new[] { "D3D12Core.dll", "D3D12SDKLayers.dll" },
            Probe = new[] { "D3D12Core.dll" }
        },
        new Rt
        {
            Id = "sdl3", Name = "SDL3", Version = "3.4.20",
            Tag = "窗口与输入", Dir = ".", Recommended = true,
            Desc = "支持窗口和手柄。",
            Url = "https://github.com/libsdl-org/SDL/releases/download/release-3.4.20/SDL3-3.4.20-win32-x64.zip",
            File = "SDL3-3.4.20-win32-x64.zip",
            Pick = new[] { "SDL3.dll", "SDL3_image.dll", "SDL3_ttf.dll", "SDL3_mixer.dll" },
            Probe = new[] { "SDL3.dll" }
        },
        new Rt
        {
            Id = "dlss", Name = "NVIDIA DLSS", Version = "310.9.16",
            Tag = "RTX 超分辨率", Dir = "dlss", Recommended = true,
            Desc = "为 GeForce RTX 显卡提供 DLSS 超分辨率功能。",
            Url = "https://github.com/NVIDIA/DLSS/raw/9981c6350dc58c0ce21f024fd65e31e851c31689/lib/Windows_x86_64/rel",
            Files = new[] { "nvngx_dlss.dll" },
            Probe = new[] { "nvngx_dlss.dll" }
        },
        new Rt
        {
            Id = "dlssrr", Name = "NVIDIA DLSS Ray Reconstruction", Version = "310.9.16",
            Tag = "RTX 光线重建", Dir = "dlss",
            Desc = "减少 RTX 显卡上的反射和光照噪点。",
            Url = "https://github.com/NVIDIA/DLSS/raw/9981c6350dc58c0ce21f024fd65e31e851c31689/lib/Windows_x86_64/rel",
            Files = new[] { "nvngx_dlssd.dll" },
            Probe = new[] { "nvngx_dlssd.dll" }
        },
        new Rt
        {
            Id = "int8", Name = "DLSS INT8 Accelerator", Version = "0.4.3-bugfix2",
            Tag = "RTX 20/30 INT8 加速", Dir = "dlss-int8",
            Desc = "提升 RTX 20 和 30 系列显卡的 DLSS 性能。",
            Url = "https://github.com/sdli1995/dlssg_for_sm86/releases/download/0.4.3-bugfix2/dlssg-release-0.4.3-bugfix2-x64.zip",
            File = "dlssg-release-0.4.3-bugfix2-x64.zip",
            Sha = "032735c063d372d52961ca4583d449fa2f800be74d5d6373da3ee9b574bc0860",
            Pick = new[] { "nvngx_dlss.dll", "nvngx_dlssg.dll", "dlssg_to_fsr3_amd_is_better.dll" },
            Probe = new[] { "*.dll" }
        },
        new Rt
        {
            Id = "fsr", Name = "AMD FidelityFX", Version = "2.4.0",
            Tag = "通用 FSR", Dir = "fsr",
            Desc = "FSR 超分辨率和 2x 帧生成。",
            Url = "https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK/raw/7539ae8b6568ad29ed78a753404351daf3b5cca7/Kits/FidelityFX/signedbin",
            Files = new[]
            {
                "amd_fidelityfx_upscaler_dx12.dll",
                "amd_fidelityfx_framegeneration_dx12.dll",
                "amd_fidelityfx_denoiser_dx12.dll",
                "amd_fidelityfx_loader_dx12.dll"
            },
            Probe = new[] { "amd_fidelityfx_*.dll" }
        },
        new Rt
        {
            Id = "xess", Name = "Intel XeSS", Version = "3.0.2",
            Tag = "Intel XeSS SR + FG", Dir = "xess",
            Desc = "XeSS 超分辨率和帧生成。",
            Url = "https://github.com/intel/xess/releases/download/v3.0.2/XeSS_SDK_3.0.2.zip",
            File = "XeSS_SDK_3.0.2.zip",
            Sha = "88b8a373f30e33f3558a77a93e634f11b8132fc3047ea1a8edeead32b8471990",
            Pick = new[] { "libxess.dll", "libxess_dx12.dll", "libxess_fg.dll", "libxell.dll" },
            Probe = new[] { "libxess*.dll" }
        },
        new Rt
        {
            Id = "streamline", Name = "NVIDIA Streamline", Version = "2.14.16",
            Tag = "DLSS 帧生成 + Reflex", Dir = "streamline",
            Desc = "DLSS 帧生成和 NVIDIA Reflex。",
            Url = "https://github.com/NVIDIA-RTX/Streamline/releases/download/v2.14.16/streamline-sdk-v2.14.16.zip",
            File = "streamline-sdk-v2.14.16.zip",
            Sha = "32041e51db0cab709a271b72a352281b690c2abbd669a827809401a5dd23956b",
            Pick = new[] { "sl.interposer.dll", "sl.reflex.dll", "sl.dlss_g.dll", "sl.common.dll", "nvngx_dlssg.dll" },
            Probe = new[] { "sl.*.dll" }
        },
        new Rt
        {
            Id = "mfg", Name = "Universal MFG-Unlocker", Version = "1.7.3",
            Tag = "RTX 20/30/40 DLSS FG 解锁器", Dir = "mfg",
            Desc = "在 RTX 20、30 和 40 系列显卡上启用 DLSS 帧生成。",
            Url = "https://github.com/dashdogy/MFG-Unlocker/releases/download/v1.7.3/MFGUnlocker-v1.7.3.zip",
            File = "MFGUnlocker-v1.7.3.zip",
            Sha = "004a22747fd00aa0ea906b5d9a6f2f7ef35578631b7f3849da73cba811cd1222",
            Pick = new[] { "MFGUnlocker.dll", "nvngx_dlssg.dll", "nvngx_dlss.dll", "MFGUnlocker.ini" },
            Probe = new[] { "MFGUnlocker*.dll" }
        },
    };

    /// <summary>层键 → 这一层的程序目录（运行库与 exe 同目录）。</summary>
    public static string LayerDir(AppConfig cfg, string layer)
    {
        switch ((layer ?? "").ToLowerInvariant())
        {
            case "vodka": return cfg.VodkaDir ?? "";
            case "larp": return cfg.LarpDir ?? "";
            case "darner": return cfg.DarnerDir ?? "";
            case "foxhound": return cfg.FoxhoundDir ?? "";
            case "revictory": return cfg.RevictoryDir ?? "";
        }
        foreach (var l in LayerStore.All())
            if (string.Equals(l.Name, layer, StringComparison.OrdinalIgnoreCase)) return l.InstallDir ?? "";
        return "";
    }

    /// <summary>这一项在这一层该落到哪（层目录 + 子目录）。</summary>
    public static string DirOf(AppConfig cfg, string layer, Rt rt)
    {
        var root = LayerDir(cfg, layer);
        if (root.Length == 0) return "";
        return rt.Dir == "." ? root : Path.Combine(root, rt.Dir);
    }

    /// <summary>检测一项：已就位就给出命中的文件名与版本。通配按递归找。</summary>
    public static (bool ok, string detail) Check(string dir, Rt rt)
    {
        if (string.IsNullOrWhiteSpace(dir)) return (false, I18n.T("这一层还没装（没有程序目录）"));
        string hit = "";
        foreach (var p in rt.Probe)
        {
            var full = Path.Combine(dir, p.Replace('/', Path.DirectorySeparatorChar));
            if (full.IndexOf('*') >= 0)
            {
                try
                {
                    var d = Path.GetDirectoryName(full);
                    var pat = Path.GetFileName(full);
                    if (d != null && Directory.Exists(d))
                    {
                        var found = Directory.GetFiles(d, pat, SearchOption.AllDirectories);
                        if (found.Length > 0) hit = found[0];
                    }
                }
                catch { }
            }
            else if (File.Exists(full))
            {
                hit = full;
            }
            if (hit.Length > 0) break;
        }
        if (hit.Length == 0) return (false, I18n.T("缺这一项"));
        var ver = FileVersion(hit);
        var name = Path.GetFileName(hit);
        return (true, ver.Length > 0 ? name + " · " + ver : name);
    }

    /// <summary>这一层 9 项里已就位几项。</summary>
    public static int Installed(AppConfig cfg, string layer)
    {
        int n = 0;
        foreach (var rt in All)
        {
            try { if (Check(DirOf(cfg, layer, rt), rt).ok) n++; } catch { }
        }
        return n;
    }

    /// <summary>推荐 3 项里已就位几项（Vodka 页头那句「已校验 3/3 项」就是这个）。</summary>
    public static int RecommendedInstalled(AppConfig cfg, string layer)
    {
        int n = 0;
        foreach (var rt in All)
        {
            if (!rt.Recommended) continue;
            try { if (Check(DirOf(cfg, layer, rt), rt).ok) n++; } catch { }
        }
        return n;
    }

    public static int RecommendedCount
    {
        get { int n = 0; foreach (var rt in All) if (rt.Recommended) n++; return n; }
    }

    private static string FileVersion(string path)
    {
        try
        {
            var v = FileVersionInfo.GetVersionInfo(path);
            return (v.FileVersion ?? v.ProductVersion ?? "").Trim();
        }
        catch { return ""; }
    }
}