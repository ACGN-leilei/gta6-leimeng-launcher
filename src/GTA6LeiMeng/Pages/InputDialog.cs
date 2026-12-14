using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.16.0：按键设置 —— 照 GTA6「设置 → 控制方案 → 预览」复刻：
/// 左边是方案列表（徒步 / 瞄准 / 近战 / 陆地·水上载具 / 飞行载具 / 自行车 / 游泳 / 跳伞），
/// 中间是 Xbox 手柄示意图（A B X Y LB RB LT RT LS RS View Menu 十字键全部可点），
/// 手柄左右各一列动作表（动作名 + 当前键鼠键位）。点手柄按钮或动作行都能改键：
/// 一个动作最多挂 4 个键鼠键（GTA5 PC 版那套多键位），改完写回游戏层。
/// v1.17.0：去掉「录制按键 / 清空这个动作 / 保存」三个按钮 —— 选中动作后直接按键就录入并自动保存；
/// v1.20.0：保存按钮回来了，但改成了「数改动」的语义 —— 改键先落本地，按钮显示「保存 (N)」，点它写进当前层，关窗口自动补写，
/// 双击动作行（或手柄按钮、键位块）就清空这一个动作。</summary>
public sealed class InputDialog : Form
{
    private readonly InputMap _map;
    private readonly MainForm _host;
    private readonly List<ControlScheme> _schemes;
    private ControlScheme _cur;

    private int _schemeIdx;
    private int _selSide = -1;          // 0 = 左表, 1 = 右表, -1 = 只选了一个手柄按钮
    private int _selRow = -1;
    private string _selPad = "";
    private string _hint = "";

    private readonly List<RectangleF> _chipHits = new();
    // v1.33.2-hotfix6：按用户要求删掉「读取游戏内方案」「写回游戏」两个按钮 —— larp 的键位只有
    // controls.ini 一条路径，读回来永远是启动器刚写下去的东西，两个按钮只会让人误点把本地覆盖掉。
    // 现在只留「读取兼容层方案」（指定从哪层读）和「恢复默认」。
    private readonly UiButton _reset, _save, _export, _import, _close, _readLayer;
    private readonly string? _preferLayer;   // v1.28.5：从层页打开时锁定的层
    private int _pending;              // v1.20.0：还没写进游戏层的改键条数
    private Dictionary<string, string> _baseline = new(StringComparer.OrdinalIgnoreCase);
    // v1.28.10：当前兼容层里的实际键（手柄显示名 → 键名），手柄一览那一列显示它
    private readonly Dictionary<string, string> _layerPadKeys = new(StringComparer.OrdinalIgnoreCase);
    private string _layerTag = "";     // 例如 larp / Darner

    /// <summary>v1.34.27：vodka 层的虚拟按钮动作名（vodka.exe 内置 Controls 语义，和 larp 的按钮表不同）。</summary>
    private static string VodkaPadActions(string pad) => pad switch
    {
        "A" => "疾跑/确认",
        "B" => "换弹/取消",
        "X" => "跳跃/近战",
        "Y" => "互动/上下车",
        "LB" => "武器轮盘",
        "RB" => "掩护",
        "LT" => "瞄准",
        "RT" => "开枪",
        "LS" => "蹲下/潜行",
        "RS" => "后看/弧线",
        "Menu" => "暂停",
        "View" => "地图",
        "DpadUp" => "手机",
        "DpadDown" => "向下",
        "DpadLeft" => "向左",
        "DpadRight" => "切人/右",
        _ => "",
    };

    private static readonly Color PadFill = Color.FromArgb(240, 244, 240, 250);
    private static readonly Color PadLine = Color.FromArgb(150, 168, 158, 190);

    public InputDialog(InputMap map, MainForm host, string? layer = null)
    {
        _map = map;
        _host = host;
        _preferLayer = layer;
        _schemes = ControlScheme.Load();
        _schemeIdx = Math.Clamp(_schemes.FindIndex(s => s.Id == "foot"), 0, _schemes.Count - 1);
        _cur = _schemes[_schemeIdx];
        _baseline = Snapshot(_schemes);

        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1240, 760);
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        KeyPreview = true;
        // 双击要能被 OnMouseDoubleClick 收到（自绘窗体不能只靠 StandardClick）
        SetStyle(ControlStyles.StandardClick | ControlStyles.StandardDoubleClick, true);

        // v1.28.5：读取兼容层方案 —— 指定从哪一层读（larp / Darner / Foxhound / ReVIctory），不跟随启动方式
        _readLayer = Btn("读取兼容层方案", "download", UiButton.Kind.Soft, 152, ReadFromLayerMenu);
        _reset = Btn("恢复默认", "undo", UiButton.Kind.Ghost, 108, ResetScheme);
        // v1.20.0：保存按钮 —— 自己数「还没写进游戏层的改键」，点它就落盘；退出窗口也会自动补写一次
        _save = Btn("保存", "check", UiButton.Kind.Primary, 112, () => SavePending(false));
        _save.FitToText = false;
        _export = Btn("导出配置", "download", UiButton.Kind.Ghost, 112, ExportProfile);
        _import = Btn("导入配置", "folder", UiButton.Kind.Ghost, 112, ImportProfile);
        _close = Btn("×", null, UiButton.Kind.Ghost, 36, () => { DialogResult = DialogResult.Cancel; Close(); });
        _close.FitToText = false;
        _close.Font = Theme.Font(13f, true);

        Logger.Info(LeiMeng.Core.I18n.T("[按键] 按键设置已打开 · ") + _schemes.Count + LeiMeng.Core.I18n.T(" 套方案 · 当前 ") + _cur.Name + LeiMeng.Core.I18n.T(" · 直接按键录入，改完点保存"));
        if (_preferLayer != null) ReadFromLayer(_preferLayer, true);   // v1.28.5：从层页打开就认那一层
        else SyncFromLayer(true);      // v1.19.0：打开就先按当前层对齐，界面显示 = 游戏实际
        LayoutButtons();
    }

    private UiButton Btn(string text, string? icon, UiButton.Kind kind, int minW, Action onClick)
    {
        var b = new UiButton { Text = text, IconKind = icon, Style = kind, Height = 38, MinWidth = minW };
        b.Click += (_, _) => { UiSound.Click(); onClick(); };
        Controls.Add(b);
        return b;
    }

    private void LayoutButtons()
    {
        int by = Height - 62;

        // v1.28.11：导出 / 导入配置挪到标题栏右侧（× 左边）。原来底部一行七个按钮，
        // 左组四个一撑宽就压到右组的「导出配置」上，看起来像「恢复默认」叠在它上面。
        int topX = Width - 24 - 36 - 10;
        foreach (var b in new[] { _import, _export })
        {
            b.SyncWidth();
            topX -= b.Width;
            b.SetBounds(topX, 20, b.Width, 32);
            topX -= 8;
        }

        int rightX = Width - 24;
        _save.SyncWidth();
        rightX -= _save.Width;
        _save.SetBounds(rightX, by, _save.Width, 38);

        // 左组四个：按剩余宽度等比收窄，绝不允许越过「保存」按钮
        int x = 24;
        int limit = rightX - 12;
        var left = new[] { _readLayer, _reset };   // v1.33.2-hotfix6：删掉读取游戏内方案 / 写回游戏
        int total = (left.Length - 1) * 8;
        foreach (var b in left) { b.SyncWidth(); total += b.Width; }
        int shrink = total > limit - x ? total - (limit - x) : 0;
        foreach (var b in left)
        {
            int w = b.Width;
            if (shrink > 0) w = Math.Max(76, w - (int)Math.Round(shrink * (double)b.Width / total));
            b.SetBounds(x, by, w, 38);
            x += w + 8;
        }

        _close.SetBounds(Width - 24 - 36, 20, 36, 32);
        _close.BringToFront();
    }

    private SchemeAction? Selected()
    {
        if (_selSide == 0 && _selRow >= 0 && _selRow < _cur.Left.Count) return _cur.Left[_selRow];
        if (_selSide == 1 && _selRow >= 0 && _selRow < _cur.Right.Count) return _cur.Right[_selRow];
        if (_selSide < 0 && _selPad.Length > 0)
        {
            // v1.33.2：这个按钮管着多件事时必须先挑一行（否则永远录到第一条「开枪」）
            var owners = _cur.All.Where(a => a.Xbox == _selPad).ToList();
            return owners.Count == 1 ? owners[0] : null;
        }
        return null;
    }

    private bool HasSelection => Selected() != null || _selPad.Length > 0;

    private List<string> KeysOfSelection()
    {
        var act = Selected();
        if (act != null) return act.Keys;
        // v1.33.2：按钮管着多件事、还没挑行时不显示任何键（否则会拿旧的按钮级键冒充）
        if (_selPad.Length > 0 && _cur.All.Count(a => a.Xbox == _selPad) > 1) return new List<string>();
        if (_selPad.Length > 0 && _map.XboxMap.TryGetValue(ControlScheme.KeyOfPad(_selPad), out var v)
            && !string.IsNullOrWhiteSpace(v) && v != "未绑定")
            return new List<string> { v };
        return new List<string>();
    }

    // ---------------- 操作 ----------------

    /// <summary>v1.19.0：从「当前启动方式对应的层」读键位（Darner → bindings.ini，
    /// Foxhound → controls.txt，ReVIctory → controls.txt），读到的值直接套进 8 套方案。</summary>
    private void SyncFromLayer(bool silent, bool force = false)
    {
        var cfg = _host.Config;
        InputMap.DarnerHome = cfg.DarnerHome;      // 键位文件跟着配置里的数据目录走
        var layer = InputMap.LayerOf(cfg);
        var (ok, msg) = _map.ImportXboxFromLayer(cfg);
        int n = 0;
        int diff = 0;
        string tail = "";
        if (ok)
        {
            // v1.22.0：打开对话框不再无条件用层里的值覆盖本地 —— 本地改过的键（比如把蹲下改成 Ctrl）
            // 会被层里旧的 stock 值顶掉，看起来就像「改了没生效 / 绑错成 E」。本地和层不一致时以本地为准，
            // 差异记成待写入，点「保存」写回层；只有点「读取游戏内方案」才强制用层里的值覆盖本地。
            if (!force)
            {
                var local = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var s in _schemes)
                    foreach (var a in s.All)
                    {
                        var key = ControlScheme.KeyOfPad(a.Xbox);
                        if (key.Length == 0 || a.Keys.Count == 0 || local.ContainsKey(key)) continue;
                        local[key] = a.Keys[0];
                    }
                foreach (var kv in local)
                {
                    string cur = _map.XboxMap.TryGetValue(kv.Key, out var v) ? v : "";
                    if (!string.Equals(cur, kv.Value, StringComparison.OrdinalIgnoreCase)) diff++;
                }
                if (diff > 0)
                {
                    SyncSchemeToMap();   // 以本地为准
                    _pending = Math.Max(_pending, diff);
                    RefreshSaveButton();
                }
            }
            if (diff == 0)
            {
                foreach (var s in _schemes) n += s.SyncFromXboxMap(_map);
                ControlScheme.SaveAll(_schemes);
                tail = n > 0 ? " · 同步了 " + n + " 处键位" : " · 与游戏一致";
            }
            else tail = " · 本地有 " + diff + " 处键位和层里不同（以本地为准，点「保存」写回层）";
        }
        _hint = ok
            ? "当前层 " + InputMap.LayerLabel(layer) + " · " + msg + tail
            : "当前层 " + InputMap.LayerLabel(layer) + " · " + msg;
        if (!silent)
        {
            Logger.Write((ok ? "✓ " : "× ") + _hint);
            _host.SetStatus(_hint);
        }
        LoadLayerPadKeys(layer);
        Invalidate();
    }

    /// <summary>v1.28.11：「读取游戏内方案」= 按当前层读它的原生键位文件。
    /// 以前它直接走 ImportXboxFromLayer，larp 层那条分支只回一句「请用「从 larp 读」那一项」，
    /// 于是点这个按钮什么都没发生 —— 现在统一走 ReadFromLayer 的分发，四层都能读。</summary>
    private void ReadFromGame()
    {
        var layer = _preferLayer ?? InputMap.LayerOf(_host.Config);
        ReadFromLayer(layer, false);
    }

    /// <summary>v1.28.5：「读取兼容层方案」的下拉 —— 四层各读各的键位文件，
    /// larp 读 controls.ini 的键鼠语义映射，其余三层读手柄按钮表。</summary>
    private void ReadFromLayerMenu()
    {
        var menu = new ContextMenuStrip
        {
            Font = Theme.Font(9.5f),
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            ShowImageMargin = false,
            Renderer = new ToolStripProfessionalRenderer(new DarkMenu()),
        };
        foreach (var (key, label) in new[]
        {
            ("larp", "从 larp 读（controls.ini · 键鼠）"),
            ("darner", "从 Darner 读（bindings.ini · 手柄）"),
            ("foxhound", "从 Foxhound 读（controls.txt · 手柄）"),
            ("revictory", "从 ReVIctory 读（controls.txt · 手柄）"),
        })
        {
            var it = new ToolStripMenuItem(label) { ForeColor = Theme.Text };
            var k = key;
            it.Click += (_, _) => ReadFromLayer(k, false);
            menu.Items.Add(it);
        }
        menu.Show(_readLayer, new Point(0, _readLayer.Height));
    }

    /// <summary>v1.28.5：从指定层读键位并套进 8 套方案。
    /// 与 SyncFromLayer 的区别是「不跟随启动方式」—— 用户想拿 larp 的键位当底版，切层不必来回切启动方式。</summary>
    private void ReadFromLayer(string layer, bool silent)
    {
        var cfg = _host.Config;
        InputMap.DarnerHome = cfg.DarnerHome;
        InputMap.LarpDir = string.IsNullOrWhiteSpace(cfg.LarpDir) ? cfg.LarpHome : cfg.LarpDir;
        var (ok, msg) = layer == "larp" ? _map.ImportLarp() : _map.ImportXboxFromLayerName(layer);
        var tail = "";
        if (ok)
        {
            int n = 0;
            foreach (var s in _schemes) n += s.SyncFromXboxMap(_map);
            ControlScheme.SaveAll(_schemes);
            if (n > 0) { _pending = Math.Max(_pending, n); RefreshSaveButton(); }
            tail = n > 0 ? " · 套进 8 套方案 " + n + " 处" : " · 与本地方案一致";
        }
        if (ok) LoadLayerPadKeys(layer);
        _hint = (ok ? "已读取 " : "读取失败 ") + InputMap.LayerLabel(layer) + " 方案 · " + msg + tail;
        if (!silent) { Logger.Write((ok ? "✓ " : "× ") + _hint); _host.SetStatus(_hint); }
        Invalidate();
    }

    /// <summary>v1.28.10：把「当前兼容层里的实际键」读成 pad → 键 的字典。
    /// larp 没有手柄表，按 LarpPairs 的语义项反推到手柄按钮（jump→A / interact→Y / cover→LB / crouch→B /
    /// aim_key→LT / menu→Menu / 十字键），其余层直接读手柄表（xA / xLB …）。</summary>
    private void LoadLayerPadKeys(string layer)
    {
        _layerPadKeys.Clear();
        _layerTag = "";
        try
        {
            if (layer == "larp")
            {
                var path = InputMap.LarpControlsPath;
                if (!System.IO.File.Exists(path)) return;
                var raw = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var l0 in System.IO.File.ReadAllLines(path))
                {
                    var l = l0.Trim();
                    if (l.Length == 0 || l[0] == '#' || l[0] == ';') continue;
                    var eq = l.IndexOf('=');
                    if (eq <= 0) continue;
                    raw[l.Substring(0, eq).Trim()] = l.Substring(eq + 1).Trim();
                }
                // v1.34.26：按 larp F10 自己写的语义项 → 虚拟按钮对应（sprint=A 跳跃、jump=X 近战/换弹、
                // reload=B 蹲下、crouch=LS 奔跑、enter_vehicle=Y 上下车、interact=D-pad Right 互动 …）。
                // 以前这里把 jump 当 A、interact 当 Y，界面把手柄 Y 显示成互动键 E，用户看到的就是「人物切换绑成 E」。
                foreach (var (game, pad) in new[]
                {
                    ("sprint", "A"), ("reload", "B"), ("jump", "X"), ("crouch", "LS"),
                    ("enter_vehicle", "Y"), ("cover", "RB"),
                    ("weapon_wheel", "LB"), ("look_behind", "RS"), ("aim_key", "LT"),
                    ("shoot_key", "RT"), ("menu", "Menu"), ("view", "View"),
                    ("dpad_up", "DpadUp"), ("dpad_down", "DpadDown"), ("dpad_left", "DpadLeft"),
                })
                    if (raw.TryGetValue(game, out var v) && v.Length > 0) _layerPadKeys[pad] = v;
                // v1.34.27：角色切换 = 按住 D-pad Right + RB，larp 里驱动 D-pad Right 的是 interact（不是 dpad_right）；
                // interact 为空时才回退到 dpad_right，右列才能和左列「角色切换 P」显示一致。
                string? rightV = null;
                if (raw.TryGetValue("interact", out var iv) && iv.Length > 0 && !iv.Equals("none", StringComparison.OrdinalIgnoreCase)) rightV = iv;
                else if (raw.TryGetValue("dpad_right", out var rv) && rv.Length > 0) rightV = rv;
                if (rightV != null) _layerPadKeys["DpadRight"] = rightV;
                _layerTag = "larp";
            }
            else
            {
                // v1.34.18：这一列必须以层里的键位文件为准（bindings.ini / controls.txt 的「按钮 = 键」表）。
                // 以前直接用内存里的 XboxMap，它是同步的中间态 —— 玩家把 Y 从 F 改成 P 之后界面还显示 F。
                var path = InputMap.LayerPath(layer);
                if (System.IO.File.Exists(path))
                {
                    foreach (var raw in System.IO.File.ReadAllLines(path))
                    {
                        var l = raw.Trim();
                        if (l.Length == 0 || l[0] == '#' || l[0] == ';') continue;
                        var eq = l.IndexOf('=');
                        if (eq <= 0) continue;
                        var pad = PadOfName(l.Substring(0, eq).Trim());
                        var val = l.Substring(eq + 1).Trim();
                        if (pad.Length > 0 && val.Length > 0) _layerPadKeys[pad] = val;
                    }
                }
                if (_layerPadKeys.Count == 0)
                    foreach (var kv in _map.XboxMap)
                    {
                        if (string.IsNullOrWhiteSpace(kv.Value) || kv.Value == "未绑定") continue;
                        var pad = ControlScheme.PadOfKey(kv.Key);
                        if (pad.Length > 0) _layerPadKeys[pad] = kv.Value;
                    }
                _layerTag = InputMap.LayerLabel(layer);
            }
        }
        catch (Exception ex) { Logger.Warn(LeiMeng.Core.I18n.T("[按键] 读取层当前键失败：") + ex.Message); }
        // v1.34.18 诊断：界面这一列到底取自哪份数据
        Logger.Info("[keys] 当前层 " + layer + " · 层键 " + (_layerPadKeys.Count == 0 ? "(空)" : string.Join(", ", _layerPadKeys.Select(kv => kv.Key + "=" + kv.Value))) + " · XboxMap.Y=" + (_map.XboxMap.TryGetValue("xY", out var xy) ? xy : "(无)"));
    }

    /// <summary>v1.34.18：层键位文件里的按钮名（a / A / lb / menu / dpad_up …）→ 方案里的 pad 名。
    /// 大小学不敏感；认不出来返回空串。</summary>
    private static string PadOfName(string name)
    {
        switch (name.Trim().ToLowerInvariant())
        {
            case "a": return "A";
            case "b": return "B";
            case "x": return "X";
            case "y": return "Y";
            case "lb": return "LB";
            case "rb": return "RB";
            case "lt": return "LT";
            case "rt": return "RT";
            case "ls": return "LS";
            case "rs": return "RS";
            case "menu": case "start": return "Menu";
            case "view": case "back": case "select": return "View";
            case "dpad_up": case "dpadup": case "up": return "DpadUp";
            case "dpad_down": case "dpaddown": case "dpaddn": case "down": return "DpadDown";
            case "dpad_left": case "dpadleft": case "dpadlf": case "left": return "DpadLeft";
            case "dpad_right": case "dpadright": case "dpadrt": case "right": return "DpadRight";
            default: return "";
        }
    }

    /// <summary>下拉菜单的暗色渲染（默认是系统浅色，压在暗背景上很扎眼）。</summary>
    private sealed class DarkMenu : ProfessionalColorTable
    {
        public override Color MenuItemSelected => Theme.PanelHover;
        public override Color MenuItemBorder => Theme.Line;
        public override Color MenuBorder => Theme.Line;
        public override Color ToolStripDropDownBackground => Theme.PanelAlt;
        public override Color ImageMarginGradientBegin => Theme.PanelAlt;
        public override Color ImageMarginGradientMiddle => Theme.PanelAlt;
        public override Color ImageMarginGradientEnd => Theme.PanelAlt;
    }

    [Obsolete("v1.33.2-hotfix6：按钮已删，保留方法给 SavePending 与旧调用兜底")]
    private void WriteToGame()
    {
        SyncSchemeToMap();
        _map.Save();
        var (ok, msg) = _map.ExportXboxToLayer(_host.Config);
        if (ok) { _pending = 0; RefreshSaveButton(); }
        _hint = msg + OneSlotNote() + LayerNote();
        Logger.Write((ok ? "✓ " : "× ") + _hint);
        _host.SetStatus(_hint);
        Invalidate();
    }

    /// <summary>v1.18.0：把这套方案 + 手柄表 + 键鼠表 + 鼠标手感导出成一个 json（默认落桌面）。</summary>
    private void ExportProfile()
    {
        using var dlg = new SaveFileDialog
        {
            Title = "导出按键配置",
            Filter = "按键配置 (*.json)|*.json",
            FileName = KeyProfile.DefaultFileName,
            DefaultExt = "json",
            AddExtension = true,
            OverwritePrompt = true,
            InitialDirectory = KeyProfile.DefaultDir,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) { _hint = "已取消导出"; Invalidate(); return; }
        SyncSchemeToMap();
        var (ok, msg) = KeyProfile.Export(dlg.FileName, _schemes, _map);
        _hint = msg;
        Logger.Write((ok ? "✓ " : "× ") + msg);
        _host.SetStatus(msg);
        Invalidate();
    }

    /// <summary>v1.18.0：读一个导出的 json，套进界面并立刻落盘 + 写回游戏层。</summary>
    private void ImportProfile()
    {
        using var dlg = new OpenFileDialog
        {
            Title = "导入按键配置",
            Filter = "按键配置 (*.json)|*.json|所有文件 (*.*)|*.*",
            InitialDirectory = KeyProfile.DefaultDir,
            CheckFileExists = true,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) { _hint = "已取消导入"; Invalidate(); return; }
        var (ok, msg, profile) = KeyProfile.Import(dlg.FileName);
        if (!ok || profile == null)
        {
            _hint = msg;
            Logger.Warn(LeiMeng.Core.I18n.T("[按键] ") + msg);
            _host.SetStatus(msg);
            Invalidate();
            return;
        }
        string applied = profile.ApplyTo(_schemes, _map);
        SyncSchemeToMap();
        _schemeIdx = Math.Clamp(_schemes.FindIndex(s => s.Id == "foot"), 0, _schemes.Count - 1);
        _cur = _schemes[_schemeIdx];
        _selSide = -1;
        _selRow = -1;
        _selPad = "";
        ControlScheme.SaveAll(_schemes);
        _map.Save();
        var (wok, wmsg) = _map.ExportXboxToLayer(_host.Config);
        if (wok) { _pending = 0; RefreshSaveButton(); }
        _hint = "已导入 " + System.IO.Path.GetFileName(dlg.FileName) + " · " + applied + " · 已写回游戏层";
        Logger.Write((wok ? "✓ " : "× ") + _hint + " · " + wmsg);
        _host.SetStatus(LeiMeng.Core.I18n.T("按键配置已导入 · ") + applied);
        Invalidate();
    }

    private void ResetScheme()
    {
        var def = ControlScheme.Defaults().FirstOrDefault(s => s.Id == _cur.Id);
        if (def == null) return;
        _cur.Left = def.Left;
        _cur.Right = def.Right;
        AutoSave("「" + _cur.Name + "」已恢复默认键位");
    }

    /// <summary>v1.20.0：改键先落到本地（方案 JSON + 启动器映射，一定不丢），并记一条「待写入」；
    /// 写游戏层交给「保存」按钮，关窗口时也会自动补写一次。</summary>
    private void AutoSave(string what)
    {
        SyncSchemeToMap();
        ControlScheme.SaveAll(_schemes);
        _map.Save();
        _pending++;
        RefreshSaveButton();
        var layer = InputMap.LayerLabel(InputMap.LayerOf(_host.Config));
        _hint = what + " · 有 " + _pending + " 项改动还没写进 " + layer + "，点「保存」写进去（关窗口也会自动保存）";
        _host.SetStatus(LeiMeng.Core.I18n.T("按键改动 ") + _pending + LeiMeng.Core.I18n.T(" 项 · 点「保存」写入 ") + layer);
        Logger.Write(LeiMeng.Core.I18n.T("· 按键改动 · ") + what + LeiMeng.Core.I18n.T(" · 待写 ") + _pending + LeiMeng.Core.I18n.T(" 项"));
        Invalidate();
    }

    /// <summary>v1.20.0：保存按钮的文案 / 颜色跟着「待写入条数」走，一眼能看出有没有没保存的改动。</summary>
    private void RefreshSaveButton()
    {
        _save.Text = _pending > 0 ? "保存 (" + _pending + ")" : "保存";
        _save.Style = _pending > 0 ? UiButton.Kind.Primary : UiButton.Kind.Soft;
        _save.Invalidate();
    }

    /// <summary>v1.33.2-hotfix2：把方案同步进 InputMap —— 除了手柄按钮（XboxMap），还要把「改过的动作」
    /// 翻成 larp 的语义项（LarpOverrides）。不然写回 controls.ini 只写键位表那几项，游戏里等于没改。</summary>
    private void SyncSchemeToMap()
    {
        ControlScheme.SyncAllToXboxMap(_schemes, _map);
        _map.LarpOverrides = ControlScheme.BuildLarpOverrides(_schemes, _baseline);
    }

    /// <summary>v1.34.27：打开窗口时的动作键位快照（方案Id#动作名 → 键列表）。保存时只把改过的动作写回 larp。</summary>
    private static Dictionary<string, string> Snapshot(IEnumerable<ControlScheme> schemes)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in schemes)
            foreach (var a in s.All)
                d[s.Id + "#" + a.Name] = string.Join("\u0001", a.Keys);
        return d;
    }

    /// <summary>v1.20.0：把待写入的改动落进当前层的键位文件；失败会弹框说明（不再只在提示条上闪一下）。</summary>
    private void SavePending(bool silent)
    {
        var layer = InputMap.LayerLabel(InputMap.LayerOf(_host.Config));
        if (_pending == 0)
        {
            _hint = "当前层 " + layer + " 没有待写入的键位改动";
            _host.SetStatus(_hint);
            Invalidate();
            return;
        }
        SyncSchemeToMap();
        ControlScheme.SaveAll(_schemes);
        _map.Save();
        var (ok, msg) = _map.ExportXboxToLayer(_host.Config);
        if (ok)
        {
            int n = _pending;
            _pending = 0;
            _baseline = Snapshot(_schemes);
            RefreshSaveButton();
            _hint = (n > 0 ? "已保存 " + n + " 项改键到 " + layer + " · " + msg : "已保存到 " + layer + " · " + msg) + OneSlotNote() + LayerNote();
            _host.SetStatus(_hint);
            Logger.Write(LeiMeng.Core.I18n.T("✓ 按键保存 · ") + _hint);
        }
        else
        {
            _hint = "保存失败：" + msg + " · 改动还在，再点一次「保存」";
            _host.SetStatus(_hint);
            Logger.Write(LeiMeng.Core.I18n.T("× 按键保存失败 · ") + msg);
            if (!silent) MessageBox.Show(this, msg, LeiMeng.Core.I18n.T("保存失败"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        Invalidate();
    }

    /// <summary>v1.20.0：点关闭 / 点窗口别处离开时，没保存的改键自动补写一次 —— 之前这里会丢改动。</summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (_pending > 0) SavePending(true);
        base.OnFormClosing(e);
    }

    /// <summary>v1.17.0：双击清空 —— 只清当前选中动作的键位（不会被动清掉别的动作）。</summary>
    private void ClearSelection()
    {
        var act = Selected();
        if (act == null && _selPad.Length == 0) return;
        if (act != null)
        {
            act.Keys.Clear();
            if (act.Slot.Length > 0) { foreach (var s in _schemes) s.ApplySlotKeys(act.Slot, new List<string>()); }
            else if (act.Xbox.Length > 0) foreach (var s in _schemes) s.ApplyPadKeys(act.Xbox, new List<string>());
            MarkOwner(act);
        }
        else _map.XboxMap[ControlScheme.KeyOfPad(_selPad)] = "未绑定";
        AutoSave("已清空 " + (act != null ? (act.Xbox.Length > 0 ? act.Xbox + " · " : "") + act.Name : _selPad));
    }

    /// <summary>v1.33.2-hotfix：记下这个按钮「最后被改的是哪条动作」—— 层文件一个按钮只有一个键位槽，
    /// 写回时按它取键（否则载具方案里改的「加速」永远被徒步方案的「开枪」顶掉，写回等于没改）。</summary>
    private void MarkOwner(SchemeAction act)
    {
        if (act == null || act.Xbox.Length == 0 || _cur == null) return;
        var pk = ControlScheme.KeyOfPad(act.Xbox);
        if (pk.Length == 0) return;
        _map.PadOwner[pk] = _cur.Id + "#" + act.Name;
    }

    /// <summary>v1.33.2-hotfix：一个按钮在方案里挂着多条键不同的动作时，层文件只能写一条 —— 提示里说清楚。</summary>
    private string OneSlotNote()
    {
        if (_cur == null) return "";
        var pads = _cur.All
            .Where(a => a.Xbox.Length > 0 && a.Keys.Count > 0)
            .GroupBy(a => a.Xbox, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Select(a => a.Keys[0]).Distinct(StringComparer.OrdinalIgnoreCase).Count() > 1)
            .Select(g => g.Key)
            .ToList();
        return pads.Count == 0 ? ""
            : " · " + string.Join(" / ", pads) + LeiMeng.Core.I18n.T(" 在层文件里只有一个键位槽，已按你最后改的那条写");
    }

    /// <summary>v1.33.2-hotfix：larp 层的 controls.ini 只认语义键，载具加速这类没有独立项 —— 提前说清楚，
    /// 免得用户以为「写回了却没生效」。</summary>
    private string LayerNote()
    {
        if (InputMap.LayerOf(_host.Config) != "larp") return "";
        return LeiMeng.Core.I18n.T(" · larp 层只认 controls.ini 的语义键（跳跃 / 交互 / 蹲下 / 瞄准）；飞行油门是独立项 flight_throttle_up / flight_throttle_down；撬锁是「按住鼠标中键 + 移动鼠标」转锁芯（不灵就换鼠标侧键1，两条都绑了；灵敏度已调细）；投掷（G）要先在武器轮里选一次手雷（武器轮已挂到鼠标侧键：按住侧键拨到投掷物、松手即装备）—— larp 没有组合键宏，装好之后连扔就只按 G");
    }

    /// <summary>录入一个键：追加到选中动作（最多 4 个），立刻自动保存。</summary>
    private void AddKey(string name)
    {
        var act = Selected();
        if (act != null)
        {
            if (act.Keys.Contains(name)) { _hint = name + " 已经在这个动作里了"; Invalidate(); return; }
            if (act.Keys.Count >= 4) { _hint = "一个动作最多 4 个键 · 双击该行清空后重录"; Invalidate(); return; }
            act.Keys.Add(name);
            // v1.29.0：有 Slot 的动作（RT 的开枪 / 加速 / 蹬车 / 拉右伞绳）只改本 Slot，不再连坐同按钮的其他动作
            if (act.Slot.Length > 0) { foreach (var s in _schemes) s.ApplySlotKeys(act.Slot, act.Keys); }
            else if (act.Xbox.Length > 0) foreach (var s in _schemes) s.ApplyPadKeys(act.Xbox, act.Keys);
            MarkOwner(act);
            AutoSave("已加入 " + name + " → " + (act.Xbox.Length > 0 ? act.Xbox + " · " : "") + act.Name);
        }
        else if (_selPad.Length > 0)
        {
            // v1.33.2：RT 这类一个按钮管两件事（开枪 / 加速），点按钮会先弹菜单挑行；
            // 还没挑就按键时只给提示，不再默默改第一条 —— 否则「加速」永远录不进自己的键。
            var owners = _cur.All.Where(a => string.Equals(a.Xbox, _selPad, StringComparison.OrdinalIgnoreCase)).ToList();
            if (owners.Count > 1)
            {
                _hint = _selPad + " 管着 " + string.Join(" / ", owners.Select(a => a.Name))
                    + " —— 先在弹出的小菜单里挑一条（或点右边那一行），再按键录入";
                Invalidate();
                return;
            }
            _map.XboxMap[ControlScheme.KeyOfPad(_selPad)] = name;
            foreach (var s in _schemes) s.ApplyPadKeys(_selPad, new List<string> { name });
            _hint = "已把 " + _selPad + " 设为 " + name;
            AutoSave("已把 " + _selPad + " 设为 " + name);
        }
        else
        {
            _hint = "先点手柄上的按钮，或点左边 / 右边的动作行，再按键盘上的键";
            Invalidate();
        }
    }

    // ---------------- 滚轮 / 侧键（v1.18.1） ----------------

    /// <summary>v1.18.1：滚轮向前 / 向后也能录成键位。WinForms 默认把滚轮交给滚动控件，
    /// 这里在选中动作时直接吃掉：向上 = 滚轮上，向下 = 滚轮下。</summary>
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (HasSelection)
        {
            AddKey(e.Delta > 0 ? "滚轮上" : "滚轮下");
            return;
        }
        base.OnMouseWheel(e);
    }

    private const int WM_XBUTTONDOWN = 0x020B;

    /// <summary>v1.18.1：鼠标侧键（前进 / 后退）—— WinForms 的 MouseDown 收不到 XButton，得从消息层拿。</summary>
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_XBUTTONDOWN && HasSelection)
        {
            int btn = (int)(((long)m.WParam >> 16) & 0xFFFF);
            AddKey(btn == 1 ? "鼠标侧键1" : "鼠标侧键2");
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    private static string? KeyName(Keys k)
    {
        var code = k & Keys.KeyCode;
        switch (code)
        {
            case Keys.LShiftKey or Keys.ShiftKey: return "LShift";
            case Keys.LControlKey or Keys.ControlKey: return "LCtrl";
            case Keys.LMenu or Keys.Menu: return "LAlt";
            case Keys.Space: return "Space";
            case Keys.Tab: return "Tab";
            case Keys.Enter: return "Enter";
            case Keys.Escape: return "Esc";
            case Keys.Back: return "Backspace";
            case Keys.Up: return "↑";
            case Keys.Down: return "↓";
            case Keys.Left: return "←";
            case Keys.Right: return "→";
            case Keys.Home: return "Home";
            case Keys.End: return "End";
            case Keys.PageUp: return "PgUp";
            case Keys.PageDown: return "PgDn";
        }
        if (code >= Keys.F1 && code <= Keys.F12) return "F" + (code - Keys.F1 + 1);
        if (code >= Keys.D0 && code <= Keys.D9) return ((int)(code - Keys.D0)).ToString();
        if (code >= Keys.NumPad0 && code <= Keys.NumPad9) return ((int)(code - Keys.NumPad0)).ToString();
        if (code >= Keys.A && code <= Keys.Z) return ((char)('A' + (code - Keys.A))).ToString();
        return null;
    }

    private static string ShortPad(string pad) => pad switch
    {
        "DpadUp" => "↑",
        "DpadDown" => "↓",
        "DpadLeft" => "←",
        "DpadRight" => "→",
        _ => pad,
    };

    // ---------------- 几何 ----------------

    private RectangleF PadBody() => new((Width - 300) / 2f - 6, 152, 300, 260);

    /// <summary>手柄上 16 个按钮的命中框（跟 DrawPad 用同一套坐标，点哪儿都能选中）。</summary>
    private List<(string Pad, RectangleF Rect)> PadRects(RectangleF b)
    {
        var list = new List<(string, RectangleF)>();
        float s = b.Width / 300f;
        float top = b.Y + 26 * s;
        float x = b.X;
        list.Add(("LT", new RectangleF(x + 38 * s, top - 26 * s, 62 * s, 15 * s)));
        list.Add(("RT", new RectangleF(x + 200 * s, top - 26 * s, 62 * s, 15 * s)));
        list.Add(("LB", new RectangleF(x + 38 * s, top - 8 * s, 62 * s, 16 * s)));
        list.Add(("RB", new RectangleF(x + 200 * s, top - 8 * s, 62 * s, 16 * s)));
        list.Add(("View", new RectangleF(x + 112 * s, top + 34 * s, 16 * s, 16 * s)));
        list.Add(("Menu", new RectangleF(x + 172 * s, top + 34 * s, 16 * s, 16 * s)));
        list.Add(("LS", new RectangleF(x + 56 * s, top + 56 * s, 44 * s, 44 * s)));
        list.Add(("DpadUp", new RectangleF(x + 63 * s, top + 104 * s, 18 * s, 18 * s)));
        list.Add(("DpadLeft", new RectangleF(x + 45 * s, top + 122 * s, 18 * s, 18 * s)));
        list.Add(("DpadRight", new RectangleF(x + 81 * s, top + 122 * s, 18 * s, 18 * s)));
        list.Add(("DpadDown", new RectangleF(x + 63 * s, top + 140 * s, 18 * s, 18 * s)));
        list.Add(("Y", new RectangleF(x + 218 * s, top + 54 * s, 28 * s, 28 * s)));
        list.Add(("X", new RectangleF(x + 190 * s, top + 82 * s, 28 * s, 28 * s)));
        list.Add(("B", new RectangleF(x + 246 * s, top + 82 * s, 28 * s, 28 * s)));
        list.Add(("A", new RectangleF(x + 218 * s, top + 110 * s, 28 * s, 28 * s)));
        list.Add(("RS", new RectangleF(x + 148 * s, top + 108 * s, 44 * s, 44 * s)));
        return list;
    }

    // ---------------- 绘制 ----------------

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Quality(g);
        using (var br = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Math.Max(1, Height)),
                   Color.FromArgb(255, 18, 11, 32), Theme.Bg, 70f))
            g.FillRectangle(br, ClientRectangle);
        Theme.StrokeRound(g, new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), 16, Theme.Line);

        Theme.DrawText(g, "按键设置", Theme.Font(19f, true), Theme.Text, new RectangleF(24, 18, 400, 40));
        Theme.DrawText(g, "Xbox 按钮 ↔ 键鼠多键位 · 照 GTA6 控制方案复刻 · 选中后直接按键即录入 · 改完点「保存」写入当前层（关窗口自动保存）",
            Theme.Font(8.6f), Theme.Dim, new RectangleF(24, 58, Width - 48, 22));
        Theme.DrawText(g, _hint.Length > 0 ? _hint : "点手柄上的按钮或动作行选中，然后直接按键盘上的键 · 双击动作行清空",
            Theme.Font(8.4f), HasSelection ? Theme.Ok : Theme.Mute, new RectangleF(24, 80, Width - 48, 20));

        // ── 方案列表
        Theme.DrawText(g, "控制方案", Theme.Font(10f, true), Theme.Text, new RectangleF(20, 116, 180, 22));
        for (int i = 0; i < _schemes.Count; i++)
        {
            var r = new RectangleF(20, 146 + i * 38, 188, 32);
            bool on = i == _schemeIdx;
            if (on) Theme.FillRound(g, r, 9, Theme.PanelAlt);
            Theme.DrawText(g, _schemes[i].Name, Theme.Font(9.4f, on), on ? Theme.Text : Theme.Dim,
                new RectangleF(r.X + 12, r.Y, r.Width - 40, r.Height));
            using var dot = new SolidBrush(on ? Theme.Accent2 : Theme.Line);
            g.FillEllipse(dot, r.Right - 22, r.Y + 11, 10, 10);
        }

        // ── 手柄
        var body = PadBody();
        Theme.DrawText(g, _cur.Name, Theme.Font(11f, true), Theme.Text,
            new RectangleF(body.X, 118, body.Width, 26), StringAlignment.Center);
        DrawPad(g, body);

        // ── 左右动作表
        DrawActions(g, _cur.Left, 0, new RectangleF(218, 146, 232, 320));
        DrawActions(g, _cur.Right, 1, new RectangleF(772, 146, 232, 320));

        // ── 手柄按钮一览
        var padCard = new RectangleF(1016, 146, 208, 330);
        Theme.FillRound(g, padCard, 12, Theme.Panel);
        Theme.StrokeRound(g, padCard, 12, Theme.LineSoft);
        Theme.DrawText(g, _layerTag.Length > 0 ? "手柄按钮 · " + _layerTag + " 当前键" : "手柄按钮 · 当前键", Theme.Font(8.2f, true), Theme.Dim, new RectangleF(padCard.X + 12, padCard.Y + 8, 190, 18));
        var pads = ControlScheme.PadKeyMap(_map, _cur);
        int pi = 0;
        foreach (var pair in ControlScheme.PadPairs)
        {
            float y = padCard.Y + 32 + pi * 18;
            bool on = pair.Pad == _selPad;
            if (on) Theme.FillRound(g, new RectangleF(padCard.X + 6, y - 1, padCard.Width - 12, 17), 5, Theme.PanelAlt);
            Theme.DrawText(g, ShortPad(pair.Pad), Theme.Mono(6.9f), on ? Theme.Accent3 : Theme.Mute,
                new RectangleF(padCard.X + 10, y, 44, 16));
            // v1.29.0：一个按钮可能管多个动作（RT = 开枪 / 加速），这里全列出来
            var acts = _cur.All.Where(a => a.Xbox == pair.Pad).ToList();
            var vodkaAct = _layerTag.Equals("vodka", StringComparison.OrdinalIgnoreCase) || _layerTag.Equals("Vodka", StringComparison.OrdinalIgnoreCase)
                ? VodkaPadActions(pair.Pad) : "";
            Theme.DrawText(g, vodkaAct.Length > 0 ? vodkaAct : (acts.Count == 0 ? "—" : string.Join(" / ", acts.Select(a => a.Name))), Theme.Font(7.0f),
                acts.Count == 0 ? Theme.Mute : Theme.Dim, new RectangleF(padCard.X + 54, y, 80, 16));
            // v1.28.10：这一列显示「当前兼容层里的实际键」（larp → controls.ini，其余层 → 手柄表）；
            // 层里没有这个按钮才回退到本地方案
            string keyText;
            Color keyColor;
            if (_layerPadKeys.TryGetValue(pair.Pad, out var lv) && lv.Length > 0)
            {
                keyText = lv;
                keyColor = Theme.Accent3;
            }
            else if (acts.Count > 0)
            {
                keyText = string.Join(" · ", acts.Select(a => a.Keys.Count > 0 ? string.Join(" ", a.Keys) : "未绑定"));
                keyColor = keyText.Contains("未绑定") ? Theme.Mute : Theme.Ok;
            }
            else
            {
                keyText = pads.TryGetValue(pair.Pad, out var kt) ? kt : "未绑定";
                keyColor = keyText == "未绑定" ? Theme.Mute : Theme.Ok;
            }
            Theme.DrawText(g, keyText, Theme.Mono(6.9f), keyColor,
                new RectangleF(padCard.X + 136, y, padCard.Width - 144, 16), StringAlignment.Far);
            pi++;
        }

        DrawEditor(g);
        base.OnPaint(e);
    }

    private void DrawActions(Graphics g, List<SchemeAction> list, int side, RectangleF area)
    {
        for (int i = 0; i < list.Count; i++)
        {
            var a = list[i];
            // v1.33.7-hotfix3：徒步方案左列多到 11 行，行高 34 时最后一行会被下面的编辑卡盖住，压到 28。
            var r = new RectangleF(area.X, area.Y + i * 28, area.Width, 26);
            bool on = _selSide == side && _selRow == i;
            Theme.FillRound(g, r, 8, on ? Theme.PanelAlt : Color.FromArgb(90, Theme.Panel));
            Theme.DrawText(g, a.Name, Theme.Font(8.2f, on), on ? Theme.Text : Theme.Dim,
                new RectangleF(r.X + 8, r.Y, r.Width - 96, r.Height));
            var keys = a.Keys.Count > 0 ? string.Join(" ", a.Keys) : "未绑定";
            var box = new RectangleF(r.Right - 90, r.Y + 6, 82, 18);
            Theme.FillRound(g, box, 5, Color.FromArgb(120, Theme.Bg));
            Theme.DrawText(g, keys, Theme.Mono(7.4f), a.Keys.Count > 0 ? Theme.Accent3 : Theme.Mute,
                new RectangleF(box.X, box.Y, box.Width, box.Height), StringAlignment.Center);
        }
    }

    private void DrawEditor(Graphics g)
    {
        var card = new RectangleF(20, 486, Width - 40, 108);
        Theme.FillRound(g, card, 12, Theme.Panel);
        Theme.StrokeRound(g, card, 12, Theme.LineSoft);

        var act = Selected();
        int padOwners = _selPad.Length > 0 ? _cur.All.Count(a => a.Xbox == _selPad) : 0;
        string title = act != null
            ? (act.Xbox.Length > 0 ? act.Xbox + " · " : "") + act.Name
            : (_selPad.Length > 0
                ? (padOwners > 1 ? _selPad + " · 还没挑动作" : _selPad + " · 这个按钮没有动作")
                : "未选中");
        Theme.DrawText(g, title, Theme.Font(10.5f, true), Theme.Text, new RectangleF(card.X + 16, card.Y + 10, card.Width - 32, 24));

        var keys = KeysOfSelection();
        _chipHits.Clear();
        float x = card.X + 16, y = card.Y + 44;
        if (keys.Count == 0)
        {
            string help = act != null
                ? "还没绑键 · 直接按键盘上的键就录进来（鼠标左键单击 / 右键 / 中键 / 滚轮上下 / 侧键也能录）"
                : padOwners > 1
                    ? "这个按钮管着 " + padOwners + " 个动作 —— 在弹出的小菜单里挑一条，或者直接点右边那一行"
                    : "点手柄按钮或动作行先选中一个动作";
            Theme.DrawText(g, help, Theme.Font(8.2f), Theme.Mute, new RectangleF(x, y + 4, card.Width - 32, 20));
        }
        else
        {
            foreach (var k in keys)
            {
                float w = g.MeasureString(k, Theme.Mono(8.6f)).Width + 22;
                if (x + w > card.Right - 16) break;
                var chip = new RectangleF(x, y, w, 26);
                Theme.FillRound(g, chip, 7, Theme.PanelAlt);
                Theme.StrokeRound(g, chip, 7, Theme.Line);
                Theme.DrawText(g, k, Theme.Mono(8.6f), Theme.Accent3, chip, StringAlignment.Center);
                _chipHits.Add(chip);
                x += w + 8;
            }
        }
        Theme.DrawText(g, "直接按键录入 · 最多 4 个键 · 鼠标左键单击也录、右键 / 中键 / 滚轮上下 / 侧键也能录 · 双击清空这一个动作 · 改完点右下角「保存」（关窗口自动保存）",
            Theme.Font(7.6f), Theme.Mute, new RectangleF(card.X + 16, card.Bottom - 26, card.Width - 32, 18));
    }

    private void DrawPad(Graphics g, RectangleF b)
    {
        float s = b.Width / 300f;
        float top = b.Y + 26 * s;
        var body = new RectangleF(b.X + 2 * s, top, 296 * s, 170 * s);

        // 一只胶囊形的手柄主体：单一路径描边 + 填充，不再是「圆角矩形 + 两个椭圆握把」拼出来的接缝
        Theme.FillRound(g, body, 80 * s, PadFill);
        Theme.StrokeRound(g, body, 80 * s, PadLine, 3f);

        foreach (var (pad, rect) in PadRects(b))
        {
            bool on = pad == _selPad;
            bool round = pad is "A" or "B" or "X" or "Y" or "LS" or "RS" or "View" or "Menu"
                         or "DpadUp" or "DpadDown" or "DpadLeft" or "DpadRight";
            if (round)
            {
                Color face = pad switch
                {
                    "A" => Color.FromArgb(74, 222, 128),
                    "B" => Color.FromArgb(248, 113, 113),
                    "X" => Color.FromArgb(96, 165, 250),
                    "Y" => Color.FromArgb(250, 204, 21),
                    "View" or "Menu" => Color.FromArgb(150, 138, 170),
                    "DpadUp" or "DpadDown" or "DpadLeft" or "DpadRight" => Color.FromArgb(96, 84, 120),
                    _ => Color.FromArgb(58, 46, 74),
                };
                using var br = new SolidBrush(on ? Theme.Accent : face);
                g.FillEllipse(br, rect);
            }
            else
            {
                Theme.FillRound(g, rect, 7 * s, on ? Theme.Accent : Color.FromArgb(118, 106, 140));
                Theme.DrawText(g, pad, Theme.Mono(7.4f), Theme.Text, rect, StringAlignment.Center);
            }
            if (pad is "A" or "B" or "X" or "Y")
                Theme.DrawText(g, pad, Theme.Font(9.5f, true), Color.FromArgb(18, 10, 26), rect, StringAlignment.Center);
            if (pad is "LS" or "RS")
                Theme.DrawText(g, pad, Theme.Mono(6.8f), Color.FromArgb(210, 240, 236, 250), rect, StringAlignment.Center);
            if (on)
            {
                using var pen = new Pen(Theme.Accent3, 2f);
                if (round) g.DrawEllipse(pen, rect.X - 4, rect.Y - 4, rect.Width + 8, rect.Height + 8);
                else g.DrawRectangle(pen, rect.X - 4, rect.Y - 4, rect.Width + 8, rect.Height + 8);
            }
        }

        float cx = b.X + 150 * s, cy = top + 42 * s;
        using (var br = new SolidBrush(Color.FromArgb(70, 210, 200, 225)))
            g.FillEllipse(br, cx - 13 * s, cy - 13 * s, 26 * s, 26 * s);
        Theme.DrawText(g, "✕", Theme.Font(10f, true), Color.FromArgb(240, 34, 24, 48),
            new RectangleF(cx - 13 * s, cy - 13 * s, 26 * s, 26 * s), StringAlignment.Center);
    }

    // ---------------- 交互 ----------------

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left) return;
        if (e.Y < 110) return;
        var p = e.Location;

        for (int i = 0; i < _schemes.Count; i++)
        {
            var r = new RectangleF(20, 146 + i * 38, 188, 32);
            if (r.Contains(p)) { PickScheme(i); return; }
        }
        foreach (var (pad, rect) in PadRects(PadBody()))
        {
            if (!rect.Contains(p)) continue;
            // v1.17.2：再点一次已经选中的手柄按钮 = 录「鼠标左键」（第一次点只是选中）
            if (pad == _selPad) { RecordLeftClick(); return; }
            var owners = _cur.All.Where(a => string.Equals(a.Xbox, pad, StringComparison.OrdinalIgnoreCase)).ToList();
            if (owners.Count > 1)
            {
                // v1.33.2：这个按钮在本方案里管着多件事（RT = 开枪 / 加速）—— 先让用户挑改哪一行，
                // 不再默默选中第一条，否则「加速」那一行永远录不进自己的键。
                _selPad = pad;
                _selSide = -1;
                _selRow = -1;
                _hint = pad + " 在这套方案里管着 " + string.Join(" / ", owners.Select(a => a.Name))
                    + " —— 挑一条再录键，两条各改各的";
                Invalidate();
                PickPadOwner(pad, owners);
                return;
            }
            _selPad = pad;
            _selSide = -1;
            _selRow = -1;
            var act = _cur.All.FirstOrDefault(a => a.Xbox == pad);
            if (act != null)
            {
                _selSide = _cur.Right.Contains(act) ? 1 : 0;
                _selRow = (_selSide == 1 ? _cur.Right : _cur.Left).IndexOf(act);
            }
            _hint = act != null
                ? "已选中 " + pad + " · " + act.Name + " · 直接按键录入；再点一下这个按钮就录鼠标左键；双击清空"
                : pad + " 在这套方案里没有动作，可直接给它绑键";
            Invalidate();
            return;
        }
        // v1.17.2：第一次点选中，再点同一个动作行 = 录「鼠标左键」（用户就是卡在这里）
        for (int i = 0; i < _cur.Left.Count; i++)
            if (new RectangleF(218, 146 + i * 28, 232, 26).Contains(p))
            {
                if (_selSide == 0 && _selRow == i) RecordLeftClick(); else PickRow(0, i);
                return;
            }
        for (int i = 0; i < _cur.Right.Count; i++)
            if (new RectangleF(772, 146 + i * 28, 232, 26).Contains(p))
            {
                if (_selSide == 1 && _selRow == i) RecordLeftClick(); else PickRow(1, i);
                return;
            }
        // v1.17.1：选好动作之后，只要不是点在「选择」上的左键，都算录「鼠标左键」
        RecordLeftClick();
    }

    /// <summary>v1.17.1：左键单击录入「鼠标左键」—— 单击 = 录键，双击 = 清空（双击由 OnMouseDoubleClick 接）。</summary>
    private void RecordLeftClick()
    {
        if (!HasSelection)
        {
            _hint = "先在动作行或手柄按钮上选一个动作，再点一下左键就录进来";
            Invalidate();
            return;
        }
        AddKey("鼠标左键");
    }

    /// <summary>v1.17.0：双击清空 —— 动作行 / 手柄按钮 / 键位块 / 编辑卡 都算「按键设置区」。</summary>
    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.Button != MouseButtons.Left || !HasSelection) return;
        var p = e.Location;
        if (p.Y < 110) return;
        for (int i = 0; i < _schemes.Count; i++)
            if (new RectangleF(20, 146 + i * 38, 188, 32).Contains(p)) return;   // 方案列表不参与清空
        var inLeft = false;
        for (int i = 0; i < _cur.Left.Count; i++)
            if (new RectangleF(218, 146 + i * 28, 232, 26).Contains(p)) { inLeft = true; break; }
        var inRight = false;
        for (int i = 0; i < _cur.Right.Count; i++)
            if (new RectangleF(772, 146 + i * 28, 232, 26).Contains(p)) { inRight = true; break; }
        bool inPad = PadRects(PadBody()).Any(x => x.Rect.Contains(p));
        bool inEditor = new RectangleF(20, 486, Width - 40, 108).Contains(p);
        if (!inLeft && !inRight && !inPad && !inEditor) return;
        ClearSelection();
    }

    /// <summary>v1.17.1：鼠标右键 / 中键按下即录；左键单击录「鼠标左键」、双击清空这一个动作。
    /// v1.18.1：滚轮上下走 OnMouseWheel、侧键走 WndProc 的 WM_XBUTTONDOWN。</summary>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Y < 110)
        {
            if (e.Button == MouseButtons.Left)
            {
                ReleaseCapture();
                SendMessage(Handle, 0xA1, 0x2, 0);
            }
            return;
        }
        // v1.17.1：左键在 OnMouseClick 里录（见 RecordLeftClick），这里只管右键 / 中键
        if (e.Button == MouseButtons.Right) { AddKey("鼠标右键"); return; }
        if (e.Button == MouseButtons.Middle) { AddKey("鼠标中键"); return; }
    }

    private void PickScheme(int i)
    {
        _schemeIdx = i;
        _cur = _schemes[i];
        _selSide = -1;
        _selRow = -1;
        _selPad = "";
        _hint = "已切到「" + _cur.Name + "」· " + (_cur.Left.Count + _cur.Right.Count) + " 个动作";
        Invalidate();
    }

    /// <summary>v1.33.2：一个手柄按钮在本方案里管着多个动作（RT = 开枪 / 加速、Y = 离开载具 / 脱离降落伞）时，
    /// 点它先弹一层小菜单挑「改哪一条」，选定后把那一条设为当前行 —— 开枪键与加速键从此各改各的。</summary>
    private void PickPadOwner(string pad, List<SchemeAction> owners)
    {
        var menu = new ContextMenuStrip
        {
            Font = Theme.Font(9.5f),
            BackColor = Theme.PanelAlt,
            ForeColor = Theme.Text,
            ShowImageMargin = false,
            Renderer = new ToolStripProfessionalRenderer(new DarkMenu()),
        };
        foreach (var act in owners)
        {
            var target = act;
            var keyText = target.Keys.Count > 0 ? string.Join(" / ", target.Keys) : "未绑定";
            var item = new ToolStripMenuItem(pad + " · " + target.Name + " · " + keyText) { ForeColor = Theme.Text };
            item.Click += (_, _) =>
            {
                int side = _cur.Right.Contains(target) ? 1 : 0;
                PickRow(side, (side == 1 ? _cur.Right : _cur.Left).IndexOf(target));
                _selPad = pad;
                _hint += " · 已挑「" + target.Name + "」，直接按键录入";
                Invalidate();
            };
            menu.Items.Add(item);
        }
        menu.Show(Cursor.Position);
    }

    private void PickRow(int side, int row)
    {
        _selSide = side;
        _selRow = row;
        var act = side == 0 ? _cur.Left[row] : _cur.Right[row];
        _selPad = act.Xbox;
        var others = act.Xbox.Length > 0
            ? _cur.All.Where(a => a != act && string.Equals(a.Xbox, act.Xbox, StringComparison.OrdinalIgnoreCase))
                  .Select(a => a.Name).ToList()
            : new List<string>();
        _hint = "已选中 " + (act.Xbox.Length > 0 ? act.Xbox + " · " : "") + act.Name
            + (act.Xbox.Length > 0 ? "" : " · 键盘直连动作（游戏里没有手柄按钮，改键只存本地、写不进游戏）")
            + (act.Slot.Length > 0 ? " · 这一行独立设置，改它不会动同按钮的其他动作" : "")
            + (others.Count > 0 ? " · 这个按钮还管着 " + string.Join(" / ", others) + "，点按钮可切换要改哪一条" : "")
            + " · 直接按键录入；再点一下这里或编辑区就录鼠标左键；双击清空";
        Invalidate();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape)
        {
            DialogResult = DialogResult.Cancel;
            Close();
            return true;
        }
        var name = KeyName(keyData);
        if (name == null) return base.ProcessCmdKey(ref msg, keyData);
        AddKey(name);
        return true;
    }

    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
}
