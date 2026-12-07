using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace LeiMeng.Core;

/// <summary>
/// 本机硬件信息：显示器 / 处理器 / 显卡 / 内存 / 硬盘。
/// 走一次 PowerShell + CIM 查询并缓存到 hardware.json，避免每次开页都等。
/// </summary>
public sealed class HardwareInfo
{
    public string CpuBrand { get; set; } = "";
    public string CpuName { get; set; } = "";
    public string CpuCores { get; set; } = "";
    public string CpuThreads { get; set; } = "";
    public string CpuMhz { get; set; } = "";
    public string GpuBrand { get; set; } = "";
    public string GpuName { get; set; } = "";
    public string GpuVram { get; set; } = "";
    public string GpuClock { get; set; } = "";
    public string RamBrand { get; set; } = "";
    public string RamPart { get; set; } = "";
    public string RamSize { get; set; } = "";
    public string RamSpeed { get; set; } = "";
    public string RamChannels { get; set; } = "";
    public string DiskBrand { get; set; } = "";
    public string DiskName { get; set; } = "";
    public string DiskSize { get; set; } = "";
    public string DiskSpeed { get; set; } = "";
    public string MonitorBrand { get; set; } = "";
    public string MonitorName { get; set; } = "";
    public string MonitorRes { get; set; } = "";
    public string MonitorHz { get; set; } = "";
    public bool Collected { get; set; }
    public string Error { get; set; } = "";

    public static string File => Path.Combine(AppPaths.BaseDir, "hardware.json");

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public string CpuLine => (CpuName.Length > 0 ? CpuName : CpuBrand) + $" · {CpuCores}C/{CpuThreads}T · {CpuMhz} MHz";
    public string GpuLine => (GpuName.Length > 0 ? GpuName : GpuBrand) + LeiMeng.Core.I18n.F(" · 显存 {0} · {1}", (Unit(GpuVram, "GB")), (GpuClock));
    public string RamLine => Join(RamBrand, RamPart) + $" · {Unit(RamSize, "GB")} · {RamChannels} · {Unit(RamSpeed, "MHz")}";
    public string DiskLine => Join(DiskBrand, DiskName) + $" · {DiskSize} · {DiskSpeed}";
    /// <summary>GPU 只显示名称 + 显存容量。</summary>
    public string GpuShort => (GpuName.Length > 0 ? GpuName : GpuBrand) + $" · {Unit(GpuVram, "GB")}";

    /// <summary>内存只显示名称 + 容量 + 频率。</summary>
    public string RamShort => (RamPart.Length > 0 ? RamPart : Join(RamBrand, RamPart))
        + $" · {Unit(RamSize, "GB")} · {Unit(RamSpeed, "MHz")}";

    /// <summary>硬盘只显示名称 + 容量。</summary>
    public string DiskShort => Join(DiskBrand, DiskName) + $" · {(string.IsNullOrWhiteSpace(DiskSize) ? "—" : DiskSize)}";

    public string MonitorLine => Join(MonitorBrand, MonitorName)
        + (MonitorRes.Length > 0 ? $" · {MonitorRes}" : "")
        + (MonitorHz.Length > 0 ? $" · {MonitorHz}" : "") + LeiMeng.Core.I18n.T(" · 内屏");

    private static string Unit(string value, string unit)
    {
        if (string.IsNullOrWhiteSpace(value)) return "—";
        foreach (char c in value) if (char.IsLetter(c)) return value;
        return value + " " + unit;
    }

    /// <summary>把过长的硬件描述按像素宽度截断，超出加省略号。</summary>
    public static string Fit(string text, Font font, float maxWidth)
    {
        if (string.IsNullOrEmpty(text)) return text;
        if (TextRenderer.MeasureText(text, font).Width <= maxWidth) return text;
        for (int n = text.Length - 1; n > 4; n--)
        {
            var probe = text.Substring(0, n) + "…";
            if (TextRenderer.MeasureText(probe, font).Width <= maxWidth) return probe;
        }
        return text.Substring(0, 4) + "…";
    }

    private static string Join(string a, string b)
    {
        a = (a ?? "").Trim(); b = (b ?? "").Trim();
        if (a.Length == 0) return b.Length == 0 ? LeiMeng.Core.I18n.T("未识别") : b;
        if (b.Length == 0) return a;
        if (b.Contains(a, StringComparison.OrdinalIgnoreCase) || a.Contains(b, StringComparison.OrdinalIgnoreCase)) return b;
        return a + " " + b;
    }

    public static bool Cached => System.IO.File.Exists(File);

    public static HardwareInfo Load()
    {
        try
        {
            if (Cached)
            {
                var cached = JsonSerializer.Deserialize<HardwareInfo>(System.IO.File.ReadAllText(File, Encoding.UTF8), Json);
                if (cached != null) return cached;
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("硬件缓存读取失败：") + ex.Message); }
        return new HardwareInfo();
    }

    public void Save()
    {
        try
        {
            AppPaths.EnsureDirs();
            System.IO.File.WriteAllText(File, JsonSerializer.Serialize(this, Json), new UTF8Encoding(false));
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("硬件缓存写入失败：") + ex.Message); }
    }

    private const string Script = @"
[Console]::OutputEncoding=[Text.Encoding]::UTF8
$ErrorActionPreference='SilentlyContinue'
function T($v){ try { '' + $v } catch { '' } }
$o=[ordered]@{}
$c = Get-CimInstance Win32_Processor | Select-Object -First 1
$o.cpuBrand=T $c.Manufacturer
$o.cpuName=T ($c.Name -replace '\s+',' ')
$o.cpuCores=T $c.NumberOfCores
$o.cpuThreads=T $c.NumberOfLogicalProcessors
$o.cpuMhz=T $c.MaxClockSpeed
$all = @(Get-CimInstance Win32_VideoController | Where-Object { $_.Name -notmatch 'Basic|Remote|Parsec' })
$g = $all | Where-Object { $_.Name -match 'NVIDIA|GeForce|RTX|GTX|Radeon|AMD|Arc' } | Select-Object -First 1
if (-not $g) { $g = $all | Select-Object -First 1 }
$o.gpuName=T $g.Name
$o.gpuBrand=T $g.AdapterCompatibility
$vram = 0
Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}' -ErrorAction SilentlyContinue |
  ForEach-Object { $p=Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue; if ($p.'HardwareInformation.qwMemorySize') { $q=[int64]$p.'HardwareInformation.qwMemorySize'; if ($q -gt $vram) { $vram=$q } } }
if ($vram -gt 0) { $o.gpuVram=T ([math]::Round($vram/1GB,1))+' GB' } else { $o.gpuVram=T ([math]::Round($g.AdapterRAM/1GB,1))+' GB' }
$clk = & nvidia-smi --query-gpu=clocks.max.graphics --format=csv,noheader,nounits 2>$null | Select-Object -First 1
if ($clk) { $o.gpuClock=T $clk+' MHz' } else { $o.gpuClock='未识别' }
$m = @(Get-CimInstance Win32_PhysicalMemory)
if ($m.Count -gt 0) {
  $o.ramBrand=T $m[0].Manufacturer
  $o.ramPart=T ($m[0].PartNumber -replace '\s+',' ')
  $o.ramSize=T ([math]::Round((($m | Measure-Object Capacity -Sum).Sum)/1GB))+' GB'
  $o.ramSpeed=T $m[0].Speed+' MHz'
  $ch = if ($m.Count -ge 4) { '4 通道' } elseif ($m.Count -eq 3) { '3 通道' } elseif ($m.Count -eq 2) { '双通道' } else { '单通道' }
  $o.ramChannels=T ($ch+'（'+$m.Count+' 条）')
} else { $o.ramSize='未识别'; $o.ramChannels='未识别' }
$d = Get-PhysicalDisk | Sort-Object Size -Descending | Select-Object -First 1
if ($d) {
  $o.diskBrand=T $d.Manufacturer
  $o.diskName=T $d.FriendlyName
  $o.diskSize=T ([math]::Round($d.Size/1GB))+' GB '+$d.MediaType
} else {
  $dd = Get-CimInstance Win32_DiskDrive | Select-Object -First 1
  $o.diskName=T ($dd.Model -replace '\s+',' ')
  $o.diskSize=T ([math]::Round($dd.Size/1GB))+' GB'
}
$r = (Get-Counter '\PhysicalDisk(_Total)\Disk Read Bytes/sec' -SampleInterval 1 -MaxSamples 2 -ErrorAction SilentlyContinue).CounterSamples | Select-Object -Last 1
$w = (Get-Counter '\PhysicalDisk(_Total)\Disk Write Bytes/sec' -SampleInterval 1 -MaxSamples 2 -ErrorAction SilentlyContinue).CounterSamples | Select-Object -Last 1
if ($r) { $o.diskSpeed=T ('读 '+[math]::Round($r.CookedValue/1MB,1)+' / 写 '+[math]::Round($w.CookedValue/1MB,1)+' MB/s') } else { $o.diskSpeed='未识别' }
$mon = Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorID | Select-Object -First 1
if ($mon) {
  $o.monitorBrand=T (-join ($mon.ManufacturerName | Where-Object { $_ -gt 0 } | ForEach-Object { [char]$_ }))
  $o.monitorName=T (-join ($mon.UserFriendlyName | Where-Object { $_ -gt 0 } | ForEach-Object { [char]$_ }))
}
# 分辨率/刷新率交给 C# 的 EnumDisplaySettings（本进程 DPI 感知，读到的是面板原生值）
$o | ConvertTo-Json -Compress
";

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsW(string? device, int mode, ref DevMode dm);

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential,
        CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private struct DevMode
    {
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        public short SpecVersion, DriverVersion, Size, DriverExtra;
        public int Fields;
        public int PositionX, PositionY, DisplayOrientation, DisplayFixedOutput;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.ByValTStr, SizeConst = 32)]
        public string FormName;
        public short LogPixels;
        public int BitsPerPel, PelsWidth, PelsHeight, DisplayFlags, DisplayFrequency;
        public int IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
    }

    /// <summary>PowerShell 取不到分辨率/刷新率时，直接用当前显示模式兜底。</summary>
    private static void FillDisplay(HardwareInfo hw)
    {
        try
        {
            var dm = new DevMode { Size = (short)System.Runtime.InteropServices.Marshal.SizeOf<DevMode>() };
            if (!EnumDisplaySettingsW(null, -1, ref dm)) return;
            if (hw.MonitorRes.Length == 0 && dm.PelsWidth > 0) hw.MonitorRes = dm.PelsWidth + "x" + dm.PelsHeight;
            if (hw.MonitorHz.Length == 0 && dm.DisplayFrequency > 1) hw.MonitorHz = dm.DisplayFrequency + " Hz";
        }
        catch { }
    }

    /// <summary>同步采集（调用方应在后台线程跑）。</summary>
    public static HardwareInfo Collect()
    {
        var hw = new HardwareInfo();
        try
        {
            var psi = new ProcessStartInfo("powershell.exe")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            psi.ArgumentList.Add("-NoProfile");
            psi.ArgumentList.Add("-NonInteractive");
            psi.ArgumentList.Add("-ExecutionPolicy");
            psi.ArgumentList.Add("Bypass");
            psi.ArgumentList.Add("-Command");
            psi.ArgumentList.Add(Script);

            using var p = Process.Start(psi);
            if (p == null) { hw.Error = LeiMeng.Core.I18n.T("无法启动 PowerShell"); return hw; }
            string json = p.StandardOutput.ReadToEnd();
            p.StandardError.ReadToEnd();
            if (!p.WaitForExit(45000)) { try { p.Kill(true); } catch { } hw.Error = LeiMeng.Core.I18n.T("硬件查询超时"); return hw; }

            int start = json.IndexOf('{');
            int end = json.LastIndexOf('}');
            if (start >= 0 && end > start) json = json.Substring(start, end - start + 1);
            using var doc = JsonDocument.Parse(json);
            var r = doc.RootElement;
            string Get(string k)
            {
                if (!r.TryGetProperty(k, out var v)) return "";
                return v.ValueKind switch
                {
                    JsonValueKind.String => v.GetString() ?? "",
                    JsonValueKind.Number => v.ToString(),
                    _ => ""
                };
            }
            hw.CpuBrand = Get("cpuBrand"); hw.CpuName = Get("cpuName");
            hw.CpuCores = Get("cpuCores"); hw.CpuThreads = Get("cpuThreads"); hw.CpuMhz = Get("cpuMhz");
            hw.GpuBrand = Get("gpuBrand"); hw.GpuName = Get("gpuName");
            hw.GpuVram = Get("gpuVram"); hw.GpuClock = Get("gpuClock");
            hw.RamBrand = Get("ramBrand"); hw.RamPart = Get("ramPart");
            hw.RamSize = Get("ramSize"); hw.RamSpeed = Get("ramSpeed"); hw.RamChannels = Get("ramChannels");
            hw.DiskBrand = Get("diskBrand"); hw.DiskName = Get("diskName");
            hw.DiskSize = Get("diskSize"); hw.DiskSpeed = Get("diskSpeed");
            hw.MonitorBrand = Get("monitorBrand"); hw.MonitorName = Get("monitorName");
            hw.MonitorRes = Get("monitorRes"); hw.MonitorHz = Get("monitorHz");
            FillDisplay(hw);
            hw.Collected = true;
        }
        catch (Exception ex)
        {
            hw.Error = ex.Message;
        }
        return hw;
    }
}
