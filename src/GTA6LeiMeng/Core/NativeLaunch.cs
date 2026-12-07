using System.Diagnostics;
using System.IO;

namespace LeiMeng.Core;

/// <summary>v1.28.6：兼容层页的「启动」与「按键设置」不再由启动器拼参数直跑，改成调各层自己的原生入口 ——
/// larp 是 series-s.cmd / series-x.cmd（bin\launch.ps1），Darner 是 Start-Darner.cmd；
/// 按键设置直接打开该层自己的键位文件（controls.ini / bindings.ini），后面改不改由它自己决定。</summary>
public static class NativeLaunch
{
    /// <summary>在独立控制台窗口里跑一层的原生 .cmd。窗口留着自己的输出，游戏起来后它也不被启动器接管。</summary>
    public static (bool ok, string message) RunScript(string scriptPath, string arguments = "")
    {
        try
        {
            if (!File.Exists(scriptPath)) return (false, LeiMeng.Core.I18n.T("没找到原生启动脚本：") + scriptPath);
            var dir = Path.GetDirectoryName(scriptPath) ?? "";
            var extra = string.IsNullOrWhiteSpace(arguments) ? "" : " " + arguments;
            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c \"\"" + scriptPath + "\"" + extra + "\"",
                WorkingDirectory = dir,
                UseShellExecute = true,
                CreateNoWindow = false,
            };
            Process.Start(psi);
            return (true, LeiMeng.Core.I18n.T("已交给原生启动：") + Path.GetFileName(scriptPath) + (string.IsNullOrWhiteSpace(arguments) ? "" : " " + arguments));
        }
        catch (System.Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("原生启动失败：") + ex.Message);
        }
    }

    /// <summary>用系统默认程序打开一层的原生键位文件（larp: controls.ini；Darner: bindings.ini）。</summary>
    public static (bool ok, string message) OpenFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return (false, LeiMeng.Core.I18n.T("没找到原生键位文件：") + path);
            Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            return (true, LeiMeng.Core.I18n.T("已打开原生键位文件：") + path);
        }
        catch (System.Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("打开键位文件失败：") + ex.Message);
        }
    }

    /// <summary>候选键位文件里第一个存在的（Darner 的 bindings.ini 可能在数据目录，也可能在程序目录）。</summary>
    public static string? FirstExisting(params string?[] paths)
    {
        foreach (var p in paths)
        {
            if (!string.IsNullOrWhiteSpace(p) && File.Exists(p!)) return p;
        }
        return null;
    }

    /// <summary>v1.28.6：带 --set 的原生启动。cmd 传参会把 NAME=VALUE 里的等号吃掉（实测变成
    /// --set NAME VALUE，darner 直接不认），所以这一类改写成临时 .cmd 里的 set "NAME=VALUE"，
    /// 再 call 该层自己的脚本 —— darner 读环境变量的优先级最高，与 --set 等价。</summary>
    public static (bool ok, string message) RunScriptWithEnv(string scriptPath, string arguments,
        System.Collections.Generic.IEnumerable<(string Name, string Value)>? env, string tag = "native")
    {
        try
        {
            if (!File.Exists(scriptPath)) return (false, LeiMeng.Core.I18n.T("没找到原生启动脚本：") + scriptPath);
            var dir = Path.GetDirectoryName(scriptPath) ?? "";
            var wrapper = Path.Combine(Path.GetTempPath(), "leimeng-" + tag + "-native.cmd");
            var q = ((char)34).ToString();
            var sb = new System.Text.StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("setlocal");
            int n = 0;
            if (env != null)
            {
                foreach (var pair in env)
                {
                    if (string.IsNullOrWhiteSpace(pair.Name)) continue;
                    sb.AppendLine("set " + q + pair.Name + "=" + pair.Value + q);
                    n++;
                }
            }
            sb.AppendLine("call " + q + scriptPath + q + (string.IsNullOrWhiteSpace(arguments) ? "" : " " + arguments));
            sb.AppendLine("echo.");
            sb.AppendLine("echo [native launcher finished]");
            sb.AppendLine("pause >nul");
            File.WriteAllText(wrapper, sb.ToString(), System.Text.Encoding.Default);
            var psi = new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = "/c " + q + wrapper + q,
                WorkingDirectory = dir,
                UseShellExecute = true,
                CreateNoWindow = false,
            };
            Process.Start(psi);
            return (true, LeiMeng.Core.I18n.T("已交给原生启动：") + Path.GetFileName(scriptPath)
                + (string.IsNullOrWhiteSpace(arguments) ? "" : " " + arguments)
                + (n > 0 ? LeiMeng.Core.I18n.T("（另有 ") + n + LeiMeng.Core.I18n.T(" 项 --set 走环境变量）") : ""));
        }
        catch (System.Exception ex)
        {
            return (false, LeiMeng.Core.I18n.T("原生启动失败：") + ex.Message);
        }
    }
}
