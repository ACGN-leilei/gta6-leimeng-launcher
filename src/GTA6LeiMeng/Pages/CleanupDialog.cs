using System.Drawing.Drawing2D;
using LeiMeng.Controls;
using LeiMeng.Core;

namespace LeiMeng.Pages;

/// <summary>v1.34.6（用户 m37756）：「清理」按钮弹的窗。
/// 列出 updates 目录里下载器留下的东西（已下载的版本包 / 备份的旧启动器 / 替换留下的旧文件与脚本），
/// 勾选后删除。只碰启动器自己的目录，不碰游戏、各层与存档。</summary>
public sealed class CleanupDialog : Form
{
    private readonly CleanList _list;
    private readonly Panel _scroll;
    private readonly UiButton _all, _none, _del, _close;
    private List<Cleanup.Item> _items = Cleanup.Scan();
    private string _state = "";

    public CleanupDialog()
    {
        FormBorderStyle = FormBorderStyle.None;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterParent;
        Size = new Size(940, 700);
        BackColor = Theme.Bg;
        DoubleBuffered = true;
        KeyPreview = true;

        _scroll = new Panel { AutoScroll = true, BackColor = Theme.Panel };
        _list = new CleanList { Items = _items };
        _list.Changed += (_, _) => Invalidate();
        _scroll.Controls.Add(_list);
        Controls.Add(_scroll);

        _all = new UiButton { Text = "全选", Style = UiButton.Kind.Ghost, Height = 42, MinWidth = 96 };
        _all.Click += (_, _) => { _list.CheckAll(true); Invalidate(); };
        _none = new UiButton { Text = "清空勾选", Style = UiButton.Kind.Ghost, Height = 42, MinWidth = 110 };
        _none.Click += (_, _) => { _list.CheckAll(false); Invalidate(); };
        _del = new UiButton { Text = "删除选中", Style = UiButton.Kind.Danger, Height = 42, MinWidth = 130 };
        _del.Click += (_, _) => DeleteChecked();
        _close = new UiButton { Text = "关闭", Style = UiButton.Kind.Primary, Height = 42, MinWidth = 110 };
        _close.Click += (_, _) => Close();
        Controls.Add(_all);
        Controls.Add(_none);
        Controls.Add(_del);
        Controls.Add(_close);

        Load += (_, _) => Relayout();
        Resize += (_, _) => Relayout();

        void Relayout()
        {
            _scroll.SetBounds(24, 84, Width - 48, Height - 84 - 74);
            _list.Width = Math.Max(200, _scroll.ClientSize.Width - 2);
            _list.Build();
            _list.Invalidate();
            int by = Height - 62;
            _close.SetBounds(Width - 24 - 110, by, 110, 42);
            _del.SetBounds(_close.Left - 10 - 130, by, 130, 42);
            _none.SetBounds(_del.Left - 10 - 110, by, 110, 42);
            _all.SetBounds(_none.Left - 10 - 96, by, 96, 42);
        }
    }

    private void DeleteChecked()
    {
        var picked = _list.Picked();
        if (picked.Count == 0)
        {
            _state = I18n.T("还没勾任何一项");
            Invalidate();
            return;
        }
        long bytes = picked.Sum(i => i.Bytes);
        var ok = Host_Confirm(I18n.F("要删掉这 {0} 项吗？合计 {1}。\n\n删掉的是勾选的下载包、旧备份和构建/实验残留；兼容层、修改器、着色器/管线缓存和存档不在清单里。", picked.Count, Cleanup.Human(bytes)));
        if (!ok) return;

        var (count, freed, failed) = Cleanup.Delete(picked);
        _items = Cleanup.Scan();
        _list.Items = _items;
        _list.CheckAll(false);
        _list.Build();
        _list.Invalidate();
        _state = failed > 0
            ? I18n.F("删掉 {0} 项，释放 {1} · {2} 项没删掉（文件正被占用，关掉游戏/启动器再试）", count, Cleanup.Human(freed), failed)
            : I18n.F("删掉 {0} 项，释放 {1}", count, Cleanup.Human(freed));
        Invalidate();
    }

    private bool Host_Confirm(string message)
    {
        return MessageBox.Show(this, message, I18n.T("清理垃圾文件"),
            MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) == DialogResult.OK;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        Theme.Quality(g);
        Theme.DrawText(g, I18n.T("清理垃圾文件 · 瘦身"), Theme.Font(15f, true), Theme.Text, new RectangleF(24, 18, Width - 48, 30));

        long total = _items.Sum(i => i.Bytes);
        var sub = _items.Count == 0
            ? I18n.T("干净：没有可清理的垃圾文件")
            : I18n.F("可清理 {0} 项 · 合计 {1} · 勾选后点「删除选中」（兼容层/修改器/着色器/管线/存档不在清单里）", _items.Count, Cleanup.Human(total));
        if (_state.Length > 0) sub = _state;
        Theme.DrawText(g, sub, Theme.Font(8.6f), _state.Length > 0 ? Theme.Accent3 : Theme.Dim,
            new RectangleF(24, 50, Width - 48, 20));
    }

    /// <summary>勾选列表：一行一项，点整行切换。</summary>
    private sealed class CleanList : Control
    {
        public List<Cleanup.Item> Items = new();
        private readonly HashSet<string> _checked = new(StringComparer.OrdinalIgnoreCase);
        public event EventHandler? Changed;

        private const int RowH = 64;

        public CleanList()
        {
            DoubleBuffered = true;
            BackColor = Theme.Panel;
        }

        public void Build()
        {
            Height = Math.Max(Items.Count * RowH + 20, 200);
        }

        public void CheckAll(bool on)
        {
            _checked.Clear();
            if (on) foreach (var it in Items) _checked.Add(it.Path);
            Invalidate();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public List<Cleanup.Item> Picked() => Items.Where(i => _checked.Contains(i.Path)).ToList();

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int index = (e.Y - 10) / RowH;
            if (index < 0 || index >= Items.Count) return;
            var p = Items[index].Path;
            if (!_checked.Add(p)) _checked.Remove(p);
            Invalidate();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            Theme.Quality(g);
            using var bg = new SolidBrush(Theme.Panel);
            g.FillRectangle(bg, ClientRectangle);

            for (int i = 0; i < Items.Count; i++)
            {
                var it = Items[i];
                int y = 10 + i * RowH;
                bool on = _checked.Contains(it.Path);
                var box = new RectangleF(24, y + 20, 18, 18);
                if (on)
                {
                    Theme.FillRound(g, box, 5f, Theme.Accent);
                    using var pen = new Pen(Color.White, 2f);
                    g.DrawLines(pen, new[]
                    {
                        new PointF(box.Left + 4, box.Top + 9),
                        new PointF(box.Left + 7.5f, box.Top + 13),
                        new PointF(box.Left + 14, box.Top + 5)
                    });
                }
                else
                {
                    Theme.StrokeRound(g, box, 5f, Theme.Line, 1.4f);
                }

                Theme.DrawText(g, it.Name, Theme.Font(9.4f, true), on ? Theme.Text : Theme.Dim,
                    new RectangleF(54, y + 8, Width - 120, 22));
                var line2 = it.Group + " · " + it.SizeText + " · " + it.TimeText + (it.Files > 1 ? I18n.F(" · {0} 个文件", it.Files) : "");
                Theme.DrawText(g, line2, Theme.Font(8.6f), Theme.Dim, new RectangleF(54, y + 28, Width - 120, 20));
                Theme.DrawText(g, it.Path, Theme.Font(8f), Theme.Mute, new RectangleF(54, y + 46, Width - 120, 18));
            }
        }
    }
}
