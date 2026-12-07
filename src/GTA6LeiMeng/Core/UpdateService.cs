using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace LeiMeng.Core;

public sealed class ReleaseAsset
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public long Size { get; set; }
}

public sealed class ReleaseInfo
{
    public string Repo { get; set; } = "";
    public string Tag { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string HtmlUrl { get; set; } = "";
    public DateTimeOffset? PublishedAt { get; set; }
    public List<ReleaseAsset> Assets { get; set; } = new();
}

public static class GitHubService
{
    private static readonly HttpClient Http;

    static GitHubService()
    {
        var handler = new HttpClientHandler { AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate };
        Http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("GTA6-LeiMeng-Launcher/1.0");
        Http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
    }

    public static string Mirror(string mirror, string url)
    {
        if (string.IsNullOrWhiteSpace(mirror)) return url;
        var m = mirror.TrimEnd('/');
        return url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase)
            ? m + "/" + url
            : url;
    }

    /// <summary>
    /// 仓库源码压缩包地址：优先按 tag 打包（与 Release 对齐），没有 tag 时用 HEAD。
    /// 源码包是「全部文件代码」——构建脚本、资源、源码都在里面，不只是 Release 附带的那个 exe。
    /// </summary>
    public static string SourceZipUrl(string repo, string tag)
    {
        if (string.IsNullOrWhiteSpace(repo)) return "";
        var r = repo.Trim().Trim('/');
        if (string.IsNullOrWhiteSpace(tag)) return $"https://github.com/{r}/archive/HEAD.zip";
        var t = Uri.EscapeDataString(tag.Trim());
        return $"https://github.com/{r}/archive/refs/tags/{t}.zip";
    }

    /// <summary>v1.30.0：读取最新版（解析体抽到 ParseRelease，历史版本列表共用）。</summary>
    public static async Task<(ReleaseInfo? info, string error)> GetLatestAsync(string repo, CancellationToken ct = default)
    {
        try
        {
            using var res = await Http.GetAsync($"https://api.github.com/repos/{repo}/releases/latest", ct);
            if (!res.IsSuccessStatusCode)
                return (null, $"HTTP {(int)res.StatusCode} {res.ReasonPhrase}");
            var json = await res.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            return (ParseRelease(repo, doc.RootElement), "");
        }
        catch (Exception ex)
        {
            return (null, ex.Message);
        }
    }

    /// <summary>
    /// v1.30.0：「历史版本」下拉用 —— 一次拿多版更新记录（tag / 标题 / 正文 / 附件）。
    /// GitHub 的 /releases 按发布时间倒序，含预发布；调用方自己按 tag 过滤。
    /// </summary>
    public static async Task<(List<ReleaseInfo> list, string error)> GetReleasesAsync(string repo, int count = 30, CancellationToken ct = default)
    {
        var list = new List<ReleaseInfo>();
        if (string.IsNullOrWhiteSpace(repo)) return (list, LeiMeng.Core.I18n.T("没有发布源"));
        try
        {
            var n = Math.Clamp(count, 1, 100);
            using var res = await Http.GetAsync($"https://api.github.com/repos/{repo}/releases?per_page={n}", ct);
            if (!res.IsSuccessStatusCode)
                return (list, $"HTTP {(int)res.StatusCode} {res.ReasonPhrase}");
            var json = await res.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
                foreach (var r in doc.RootElement.EnumerateArray())
                    list.Add(ParseRelease(repo, r));
            return (list, "");
        }
        catch (Exception ex)
        {
            return (list, ex.Message);
        }
    }

    /// <summary>v1.30.0：一个 release JSON 对象 → ReleaseInfo。</summary>
    private static ReleaseInfo ParseRelease(string repo, JsonElement r)
    {
        var info = new ReleaseInfo
        {
            Repo = repo,
            Tag = r.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "",
            Title = r.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
            Body = r.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "",
            HtmlUrl = r.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "",
            PublishedAt = r.TryGetProperty("published_at", out var p) && DateTimeOffset.TryParse(p.GetString(), out var dt) ? dt : null
        };
        if (r.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var a in assets.EnumerateArray())
            {
                info.Assets.Add(new ReleaseAsset
                {
                    Name = a.TryGetProperty("name", out var an) ? an.GetString() ?? "" : "",
                    Url = a.TryGetProperty("browser_download_url", out var au) ? au.GetString() ?? "" : "",
                    Size = a.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var s) ? s : 0
                });
            }
        }
        return info;
    }

    public static async Task<(bool ok, string error)> DownloadAsync(string url, string dest, IProgress<double>? progress, CancellationToken ct = default)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            using var res = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!res.IsSuccessStatusCode) return (false, $"HTTP {(int)res.StatusCode}");
            var total = res.Content.Headers.ContentLength ?? -1;
            await using var src = await res.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(dest);
            var buffer = new byte[81920];
            long read = 0;
            int n;
            while ((n = await src.ReadAsync(buffer, ct)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, n), ct);
                read += n;
                if (total > 0) progress?.Report((double)read / total);
            }
            return (true, "");
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    /// <summary>比较 v1.2.3 形式版本号；a &gt; b 返回 1。</summary>
    public static int CompareVersions(string a, string b)
    {
        static int[] Parts(string s)
        {
            s = s.Trim().TrimStart('v', 'V');
            var cleaned = new string(s.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray());
            var arr = cleaned.Split('.', StringSplitOptions.RemoveEmptyEntries);
            var nums = new int[4];
            for (int i = 0; i < Math.Min(4, arr.Length); i++) int.TryParse(arr[i], out nums[i]);
            return nums;
        }
        var pa = Parts(a);
        var pb = Parts(b);
        for (int i = 0; i < 4; i++)
        {
            if (pa[i] != pb[i]) return pa[i] > pb[i] ? 1 : -1;
        }
        return 0;
    }

    public static string HumanSize(long bytes) => bytes >= 1024L * 1024 * 1024
        ? $"{bytes / 1024.0 / 1024 / 1024:F2} GB"
        : bytes >= 1024 * 1024 ? $"{bytes / 1024.0 / 1024:F1} MB" : $"{bytes / 1024.0:F0} KB";
}
