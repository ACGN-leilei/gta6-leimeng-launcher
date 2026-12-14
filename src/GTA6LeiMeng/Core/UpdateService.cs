using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;

namespace LeiMeng.Core;

public sealed class ReleaseAsset
{
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    /// <summary>v1.34.14（玩家 m39674）：api.github.com 的资产直链（带 Accept: application/octet-stream 才给二进制）。
    /// github.com 被墙而 api.github.com 还通的环境里，这是唯一不靠镜像也能下的路。</summary>
    public string ApiUrl { get; set; } = "";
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
    /// <summary>v1.33.2：GitHub 的 prerelease 标记 —— larp 的 v1.2.5 / v1.2.6-rc 都是预发布，/releases/latest 拿不到。</summary>
    public bool PreRelease { get; set; }
    public List<ReleaseAsset> Assets { get; set; } = new();
}

public static class GitHubService
{
    private static readonly HttpClient Http;

    // v1.33.5：GitHub 的 release 下载在国内常常只有几百字节每秒，20 秒总超时等于必然失败
    // （Kerosene 2.6 MB 的包就是这么卡死的）。下载单独用一个不设总时长的客户端，
    // 只在「一直没有新数据」时放弃，并且直连 8 秒不吐数据就自动换镜像前缀重试。
    private static readonly HttpClient Dl;
    // v1.34.7（玩家反馈 m38022）：v1.33.6 只留了两家，玩家那边两家全不通就彻底下不动。
    // 2026-12 复测：ghfast.top 与 gh-proxy.com 仍能下且支持 Range，ghproxy.net 能下但慢；
    // hub.gitmirror.com / gh.llkk.cc / ghp.ci 已挂（连接即断），别再放进来。顺序由 ProbeChannelsAsync 按实测快慢重排。
    // v1.34.14（玩家 m39674「解压后立即更新 Vodka 和 LarpCity 都下载失败」）：2026-12-14 复测，
    // gh-proxy.org 是新可用的一家（206 + Range，128 KB / 1.2 s）；ghfast.top 当时连接即断但别的地区还通，
    // 保留在队尾，实际顺序由 ProbeChannelsAsync 按实测快慢重排。已在「下载通道」实测里排后面的没人会先试。
    private static readonly string[] DefaultMirrors = { "https://gh-proxy.org/", "https://gh-proxy.com/", "https://ghproxy.net/", "https://ghfast.top/" };

    /// <summary>v1.34.7：探测通道用的样例链接（仓库源码包，任何版本都在，且镜像都代理它）。</summary>
    public static string ProbeUrl => "https://github.com/" + SelfUpdate.Repo + "/archive/HEAD.zip";

    /// <summary>v1.34.7：一条下载通道的实测结果，给「诊断」页与下载排序共用。</summary>
    public sealed class Channel
    {
        public string Who = "";
        public string Url = "";
        public bool Ok;
        public int Ms;
        public long Bytes;
        public string Note = "";

        /// <summary>速度（KB/s），拿不到数据时为 0。</summary>
        public int KbPerSec => Ms <= 0 ? 0 : (int)(Bytes / 1024.0 / (Ms / 1000.0));

        public string SpeedText => Ok
            ? (KbPerSec > 0 ? KbPerSec + " KB/s · " + Ms + " ms" : I18n.T("可用 · ") + Ms + " ms")
            : I18n.T("不通");
    }

    private static List<Channel> _channels = new();
    private static DateTimeOffset _channelsAt = DateTimeOffset.MinValue;

    /// <summary>v1.34.7：最近一次通道实测结果（可用的排前面、快的在前）。</summary>
    public static IReadOnlyList<Channel> Channels => _channels;

    /// <summary>v1.34.7：最近一次通道实测的时间。</summary>
    public static DateTimeOffset ChannelsAt => _channelsAt;

    /// <summary>
    /// v1.34.7：最近实测的最佳通道速度（KB/s），没测过或全不通时是 0。
    /// 层更新靠它决定「几十 MB 的源码整包还要不要试」—— 只剩几十 KB/s 的通道时，
    /// 整包必然在时间片里被切断，白等三四分钟才回退，不如直接取小的 Release 附件。
    /// </summary>
    public static int BestKbps => _channels.Where(c => c.Ok).Select(c => c.KbPerSec).DefaultIfEmpty(0).Max();

    /// <summary>
    /// v1.34.7：并发实测「直连 + 各镜像」哪条通道真能下 —— 每源 5 秒、整体 5.6 秒到点收工。
    /// 结果两用：诊断页直接给玩家看哪个通；下载时按快慢把能用的源排到前面，少让玩家干等。
    /// </summary>
    public static async Task<List<Channel>> ProbeChannelsAsync(string sampleUrl = "", bool force = false)
    {
        if (!force && _channels.Count > 0 && DateTimeOffset.Now - _channelsAt < TimeSpan.FromMinutes(10))
            return _channels.ToList();

        var origin = UnwrapMirror(string.IsNullOrWhiteSpace(sampleUrl) ? ProbeUrl : sampleUrl);
        var cands = new List<Channel>();
        if (origin.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase))
        {
            cands.Add(new Channel { Who = I18n.T("直连 GitHub"), Url = origin });
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { origin };
            void AddM(string m)
            {
                if (string.IsNullOrWhiteSpace(m)) return;
                var mm = m.Trim().TrimEnd('/') + "/";
                if (!mm.StartsWith("http", StringComparison.OrdinalIgnoreCase)) mm = "https://" + mm;
                var full = mm + origin;
                if (seen.Add(full)) cands.Add(new Channel { Who = HostOf(full), Url = full });
            }
            AddM(DownloadMirror);
            foreach (var m in DefaultMirrors) AddM(m);
        }
        else cands.Add(new Channel { Who = HostOf(origin), Url = origin });

        var tasks = cands.Select(async c =>
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var (ok, bytes) = await ProbeAsync(c.Url, TimeSpan.FromSeconds(5));
            c.Ms = (int)sw.ElapsedMilliseconds;
            c.Ok = ok;
            c.Bytes = bytes;
            c.Note = ok ? "" : I18n.T("不通");
        }).ToList();
        var all = Task.WhenAll(tasks);
        await Task.WhenAny(all, Task.Delay(TimeSpan.FromMilliseconds(5600)));

        // 没来得及返回的源按「未测」处理（Ms=0、Ok=false），不参与排序也不报错
        _channels = cands.OrderByDescending(c => c.Ok).ThenBy(c => c.Ms <= 0 ? int.MaxValue : c.Ms).ToList();
        _channelsAt = DateTimeOffset.Now;
        var okList = _channels.Where(c => c.Ok).Select(c => c.Who + " " + c.SpeedText).ToList();
        Logger.Info(okList.Count > 0
            ? I18n.F("下载通道实测：{0}", string.Join(" · ", okList))
            : I18n.T("下载通道实测：直连与内置镜像都不通"));
        return _channels.ToList();
    }

    /// <summary>v1.34.7：对单条通道取 256 KB（Range 请求）看能不能真拿到数据，返回是否成功与字节数。</summary>
    private static async Task<(bool ok, long bytes)> ProbeAsync(string url, TimeSpan limit)
    {
        try
        {
            using var slot = new CancellationTokenSource(limit);
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            req.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 262143);
            using var res = await Dl.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, slot.Token);
            if (!res.IsSuccessStatusCode) return (false, 0);
            await using var s = await res.Content.ReadAsStreamAsync(slot.Token);
            var buf = new byte[32768];
            long got = 0;
            while (got < 262144)
            {
                var n = await s.ReadAsync(buf, slot.Token);
                if (n <= 0) break;
                got += n;
            }
            return (got > 0, got);
        }
        catch { return (false, 0); }
    }

    /// <summary>v1.33.5：自定义下载镜像前缀（空 = 自动用内置的几个）。</summary>
    public static string DownloadMirror { get; set; } = "";
    /// <summary>最近一次下载的字节数 / 总长（0 表示不知道），ToolCard 用来显示「已下载 34.5 MB」。</summary>
    public static long DlBytes;
    public static long DlTotal;

    /// <summary>v1.33.2：可选 GitHub Token —— 匿名每小时只有 60 次 API，填了能到 5000 次。</summary>
    public static string Token { get; set; } = "";

    /// <summary>v1.33.2：这次结果是「离线兜底」来的（限流 / 断网时用 Atom 或缓存顶一下）。</summary>
    public static bool LastWasCached { get; private set; }

    /// <summary>v1.33.2：离线兜底时的补充说明，界面拼在版本号后面。</summary>
    public static string LastNote { get; private set; } = "";

    private static DateTimeOffset _resetAt = DateTimeOffset.MinValue;
    private static int _remain = -1;
    // v1.33.2：发布页（github.com 的 atom）在部分网络下根本不通，失败两次就歇 10 分钟，
    // 否则每次检查更新都要白等 5 秒超时
    private static int _atomFails;
    private static DateTimeOffset _atomSkipUntil = DateTimeOffset.MinValue;
    private static readonly Dictionary<string, (DateTimeOffset at, ReleaseInfo info)> MemCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, (DateTimeOffset at, List<ReleaseInfo> list)> ListCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly TimeSpan MemTtl = TimeSpan.FromMinutes(3);

    static GitHubService()
    {
        var handler = new HttpClientHandler { AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate };
        Http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("GTA6-LeiMeng-Launcher/1.0");
        Http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        var dlh = new HttpClientHandler { AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate };
        Dl = new HttpClient(dlh) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        Dl.DefaultRequestHeaders.UserAgent.ParseAdd("GTA6-LeiMeng-Launcher/1.0");
        // v1.34.14：走 api.github.com/repos/<o>/<r>/releases/assets/<id> 时不带这个头会返回 1 KB 的 JSON
        Dl.DefaultRequestHeaders.Accept.ParseAdd("application/octet-stream");
    }

    /// <summary>v1.33.2：现在是否处在 API 限流冷却期。</summary>
    public static bool Cooling => _remain == 0 && DateTimeOffset.Now < _resetAt;

    /// <summary>v1.33.2：距离额度恢复还有多少秒。</summary>
    public static int CooldownSeconds => Cooling ? Math.Max(1, (int)(_resetAt - DateTimeOffset.Now).TotalSeconds) : 0;

    /// <summary>v1.33.2：卡片上只塞得下一行，给短版「限流 · HH:mm 恢复（n 分钟）」，完整说明放在弹窗里。</summary>
    public static string QuotaShort()
    {
        if (!Cooling) return I18n.T("GitHub 限流 · 稍后重试");
        var at = DateTime.Now.AddSeconds(CooldownSeconds).ToString("HH:mm");
        var mins = Math.Max(1, CooldownSeconds / 60);
        return I18n.F("GitHub 限流 · {0} 恢复（{1} 分钟）", at, mins);
    }

    /// <summary>v1.33.2：给界面用的一句准确说明（还剩几次 / 什么时候恢复）。</summary>
    public static string QuotaNote()
    {
        if (Cooling)
        {
            var at = _resetAt.ToLocalTime().ToString("HH:mm");
            var mins = Math.Max(1, (CooldownSeconds + 59) / 60);
            return I18n.F("GitHub 限流：匿名额度用完了，{0} 恢复（约 {1} 分钟）· 填 Token 可提到 5000 次/小时", at, mins);
        }
        if (_remain > 0) return I18n.F("GitHub 剩余额度 {0} 次", _remain);
        return "";
    }

    private static HttpRequestMessage Req(string url)
    {
        var m = new HttpRequestMessage(HttpMethod.Get, url);
        // v1.34.25：Token 只发给 api.github.com，不能泄露给 gh-proxy 镜像
        if (!string.IsNullOrWhiteSpace(Token) && url.StartsWith("https://api.github.com/", StringComparison.OrdinalIgnoreCase))
            m.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Token.Trim());
        return m;
    }

    /// <summary>v1.34.25：GitHub API 元数据走「直连 + 两个实测可用的 gh-proxy 镜像」并发竞速。
    /// 国内直连 api.github.com 经常 12–16 秒甚至超时，而 gh-proxy.org / gh-proxy.com 实测 3–4 秒
    /// 就返回同样的 releases JSON；第一个成功的响应胜出，整体最多 15 秒。</summary>
    private static async Task<(string? json, string error)> FetchJsonAsync(string url, CancellationToken ct)
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(15));
        var urls = new List<string> { url };
        foreach (var m in DefaultMirrors.Take(2))
            if (!string.IsNullOrWhiteSpace(m) && !urls.Contains(m.TrimEnd('/') + "/" + url))
                urls.Add(m.TrimEnd('/') + "/" + url);
        var tasks = urls.Select(async u =>
        {
            try
            {
                using var req = Req(u);
                using var res = await Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, cts.Token);
                ReadQuota(res);
                if (!res.IsSuccessStatusCode)
                    return (ok: false, json: (string?)null, err: $"HTTP {(int)res.StatusCode} {res.ReasonPhrase}");
                var json = await res.Content.ReadAsStringAsync(cts.Token);
                return (ok: true, json, err: "");
            }
            catch (Exception ex)
            {
                return (ok: false, json: (string?)null, err: ex.Message);
            }
        }).ToList();
        var errors = new List<string>();
        while (tasks.Count > 0)
        {
            var done = await Task.WhenAny(tasks);
            tasks.Remove(done);
            var r = await done;
            if (r.ok)
            {
                cts.Cancel();
                return (r.json, "");
            }
            if (!string.IsNullOrEmpty(r.err)) errors.Add(r.err);
        }
        cts.Dispose();
        var eth = errors.FirstOrDefault(e => e.StartsWith("HTTP", StringComparison.Ordinal));
        return (null, eth ?? errors.FirstOrDefault() ?? I18n.T("网络不通"));
    }

    private static void ReadQuota(HttpResponseMessage res)
    {
        int? rem = null;
        long? reset = null;
        if (res.Headers.TryGetValues("x-ratelimit-remaining", out var r1) && int.TryParse(r1.FirstOrDefault(), out var n)) rem = n;
        if (res.Headers.TryGetValues("x-ratelimit-reset", out var r2) && long.TryParse(r2.FirstOrDefault(), out var s2)) reset = s2;
        if (rem.HasValue) _remain = rem.Value;
        if (rem.HasValue && rem.Value == 0 && reset.HasValue) _resetAt = DateTimeOffset.FromUnixTimeSeconds(reset.Value);
        else if (res.StatusCode == System.Net.HttpStatusCode.Forbidden || (int)res.StatusCode == 429)
        {
            _remain = 0;
            if (reset.HasValue) _resetAt = DateTimeOffset.FromUnixTimeSeconds(reset.Value);
            else if (_resetAt < DateTimeOffset.Now) _resetAt = DateTimeOffset.Now.AddMinutes(10);
        }
    }

    private static string CacheFile(string repo)
        => Path.Combine(AppPaths.BaseDir, "cache", "gh-" + repo.Replace('/', '-') + ".json");

    private static void SaveCache(ReleaseInfo info)
    {
        try
        {
            var p = CacheFile(info.Repo);
            Directory.CreateDirectory(Path.GetDirectoryName(p)!);
            File.WriteAllText(p, JsonSerializer.Serialize(info));
        }
        catch { }
    }

    private static ReleaseInfo? LoadCache(string repo)
    {
        try
        {
            var p = CacheFile(repo);
            if (!File.Exists(p)) return null;
            var info = JsonSerializer.Deserialize<ReleaseInfo>(File.ReadAllText(p));
            return info != null && !string.IsNullOrWhiteSpace(info.Tag) ? info : null;
        }
        catch { return null; }
    }

    /// <summary>
    /// v1.34.25：一次解析 releases.atom 里的全部 entry（最新在前），不占 API 额度。
    /// 更新检查与「历史版本」在 API 限流 / 拿不到附件时都靠它兜底。
    /// </summary>
    private static async Task<List<ReleaseInfo>> AtomEntriesAsync(string repo, CancellationToken ct)
    {
        var list = new List<ReleaseInfo>();
        if (DateTimeOffset.Now < _atomSkipUntil) return list;
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(8));
            using var res = await Http.GetAsync($"https://github.com/{repo}/releases.atom", cts.Token);
            if (!res.IsSuccessStatusCode)
            {
                if (++_atomFails >= 2) _atomSkipUntil = DateTimeOffset.Now.AddMinutes(10);
                return list;
            }
            var xml = await res.Content.ReadAsStringAsync(ct);
            var doc = System.Xml.Linq.XDocument.Parse(xml);
            var ns = doc.Root?.GetDefaultNamespace() ?? System.Xml.Linq.XNamespace.None;
            foreach (var e in doc.Descendants(ns + "entry"))
            {
                // v1.33.2：atom 的 <title> 是发布名（LarpCity v1.2.6-rc.2 (Windows NVIDIA, rc)），
                // 真正的 tag 在 <link href=".../releases/tag/v1.2.6-rc.2"> 里，必须从那儿取
                var link = e.Elements(ns + "link").Select(x => x.Attribute("href")?.Value ?? "").FirstOrDefault() ?? "";
                var title = e.Element(ns + "title")?.Value?.Trim() ?? "";
                var tag = title;
                const string tagMark = "/releases/tag/";
                int ti = link.IndexOf(tagMark, StringComparison.Ordinal);
                if (ti >= 0) tag = Uri.UnescapeDataString(link.Substring(ti + tagMark.Length));
                if (string.IsNullOrWhiteSpace(tag)) continue;
                list.Add(new ReleaseInfo
                {
                    Repo = repo,
                    Tag = tag,
                    Title = title.Length > 0 ? title : tag,
                    PreRelease = tag.Contains('-'),
                    HtmlUrl = link,
                    PublishedAt = DateTimeOffset.TryParse(e.Element(ns + "updated")?.Value, out var dt) ? dt : null
                });
            }
            _atomFails = 0;
            _atomSkipUntil = DateTimeOffset.MinValue;
        }
        catch { if (++_atomFails >= 2) _atomSkipUntil = DateTimeOffset.Now.AddMinutes(10); }
        return list;
    }

    private static async Task<ReleaseInfo?> AtomLatestAsync(string repo, bool includePrerelease, CancellationToken ct)
    {
        var all = await AtomEntriesAsync(repo, ct);
        return all.FirstOrDefault(x => includePrerelease || !x.PreRelease);
    }

    /// <summary>v1.34.25：只要 tag 列表（没有附件时调用方按命名规范补）。</summary>
    public static async Task<List<ReleaseInfo>> AtomReleasesAsync(string repo, int count = 50, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(repo)) return new List<ReleaseInfo>();
        var all = await AtomEntriesAsync(repo, ct);
        return all.Take(Math.Clamp(count, 1, 100)).ToList();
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
    /// v1.33.4-hotfix：把 https://ghfast.top/https://github.com/x/y 这种「镜像前缀 + 完整链接」剥回内层原始链接。
    /// 老调用点是先用 Mirror() 包一层再交给 DownloadAsync，DownloadAsync 看到的不再是 github.com，
    /// 内置镜像就一个都不会被追加 —— 先剥回来，候选源才补得全。
    /// </summary>
    public static string UnwrapMirror(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        var s = url.Trim();
        if (!s.StartsWith("http", StringComparison.OrdinalIgnoreCase)) return s;
        var idx = s.IndexOf("http", 4, StringComparison.OrdinalIgnoreCase);
        if (idx <= 0) return s;
        var inner = s.Substring(idx);
        return inner.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase) ? inner : s;
    }

    private static string HostOf(string full)
    {
        try { return new Uri(full).Host; } catch { return I18n.T("直连"); }
    }

    /// <summary>
    /// 下载候选源（去重，按优先级）：调用方指定镜像 → 全局 GitHubMirror → 传入链接原样（若已带镜像）
    /// → 直连 GitHub → 内置镜像 ghfast.top / gh-proxy.com。任何一处传的是镜像链接也能补齐其余源。
    /// </summary>
    /// <summary>
    /// v1.34.14（玩家 m39674）：源码包换成 codeload 的等价地址 —— github.com 连不上时
    /// codeload.github.com 往往还通（2026-12-14 实测 200，1.5 秒吐 80 KB）。
    /// </summary>
    public static string CodeloadOf(string url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        var m = System.Text.RegularExpressions.Regex.Match(url.Trim(),
            @"^https://github.com/([^/]+)/([^/]+)/archive/(?:refs/)?(tags|heads)/(.+)\.zip$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (!m.Success) return "";
        return "https://codeload.github.com/" + m.Groups[1].Value + "/" + m.Groups[2].Value
               + "/zip/refs/" + m.Groups[3].Value.ToLowerInvariant() + "/" + m.Groups[4].Value;
    }

    public static List<(string Url, string Who)> BuildSources(string url, string preferMirror = "", string altUrl = "")
    {
        var origin = UnwrapMirror(url);
        var gh = origin.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<(string, string)>();

        void Add(string full)
        {
            if (string.IsNullOrWhiteSpace(full)) return;
            full = full.Trim();
            if (!seen.Add(full)) return;
            list.Add((full, HostOf(full)));
        }

        void AddMirror(string m)
        {
            if (!gh || string.IsNullOrWhiteSpace(m)) return;
            var mm = m.Trim().TrimEnd('/') + "/";
            if (!mm.StartsWith("http", StringComparison.OrdinalIgnoreCase)) mm = "https://" + mm;
            Add(mm + origin);
        }

        Add(altUrl);                        // v1.34.14：api.github.com 的资产直链（不依赖任何镜像）
        AddMirror(preferMirror);
        AddMirror(DownloadMirror);
        if (!string.Equals(url.Trim(), origin, StringComparison.OrdinalIgnoreCase)) Add(url);
        Add(origin);
        Add(CodeloadOf(origin));            // v1.34.14：源码包走 codeload
        if (gh) foreach (var m in DefaultMirrors) AddMirror(m);
        return list;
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
    public static Task<(ReleaseInfo? info, string error)> GetLatestAsync(string repo, CancellationToken ct = default)
        => GetLatestAsync(repo, true, ct);

    /// <summary>
    /// v1.33.2：GitHub 的 /releases/latest 只返回「正式版」，pre-release 一律不返回 ——
    /// larp 的 v1.2.5 / v1.2.6-rc.2 都标了 pre-release，启动器因此一直以为上游停在 v1.2.4。
    /// 改成先读 /releases 列表（按发布时间倒序，含 pre-release），取第一条没标 draft 的；
    /// 限流时先用 releases.atom（不占额度）再用磁盘缓存兜底，都没有才报错。
    /// </summary>
    public static async Task<(ReleaseInfo? info, string error)> GetLatestAsync(string repo, bool includePrerelease, CancellationToken ct = default)
    {
        LastWasCached = false;
        LastNote = "";
        if (string.IsNullOrWhiteSpace(repo)) return (null, I18n.T("没有发布源"));

        if (MemCache.TryGetValue(repo, out var hit) && DateTimeOffset.Now - hit.at < MemTtl && (includePrerelease || !hit.info.PreRelease))
        {
            // v1.33.2：3 分钟内的重复点击不再走网络；缓存若是发布页兜底来的（没有附件列表），
            // 提示也要跟着变，不能当成「上游真没附件」
            if (hit.info.Assets.Count == 0)
            {
                LastWasCached = true;
                LastNote = Cooling ? I18n.T(" · 限流中，按发布页信息比对") : I18n.T(" · 按发布页信息比对");
            }
            return (hit.info, "");
        }

        string listError = "";
        if (!Cooling)
        {
            try
            {
                // v1.34.25：API 走直连 + gh-proxy 镜像并发竞速，不再被 12 秒超时拖进旧缓存
                var (json, fetchErr) = await FetchJsonAsync($"https://api.github.com/repos/{repo}/releases?per_page=20", ct);
                if (json != null)
                {
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.ValueKind == JsonValueKind.Array)
                    {
                        ReleaseInfo? first = null;
                        foreach (var r in doc.RootElement.EnumerateArray())
                        {
                            if (r.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True) continue;
                            var one = ParseRelease(repo, r);
                            if (string.IsNullOrWhiteSpace(one.Tag)) continue;
                            first ??= one;
                            if (!includePrerelease && one.PreRelease) continue;
                            MemCache[repo] = (DateTimeOffset.Now, one);
                            SaveCache(one);
                            return (one, "");
                        }
                        if (first != null)
                        {
                            MemCache[repo] = (DateTimeOffset.Now, first);
                            SaveCache(first);
                            return (first, "");
                        }
                    }
                }
                else listError = fetchErr;
            }
            catch (Exception ex) { listError = ex.Message; }
        }
        else listError = QuotaNote();

        // v1.34.25：不管 API 是限流、403/429 还是超时/断连，都先试发布页 atom（不占额度）
        {
            var atom = await AtomLatestAsync(repo, includePrerelease, ct);
            if (atom != null)
            {
                LastWasCached = true;
                _atomFails = 0;
                _atomSkipUntil = DateTimeOffset.MinValue;
                LastNote = Cooling ? I18n.T(" · 限流中，按发布页信息比对") : I18n.T(" · 按发布页信息比对");
                MemCache[repo] = (DateTimeOffset.Now, atom);
                return (atom, "");
            }
        }

        var cached = LoadCache(repo);
        if (cached != null)
        {
            LastWasCached = true;
            var at = System.IO.File.Exists(CacheFile(repo))
                ? System.IO.File.GetLastWriteTime(CacheFile(repo)).ToString("MM-dd HH:mm") : "";
            LastNote = (Cooling ? I18n.T(" · 限流中，显示上次缓存") : I18n.T(" · 显示上次缓存"))
                + (at.Length > 0 ? I18n.F("（{0} · 可能不是最新）", at) : I18n.T("（可能不是最新）"));
            return (cached, "");
        }

        if (Cooling) return (null, QuotaNote());

        try
        {
            var (json, fetchErr) = await FetchJsonAsync($"https://api.github.com/repos/{repo}/releases/latest", ct);
            if (json == null)
                return (null, Cooling ? QuotaNote() : (listError.Length > 0 ? listError : fetchErr));
            using var doc = JsonDocument.Parse(json);
            var one = ParseRelease(repo, doc.RootElement);
            MemCache[repo] = (DateTimeOffset.Now, one);
            SaveCache(one);
            return (one, "");
        }
        catch (Exception ex)
        {
            return (null, listError.Length > 0 ? listError : ex.Message);
        }
    }

    /// <summary>
    /// v1.30.0：「历史版本」下拉用 —— 一次拿多版更新记录（tag / 标题 / 正文 / 附件）。
    /// GitHub 的 /releases 按发布时间倒序，含预发布；调用方自己按 tag 过滤。
    /// </summary>
    public static async Task<(List<ReleaseInfo> list, string error)> GetReleasesAsync(string repo, int count = 30, CancellationToken ct = default)
    {
        var list = new List<ReleaseInfo>();
        if (string.IsNullOrWhiteSpace(repo)) return (list, I18n.T("没有发布源"));
        var key = repo + "#" + count;
        if (ListCache.TryGetValue(key, out var hit) && DateTimeOffset.Now - hit.at < MemTtl) return (hit.list, "");
        if (Cooling) return (list, QuotaNote());
        try
        {
            var n = Math.Clamp(count, 1, 100);
            var (json, fetchErr) = await FetchJsonAsync($"https://api.github.com/repos/{repo}/releases?per_page={n}", ct);
            if (json == null)
                return (list, Cooling ? QuotaNote() : fetchErr);
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Array)
                foreach (var r in doc.RootElement.EnumerateArray())
                    list.Add(ParseRelease(repo, r));
            ListCache[key] = (DateTimeOffset.Now, list);
            return (list, "");
        }
        catch (Exception ex)
        {
            return (list, ex.Message);
        }
    }

    /// <summary>
    /// v1.34.25：历史版本列表 = API /releases（带附件与正文）+ releases.atom（不占额度、永远给最新 tag）合并。
    /// API 限流、被拦，或 API 返回的列表比发布页旧时，atom 里多出来的新版按 atom 顺序补到前面；
    /// 两边都有的版本以 API 的为准（附件更全）。API 全挂时直接返回 atom 的列表。
    /// </summary>
    public static async Task<(List<ReleaseInfo> list, string error)> GetReleasesWithAtomAsync(string repo, int count = 30, CancellationToken ct = default)
    {
        var empty = new List<ReleaseInfo>();
        if (string.IsNullOrWhiteSpace(repo)) return (empty, I18n.T("没有发布源"));
        var key = repo + "#" + count;
        var mkey = key + "#merge";
        if (ListCache.TryGetValue(mkey, out var hit) && DateTimeOffset.Now - hit.at < MemTtl) return (hit.list, "");
        var n = Math.Clamp(count, 1, 100);
        var apiTask = GetReleasesAsync(repo, n, ct);
        var atomTask = AtomEntriesAsync(repo, ct);
        var (apiList, apiErr) = await apiTask;
        var atomList = await atomTask;
        if (atomList.Count == 0)
        {
            if (apiList.Count > 0) return (apiList.Take(n).ToList(), "");
            return (apiList, apiErr.Length > 0 ? apiErr : I18n.T("取不到历史版本"));
        }
        var byTag = new Dictionary<string, ReleaseInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var r in apiList)
            if (!string.IsNullOrWhiteSpace(r.Tag) && !byTag.ContainsKey(r.Tag)) byTag[r.Tag] = r;
        var merged = new List<ReleaseInfo>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var a in atomList)
        {
            if (!used.Add(a.Tag)) continue;
            if (byTag.TryGetValue(a.Tag, out var r))
            {
                if (string.IsNullOrWhiteSpace(r.Title)) r.Title = a.Title;
                merged.Add(r);
            }
            else merged.Add(a);
        }
        foreach (var r in apiList)
            if (!string.IsNullOrWhiteSpace(r.Tag) && used.Add(r.Tag)) merged.Add(r);
        merged = merged.Take(n).ToList();
        if (merged.Count > 0)
        {
            ListCache[mkey] = (DateTimeOffset.Now, merged);
            return (merged, "");
        }
        return (merged, apiErr.Length > 0 ? apiErr : I18n.T("取不到历史版本"));
    }

    /// <summary>v1.33.2：只补一版的附件列表（检查更新走 Atom 兜底时没有 assets，真下载前补一次）。</summary>
    public static async Task<ReleaseInfo?> GetReleaseByTagAsync(string repo, string tag, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(repo) || string.IsNullOrWhiteSpace(tag)) return null;
        if (Cooling) return null;
        try
        {
            var (json, _) = await FetchJsonAsync($"https://api.github.com/repos/{repo}/releases/tags/{Uri.EscapeDataString(tag)}", ct);
            if (json == null) return null;
            using var doc = JsonDocument.Parse(json);
            var one = ParseRelease(repo, doc.RootElement);
            if (!string.IsNullOrWhiteSpace(one.Tag)) SaveCache(one);
            return one;
        }
        catch { return null; }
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
            PublishedAt = r.TryGetProperty("published_at", out var p) && DateTimeOffset.TryParse(p.GetString(), out var dt) ? dt : null,
            PreRelease = r.TryGetProperty("prerelease", out var pre) && pre.ValueKind == JsonValueKind.True
        };
        if (r.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            foreach (var a in assets.EnumerateArray())
            {
                info.Assets.Add(new ReleaseAsset
                {
                    Name = a.TryGetProperty("name", out var an) ? an.GetString() ?? "" : "",
                    Url = a.TryGetProperty("browser_download_url", out var au) ? au.GetString() ?? "" : "",
                    ApiUrl = a.TryGetProperty("url", out var apu) ? apu.GetString() ?? "" : "",
                    Size = a.TryGetProperty("size", out var sz) && sz.TryGetInt64(out var s) ? s : 0
                });
            }
        }
        return info;
    }

    /// <summary>v1.33.4-hotfix：带「优先镜像」的下载。preferMirror 形如 https://ghfast.top/。</summary>
    public static Task<(bool ok, string error)> DownloadAsync(string url, string dest, IProgress<double>? progress, string preferMirror)
        => DownloadAsync(url, dest, progress, default, preferMirror);

    /// <summary>
    /// v1.33.5：先用直连 GitHub 试 20 秒（网络好的环境最快、也最省镜像），下不动再换镜像 ——
    /// 镜像阶段带断点续传（.part + Range）+ 单源 45 秒时间片 + 最多 3 轮。
    /// </summary>
    public static async Task<(bool ok, string error)> DownloadAsync(string url, string dest, IProgress<double>? progress, CancellationToken ct = default, string preferMirror = "", string altUrl = "")
    {
        if (string.IsNullOrWhiteSpace(url)) return (false, I18n.T("链接为空"));
        try { Directory.CreateDirectory(Path.GetDirectoryName(dest)!); } catch { }

        var origin = UnwrapMirror(url);
        var gh = origin.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase);
        var part = dest + ".part";
        var errs = new List<string>();
        DlBytes = 0;
        DlTotal = 0;

        // 阶段一：直连 GitHub。v1.34.7：20 秒缩到 8 秒 —— 直连不通时每颗按钮都要白等 20 秒，
        // 玩家以为卡死；8 秒拿不到数据就直接交镜像，.part 留着让镜像续传
        if (gh)
        {
            if (await RunAsync(new List<(string, string)> { (origin, HostOf(origin)) }, 1, TimeSpan.FromSeconds(8), part, dest, progress, errs, ct))
                return (true, "");
            Logger.Info(I18n.T("直连 GitHub 8 秒没下完，换镜像续传"));
        }

        // 阶段二：镜像（用户配的 → 全局配的 → 内置 ghfast.top / gh-proxy.com / ghproxy.net），断点续传
        var all = BuildSources(url, preferMirror, altUrl);
        var mirrors = all.Where(s => !string.Equals(s.Url, origin, StringComparison.OrdinalIgnoreCase)).ToList();
        if (mirrors.Count == 0) mirrors = all;

        // v1.34.7：先并发实测各通道（5.6 秒封顶），把真能下的源按快慢排前面 ——
        // 原来按固定顺序死试，第一个源不通就要等满一个时间片才开始试下一个
        try { await ProbeChannelsAsync(url); } catch { }
        if (_channels.Count > 0)
        {
            var rank = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < _channels.Count; i++) rank[_channels[i].Url] = _channels[i].Ok ? i : 100 + i;
            mirrors = mirrors.OrderBy(s => rank.TryGetValue(s.Url, out var i) ? i : 50).ToList();
            Logger.Info(I18n.T("镜像试序：") + string.Join(" → ", mirrors.Select(s => s.Who)));
        }

        // v1.34.10（用户 m38816）：3 轮 -> 5 轮。每一轮都是 .part 续传，失败成本只是重连一次
        if (await RunAsync(mirrors, 5, TimeSpan.Zero, part, dest, progress, errs, ct))
            return (true, "");

        try { if (File.Exists(part) && new FileInfo(part).Length == 0) File.Delete(part); } catch { }
        return (false, errs.Count > 0 ? string.Join("；", errs.Distinct().Take(4)) : I18n.T("网络不通"));
    }

    /// <summary>
    /// v1.33.5：把「多源 × 多轮 × 断点续传」抽出来，直连阶段与镜像阶段共用。
    /// hardLimit 为零时用空闲超时：首块续传 30 秒 / 全新 12 秒，之后每收到一块重置 30 秒，
    /// 单源另有 45 分钟硬上限（v1.34.10：原来是拿到首块后只给 90 秒总时长，大包永远下不完）。
    /// </summary>
    private static async Task<bool> RunAsync(List<(string Url, string Who)> sources, int rounds, TimeSpan hardLimit,
        string part, string dest, IProgress<double>? progress, List<string> errs, CancellationToken ct)
    {
        for (int round = 0; round < rounds; round++)
        {
            foreach (var (full, who) in sources)
            {
                ct.ThrowIfCancellationRequested();
                long have = 0;
                try { if (File.Exists(part)) have = new FileInfo(part).Length; } catch { have = 0; }
                long got = 0;
                using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
                if (hardLimit <= TimeSpan.Zero) budget.CancelAfter(TimeSpan.FromMinutes(45));
                try
                {
                    using var req = new HttpRequestMessage(HttpMethod.Get, full);
                    if (have > 0) req.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(have, null);
                    using var slot = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    slot.CancelAfter(hardLimit > TimeSpan.Zero ? hardLimit : TimeSpan.FromSeconds(15));   // 等响应头也不能无限挂
                    using var res = await Dl.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, slot.Token);
                    if (res.StatusCode == System.Net.HttpStatusCode.RequestedRangeNotSatisfiable)
                    {
                        try { if (File.Exists(dest)) File.Delete(dest); File.Move(part, dest); } catch { }
                        return true;
                    }
                    if (!res.IsSuccessStatusCode)
                    {
                        errs.Add(who + " HTTP " + (int)res.StatusCode);
                        continue;
                    }
                    bool append = have > 0 && res.StatusCode == System.Net.HttpStatusCode.PartialContent;
                    if (!append) have = 0;
                    long total = res.Content.Headers.ContentLength is long cl ? cl + have : -1;
                    DlTotal = total;
                    DlBytes = have;
                    await using var a = await res.Content.ReadAsStreamAsync(ct);
                    await using var b = new FileStream(part, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 81920, true);
                    var buffer = new byte[81920];
                    long read = 0;
                    int n;
                    // v1.34.10（用户 m38816）：原来是「拿到第一块后再给 90 秒总时长」—— Streamline 276 MB
                    // 在 150 KB/s 的镜像上要下半小时，每个时间片只到 13 MB，怎么试都失败。
                    // 改成空闲超时：只要还在来数据就不掐，30 秒没有新数据才换源；单源另有 45 分钟硬上限。
                    using var idle = CancellationTokenSource.CreateLinkedTokenSource(hardLimit > TimeSpan.Zero ? slot.Token : budget.Token);
                    if (hardLimit <= TimeSpan.Zero) idle.CancelAfter(TimeSpan.FromSeconds(have > 0 ? 30 : 12));
                    while (true)
                    {
                        n = await a.ReadAsync(buffer, idle.Token);
                        if (n <= 0) break;
                        await b.WriteAsync(buffer.AsMemory(0, n), idle.Token);
                        read += n;
                        got = read;
                        DlBytes = have + read;
                        if (hardLimit <= TimeSpan.Zero) idle.CancelAfter(TimeSpan.FromSeconds(30));   // 每收到一块就重置空闲计时
                        if (total > 0) progress?.Report((double)(have + read) / total);
                    }
                    await b.FlushAsync(ct);
                    b.Close();
                    if (total > 0 && have + read < total)
                    {
                        errs.Add(who + I18n.F(" 只收到 {0}/{1}", HumanSize(have + read), HumanSize(total)));
                        continue;   // .part 留着，下一个源接着续
                    }
                    try { if (File.Exists(dest)) File.Delete(dest); } catch { }
                    File.Move(part, dest);
                    Logger.Info(I18n.F("下载完成：{0} · {1}", who, HumanSize(have + read)));
                    return true;
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    // v1.34.10：文案写清「这次收到多少」—— 原来的「超时（一直没有数据）」在已经下了
                    // 十几兆的情况下是错的，玩家会以为是网络完全不通
                    errs.Add(budget.IsCancellationRequested
                        ? who + I18n.F(" 45 分钟没下完（这次收到 {0}）", HumanSize(got))
                        : who + I18n.F(" 卡住了（这次收到 {0}）", HumanSize(got)));
                }
                catch (Exception ex)
                {
                    var m = ex.Message.Length > 40 ? ex.Message.Substring(0, 40) : ex.Message;
                    errs.Add(who + " " + m);
                }
                // 失败也保留 .part，下一个源 / 下一轮带 Range 续传
            }
        }
        return false;
    }

    /// <summary>比较 v1.2.3 形式版本号；a &gt; b 返回 1。</summary>
    public static int CompareVersions(string a, string b)
    {
        static int[] Parts(string s)
        {
            s = s.Trim().TrimStart('v', 'V');
            // v1.33.2：tag 也可能是「LarpCity v1.2.6-rc.2」这种带前缀的发布名，从第一个数字开始取
            int st = 0;
            while (st < s.Length && !char.IsDigit(s[st])) st++;
            var cleaned = new string(s.Substring(st).TakeWhile(c => char.IsDigit(c) || c == '.').ToArray());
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
