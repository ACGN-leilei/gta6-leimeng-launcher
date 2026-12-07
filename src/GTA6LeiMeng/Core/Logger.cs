using System.Text;

namespace LeiMeng.Core;

public static class Logger
{
    private static readonly object Gate = new();
    public static event Action<string>? Line;

    public static void Write(string text)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {text}";
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(AppPaths.LogDir);
                File.AppendAllText(AppPaths.LogFile, line + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch { /* 日志失败不影响主流程 */ }
        Line?.Invoke(line);
    }

    public static void Info(string text) => Write("· " + I18n.T(text));
    public static void Ok(string text) => Write("✓ " + I18n.T(text));
    public static void Warn(string text) => Write("! " + I18n.T(text));
    public static void Error(string text) => Write("× " + I18n.T(text));
}
