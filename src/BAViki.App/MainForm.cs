using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using BAViki.Core;

namespace BAViki.App;

public sealed class MainForm : Form
{
    private sealed class AllMarker
    {
        public static readonly AllMarker Instance = new();
    }

    private sealed record SubRef(CategoryBlock Block, SubCategory Sub);

    private TermDatabase _db;
    private readonly BufferedTreeView _tree = new();
    private readonly BufferedListView _list = new();
    private readonly SearchBox _search = new();
    private readonly CheckBox _official = new();
    private readonly TermDetailPanel _detail = new();
    private readonly Label _hint = new();
    private readonly Label _statusLeft = new();
    private readonly Label _statusRight = new();
    private readonly System.Windows.Forms.Timer _debounce = new() { Interval = 150 };

    private CategoryBlock? _block;
    private SubCategory? _sub;
    private List<TermEntry> _view = new();
    private List<string> _tokens = new();
    private bool _populating;
    private SplitContainer _contentSplit = null!;
    private SplitContainer _rightSplit = null!;

    public MainForm(TermDatabase db)
    {
        _db = db;
        Text = "Blue Archive Viki (BAViki) · 蔚蓝档案四语术语对照";
        var work = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1440, 900);
        ClientSize = new Size(Math.Min(1280, Math.Max(1000, work.Width - 80)),
                              Math.Min(840, Math.Max(640, work.Height - 60)));
        MinimumSize = new Size(1000, 640);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg;
        Font = Theme.Ui;
        KeyPreview = true;
        DoubleBuffered = true;

        BuildUi();
        BuildTree();
        RefreshList();
    }

    // ───────────────────────── 界面骨架 ─────────────────────────

    private void BuildUi()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 5,
            BackColor = Theme.Bg,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

        root.Controls.Add(BuildMenu(), 0, 0);
        root.Controls.Add(BuildHeader(), 0, 1);
        root.Controls.Add(BuildToolbar(), 0, 2);
        root.Controls.Add(BuildContent(), 0, 3);
        root.Controls.Add(BuildStatus(), 0, 4);

        Controls.Add(root);

        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            RefreshList();
        };
    }

    private MenuStrip BuildMenu()
    {
        var menu = new MenuStrip
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.HeaderTop,
            ForeColor = Color.White,
            Font = Theme.Ui,
            Padding = new Padding(12, 2, 0, 2),
            Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors()) { RoundedEdges = false }
        };

        var file = TopMenu(menu, "文件");
        file.DropDownItems.Add(Item("打开 BAViki 资料库…", Keys.F2, OpenWiki));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(Item("重新加载数据", Keys.F5, Reload));
        file.DropDownItems.Add(Item("打开数据文件夹", Keys.None, OpenDataFolder));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(Item("导出 CSV…（全部词条）", Keys.None, () => Export(true)));
        file.DropDownItems.Add(Item("导出 Markdown…（全部词条）", Keys.None, () => Export(false)));
        file.DropDownItems.Add(new ToolStripSeparator());
        file.DropDownItems.Add(Item("退出", Keys.None, Close));

        var view = TopMenu(menu, "视图");
        var onlyOfficial = new ToolStripMenuItem("只看官方译名") { CheckOnClick = true, ForeColor = Theme.Ink };
        onlyOfficial.CheckedChanged += (_, _) =>
        {
            _official.Checked = onlyOfficial.Checked;
            RefreshList();
        };
        view.DropDownItems.Add(onlyOfficial);
        view.DropDownItems.Add(new ToolStripSeparator());
        view.DropDownItems.Add(Item("展开全部分类", Keys.None, () => _tree.ExpandAll()));
        view.DropDownItems.Add(Item("折叠全部分类", Keys.None, () =>
        {
            _tree.CollapseAll();
            if (_tree.Nodes.Count > 0) _tree.Nodes[0].Expand();
        }));

        var help = TopMenu(menu, "帮助");
        help.DropDownItems.Add(Item("数据来源与校订说明", Keys.None, ShowSources));
        help.DropDownItems.Add(Item("关于 Blue Archive Viki", Keys.None, ShowAbout));

        MainMenuStrip = menu;
        return menu;
    }

    private static ToolStripMenuItem TopMenu(MenuStrip menu, string text)
    {
        var item = new ToolStripMenuItem(text) { ForeColor = Color.White, Padding = new Padding(8, 0, 8, 0) };
        menu.Items.Add(item);
        return item;
    }

    private static ToolStripMenuItem Item(string text, Keys shortcut, Action action)
    {
        var item = new ToolStripMenuItem(text) { ForeColor = Theme.Ink };
        if (shortcut != Keys.None) item.ShortcutKeys = shortcut;
        item.Click += (_, _) => action();
        return item;
    }

    private sealed class DarkMenuColors : ProfessionalColorTable
    {
        public override Color MenuStripGradientBegin => Theme.HeaderTop;
        public override Color MenuStripGradientEnd => Theme.HeaderTop;
        public override Color MenuItemSelected => Color.FromArgb(40, 62, 96);
        public override Color MenuItemSelectedGradientBegin => Color.FromArgb(40, 62, 96);
        public override Color MenuItemSelectedGradientEnd => Color.FromArgb(40, 62, 96);
        public override Color MenuItemPressedGradientBegin => Color.FromArgb(40, 62, 96);
        public override Color MenuItemPressedGradientEnd => Color.FromArgb(40, 62, 96);
        public override Color MenuItemBorder => Color.FromArgb(40, 62, 96);
        public override Color MenuBorder => Theme.Divider;
        public override Color ToolStripDropDownBackground => Theme.Surface;
        public override Color ImageMarginGradientBegin => Theme.Surface;
        public override Color ImageMarginGradientMiddle => Theme.Surface;
        public override Color ImageMarginGradientEnd => Theme.Surface;
        public override Color SeparatorDark => Theme.Divider;
        public override Color SeparatorLight => Theme.Divider;
    }

    private Panel BuildHeader()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.HeaderTop };
        panel.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var lg = new LinearGradientBrush(panel.ClientRectangle, Theme.HeaderTop, Theme.HeaderBottom, LinearGradientMode.Horizontal))
                g.FillRectangle(lg, panel.ClientRectangle);

            using (var glow = new SolidBrush(Color.FromArgb(26, 90, 160, 255)))
                g.FillEllipse(glow, panel.Width - 240, -60, 220, 220);

            TextRenderer.DrawText(g, "BAViki", Theme.Brand, new Point(24, 16), Color.White);
            TextRenderer.DrawText(g, "蔚蓝档案 · 中 / 英 / 日 / 韩 四语术语对照", Theme.Ui,
                new Point(140, 24), Color.FromArgb(168, 195, 232));

            const string right = "官方译名 ＋ 社区译名 ｜ 9 大块 · 分块索引";
            TextRenderer.DrawText(g, right, Theme.UiSmall,
                new Rectangle(panel.Width - 420, 26, 396, 22), Color.FromArgb(140, 170, 214),
                TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

            using var accent = new SolidBrush(Theme.Accent);
            g.FillRectangle(accent, 0, panel.Height - 3, panel.Width, 3);
        };
        return panel;
    }

    private Panel BuildToolbar()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(20, 11, 20, 9) };

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            BackColor = Color.Transparent
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 470));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 190));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        _search.Dock = DockStyle.Fill;
        _search.Margin = new Padding(0, 0, 12, 0);
        _search.Inner.TextChanged += (_, _) =>
        {
            _debounce.Stop();
            _debounce.Start();
        };
        _search.Inner.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                _debounce.Stop();
                RefreshList();
            }
        };

        _official.Text = "只看官方译名";
        _official.Dock = DockStyle.Fill;
        _official.FlatStyle = FlatStyle.Flat;
        _official.Font = Theme.Ui;
        _official.ForeColor = Theme.InkSoft;
        _official.TextAlign = ContentAlignment.MiddleLeft;
        _official.CheckAlign = ContentAlignment.MiddleLeft;
        _official.BackColor = Color.Transparent;
        _official.CheckedChanged += (_, _) => RefreshList();

        _hint.Dock = DockStyle.Fill;
        _hint.Font = Theme.UiSmall;
        _hint.ForeColor = Theme.InkSoft;
        _hint.TextAlign = ContentAlignment.MiddleRight;

        grid.Controls.Add(_search, 0, 0);
        grid.Controls.Add(_official, 1, 0);
        grid.Controls.Add(_hint, 2, 0);
        panel.Controls.Add(grid);
        return panel;
    }

    private Control BuildContent()
    {
        _contentSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterWidth = 10,
            BackColor = Theme.Bg,
            FixedPanel = FixedPanel.Panel1
        };
        _contentSplit.Panel1.Padding = new Padding(20, 0, 0, 8);
        _contentSplit.Panel2.Padding = new Padding(0, 0, 20, 8);

        _contentSplit.Panel1.Controls.Add(BuildTreeCard());
        _contentSplit.Panel2.Controls.Add(BuildRightArea());
        return _contentSplit;
    }

    private Control BuildTreeCard()
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(6, 8, 6, 6) };

        var title = new Label
        {
            Text = "分类索引",
            Dock = DockStyle.Top,
            Height = 30,
            Font = Theme.UiBold,
            ForeColor = Theme.Ink,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 0, 0)
        };

        _tree.Dock = DockStyle.Fill;
        _tree.BorderStyle = BorderStyle.None;
        _tree.BackColor = Theme.Surface;
        _tree.Font = Theme.Ui;
        _tree.ItemHeight = 28;
        _tree.Indent = 16;
        _tree.ShowLines = false;
        _tree.ShowPlusMinus = false;
        _tree.ShowRootLines = false;
        _tree.FullRowSelect = true;
        _tree.HideSelection = false;
        _tree.DrawMode = TreeViewDrawMode.OwnerDrawText;
        _tree.DrawNode += Tree_DrawNode;
        _tree.AfterSelect += Tree_AfterSelect;

        card.Controls.Add(_tree);
        card.Controls.Add(title);
        return card;
    }

    private Control BuildRightArea()
    {
        _rightSplit = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Horizontal,
            SplitterWidth = 10,
            BackColor = Theme.Bg,
            FixedPanel = FixedPanel.Panel2
        };

        _rightSplit.Panel1.Controls.Add(BuildListCard());
        _detail.Dock = DockStyle.Fill;
        _rightSplit.Panel2.Controls.Add(_detail);
        return _rightSplit;
    }

    private Control BuildListCard()
    {
        var card = new CardPanel { Dock = DockStyle.Fill, Padding = new Padding(6, 8, 6, 6) };

        var header = new Panel { Dock = DockStyle.Top, Height = 30, BackColor = Color.Transparent };
        var title = new Label
        {
            Text = "词条对照",
            Dock = DockStyle.Left,
            Width = 120,
            Font = Theme.UiBold,
            ForeColor = Theme.Ink,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 0, 0)
        };
        var tip = new Label
        {
            Text = "双击复制四语（Tab 分隔）",
            Dock = DockStyle.Right,
            Width = 210,
            Font = Theme.UiSmall,
            ForeColor = Color.FromArgb(160, 170, 186),
            TextAlign = ContentAlignment.MiddleRight,
            Padding = new Padding(0, 0, 10, 0)
        };
        header.Controls.Add(title);
        header.Controls.Add(tip);

        _list.Dock = DockStyle.Fill;
        _list.View = View.Details;
        _list.FullRowSelect = true;
        _list.MultiSelect = false;
        _list.HideSelection = false;
        _list.BorderStyle = BorderStyle.None;
        _list.BackColor = Theme.Surface;
        _list.Font = Theme.Ui;
        _list.OwnerDraw = true;
        _list.HeaderStyle = ColumnHeaderStyle.Nonclickable;
        _list.ShowItemToolTips = true;
        _list.Columns.Add("中文", 172);
        _list.Columns.Add("其他中文译名", 212);
        _list.Columns.Add("English", 142);
        _list.Columns.Add("日本語", 118);
        _list.Columns.Add("한국어", 104);
        _list.Columns.Add("备注", 240);
        _list.Resize += (_, _) => FitColumns();
        _list.DrawColumnHeader += List_DrawColumnHeader;
        _list.DrawItem += List_DrawItem;
        _list.DrawSubItem += List_DrawSubItem;
        _list.SelectedIndexChanged += (_, _) =>
        {
            if (_populating) return;
            _detail.ShowEntry(_list.SelectedItems.Count > 0 ? _list.SelectedItems[0].Tag as TermEntry : null);
        };
        _list.MouseDoubleClick += (_, _) => CopyCurrent();
        _list.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                CopyCurrent();
            }
        };

        card.Controls.Add(_list);
        card.Controls.Add(header);
        return card;
    }

    private Control BuildStatus()
    {
        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(22, 0, 22, 0) };
        _statusLeft.Dock = DockStyle.Left;
        _statusLeft.Width = 520;
        _statusLeft.Font = Theme.UiSmall;
        _statusLeft.ForeColor = Color.FromArgb(140, 150, 166);
        _statusLeft.TextAlign = ContentAlignment.MiddleLeft;

        _statusRight.Dock = DockStyle.Right;
        _statusRight.Width = 420;
        _statusRight.Font = Theme.UiSmall;
        _statusRight.ForeColor = Color.FromArgb(140, 150, 166);
        _statusRight.TextAlign = ContentAlignment.MiddleRight;

        panel.Controls.Add(_statusLeft);
        panel.Controls.Add(_statusRight);
        return panel;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        TrySetSplitter(_contentSplit, 272, 180, 320);
        TrySetSplitter(_rightSplit, _rightSplit.Height - 340, 140, 230);
        FitColumns();

        if (_tree.Nodes.Count > 0 && _tree.SelectedNode is null)
            _tree.SelectedNode = _tree.Nodes[0];
    }

    /// <summary>安全设置分栏：先清空最小尺寸限制，设好距离后再回填，避免布局期抛异常。</summary>
    private static void TrySetSplitter(SplitContainer? split, int distance, int min1, int min2)
    {
        if (split is null || split.IsDisposed) return;
        try
        {
            int total = split.Orientation == Orientation.Vertical ? split.Width : split.Height;
            if (total < 120) return;

            split.Panel1MinSize = 0;
            split.Panel2MinSize = 0;

            int max = total - split.SplitterWidth - 20;
            int d = Math.Clamp(distance, 20, Math.Max(20, max));
            split.SplitterDistance = d;

            split.Panel1MinSize = Math.Min(min1, d);
            split.Panel2MinSize = Math.Min(min2, Math.Max(0, total - d - split.SplitterWidth));
        }
        catch (Exception)
        {
            // 极端尺寸下保持默认分栏
        }
    }

    // ───────────────────────── 分类树 ─────────────────────────

    private void BuildTree()
    {
        _tree.BeginUpdate();
        _tree.Nodes.Clear();

        var root = new TreeNode("全部词条") { Tag = AllMarker.Instance };
        foreach (var block in _db.Blocks)
        {
            var node = new TreeNode($"{block.Order:D2}　{block.Zh}") { Tag = block };
            foreach (var sub in block.Subs)
                node.Nodes.Add(new TreeNode(sub.Zh) { Tag = new SubRef(block, sub) });
            root.Nodes.Add(node);
        }

        _tree.Nodes.Add(root);
        root.Expand();
        if (root.Nodes.Count > 0) root.Nodes[0].Expand();
        _tree.EndUpdate();
    }

    private void Tree_DrawNode(object? sender, DrawTreeNodeEventArgs e)
    {
        if (e.Node is null) return;
        var g = e.Graphics;
        var node = e.Node;
        var bounds = e.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        bool selected = (e.State & TreeNodeStates.Selected) != 0;
        int width = _tree.ClientSize.Width;

        using (var bg = new SolidBrush(selected ? Theme.SelectBg : Theme.Surface))
            g.FillRectangle(bg, new Rectangle(0, bounds.Y, width, bounds.Height));

        if (selected)
        {
            using var bar = new SolidBrush(Theme.Accent);
            g.FillRectangle(bar, 0, bounds.Y + 4, 3, bounds.Height - 8);
        }

        int x = bounds.X;
        int cy = bounds.Y + bounds.Height / 2;
        int count;
        bool isBlock = node.Tag is CategoryBlock;

        string text;
        Font font;
        Color color;

        switch (node.Tag)
        {
            case AllMarker:
                text = node.Text;
                font = Theme.UiBold;
                color = selected ? Theme.Accent : Theme.Ink;
                count = _db.Count;
                break;
            case CategoryBlock block:
                // 折叠箭头
                using (var pen = new Pen(selected ? Theme.Accent : Theme.InkSoft, 1.5f))
                {
                    if (node.IsExpanded)
                    {
                        g.DrawLines(pen, new[] { new Point(x + 2, cy - 2), new Point(x + 6, cy + 2), new Point(x + 10, cy - 2) });
                    }
                    else
                    {
                        g.DrawLines(pen, new[] { new Point(x + 4, cy - 4), new Point(x + 8, cy), new Point(x + 4, cy + 4) });
                    }
                }
                text = $"{block.Order:D2}　{block.Zh}";
                font = Theme.UiBold;
                color = selected ? Theme.Accent : Theme.Ink;
                count = block.Entries.Count;
                break;
            case SubRef subRef:
                text = subRef.Sub.Zh;
                font = Theme.Ui;
                color = selected ? Theme.Accent : Color.FromArgb(78, 92, 112);
                count = _db.CountOf(subRef.Block, subRef.Sub);
                break;
            default:
                text = node.Text;
                font = Theme.Ui;
                color = Theme.Ink;
                count = 0;
                break;
        }

        int textX = x + 16;
        int countWidth = 46;
        int textWidth = Math.Max(10, width - textX - countWidth - 6);
        TextRenderer.DrawText(g, text, font,
            new Rectangle(textX, bounds.Y, textWidth, bounds.Height), color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        TextRenderer.DrawText(g, count.ToString(), Theme.UiSmall,
            new Rectangle(width - countWidth - 6, bounds.Y, countWidth, bounds.Height),
            selected ? Theme.Accent : Color.FromArgb(158, 169, 186),
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter);

        if (isBlock) e.DrawDefault = false;
        e.DrawDefault = false;
    }

    private void Tree_AfterSelect(object? sender, TreeViewEventArgs e)
    {
        switch (e.Node?.Tag)
        {
            case AllMarker:
                _block = null;
                _sub = null;
                break;
            case CategoryBlock block:
                _block = block;
                _sub = null;
                if (!e.Node.IsExpanded) e.Node.Expand();
                break;
            case SubRef subRef:
                _block = subRef.Block;
                _sub = subRef.Sub;
                break;
            default:
                _block = null;
                _sub = null;
                break;
        }
        RefreshList();
    }

    // ───────────────────────── 列表 ─────────────────────────

    private void RefreshList()
    {
        IEnumerable<TermEntry> scope = _db.Entries;
        if (_block is not null) scope = _block.Entries;
        if (_block is not null && _sub is not null)
            scope = _block.Entries.Where(x => string.Equals(x.Sub, _sub.Id, StringComparison.OrdinalIgnoreCase));

        var scopeList = scope.ToList();
        _tokens = TermSearch.Tokenize(_search.Text);
        _view = TermSearch.Query(scopeList, _search.Text, _official.Checked).ToList();

        _populating = true;
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var entry in _view)
        {
            var item = new ListViewItem(new[]
            {
                entry.Zh, entry.ZhAlt ?? "", entry.En, entry.Ja, entry.Ko, entry.Note ?? ""
            })
            {
                Tag = entry,
                ToolTipText = string.IsNullOrWhiteSpace(entry.Note) ? entry.Zh : entry.Note
            };
            _list.Items.Add(item);
        }
        _list.EndUpdate();
        _populating = false;

        _detail.ShowEntry(null);
        if (_list.Items.Count > 0)
        {
            _list.Items[0].Selected = true;
            _list.EnsureVisible(0);
        }

        bool filtering = _search.Text.Trim().Length > 0 || _official.Checked;
        if (filtering)
            _hint.Text = $"命中 {_view.Count} / {scopeList.Count} 条";
        else if (_block is null)
            _hint.Text = $"共 {scopeList.Count} 条";
        else
            _hint.Text = $"本类 {scopeList.Count} 条　·　全部 {_db.Count} 条";

        _statusLeft.Text = $"分类：{_block?.Zh ?? "全部"}　{( _sub is null ? "" : "/ " + _sub.Zh)}".TrimEnd();
        _statusRight.Text = $"共 {_db.Blocks.Count} 大块 · {_db.Blocks.Sum(b => b.Subs.Count)} 小块 · {_db.Count} 条术语";
        _list.Invalidate();
    }

    private void List_DrawColumnHeader(object? sender, DrawListViewColumnHeaderEventArgs e)
    {
        using (var bg = new SolidBrush(Color.FromArgb(246, 248, 252)))
            e.Graphics.FillRectangle(bg, e.Bounds);
        TextRenderer.DrawText(e.Graphics, e.Header?.Text ?? "", Theme.ColumnFont,
            new Rectangle(e.Bounds.X + 10, e.Bounds.Y, e.Bounds.Width - 12, e.Bounds.Height),
            Color.FromArgb(110, 122, 142),
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        using var pen = new Pen(Theme.Divider);
        e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
    }

    private void List_DrawItem(object? sender, DrawListViewItemEventArgs e)
    {
        // 行背景与选中条都在 DrawSubItem 里逐格画：若在这里整行填色，
        // 悬停/滚动等局部重绘时会把已画好的子列文字盖掉（只剩第一列）。
        e.DrawDefault = false;
    }

    private void List_DrawSubItem(object? sender, DrawListViewSubItemEventArgs e)
    {
        if (e.Item is null) return;

        // 先铺本格底色（最后一列延伸到右边，避免留白）
        bool alt = e.ItemIndex % 2 == 1;
        var back = e.Item.Selected ? Theme.SelectBg : (alt ? Theme.RowAlt : Theme.Surface);
        int cellWidth = e.ColumnIndex == _list.Columns.Count - 1
            ? Math.Max(e.Bounds.Width, _list.ClientSize.Width - e.Bounds.X)
            : e.Bounds.Width;
        using (var bg = new SolidBrush(back))
            e.Graphics.FillRectangle(bg, new Rectangle(e.Bounds.X, e.Bounds.Y, cellWidth, e.Bounds.Height));

        if (e.Item.Selected && e.ColumnIndex == 0)
        {
            using var bar = new SolidBrush(Theme.Accent);
            e.Graphics.FillRectangle(bar, 0, e.Bounds.Y + 3, 3, e.Bounds.Height - 6);
        }

        var entry = e.Item.Tag as TermEntry;
        Color color = e.ColumnIndex switch
        {
            0 => Color.FromArgb(23, 32, 48),
            1 => Color.FromArgb(150, 160, 176),
            2 => Color.FromArgb(38, 96, 200),
            3 => Color.FromArgb(142, 72, 168),
            4 => Color.FromArgb(18, 126, 110),
            _ => Color.FromArgb(120, 132, 150)
        };

        var font = e.ColumnIndex == 0 ? Theme.UiBold : Theme.Ui;
        var text = e.SubItem?.Text ?? "";
        var rect = new Rectangle(e.Bounds.X + 10, e.Bounds.Y, Math.Max(10, e.Bounds.Width - 14), e.Bounds.Height);

        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
        if (_tokens.Count > 0 && entry is not null && TermSearch.Hit(text, _tokens))
        {
            using var hl = new SolidBrush(Theme.Mark);
            e.Graphics.FillRectangle(hl, new Rectangle(rect.X - 2, e.Bounds.Y + 3, Math.Min(rect.Width, 120), e.Bounds.Height - 6));
        }
        TextRenderer.DrawText(e.Graphics, text, font, rect, color, flags);
    }

    /// <summary>选中指定 id 的词条（供 --shot 与跳转用）。</summary>
    public void SelectTerm(string id)
    {
        Trace($"SelectTerm {id}");
        var entry = _db.Blocks.SelectMany(b => b.Entries)
            .FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));
        if (entry is null) return;

        var node = FindSubNode(_tree.Nodes, entry.Sub);
        if (node is not null)
        {
            node.EnsureVisible();
            _tree.SelectedNode = node;
        }

        RefreshList();
        int idx = _view.IndexOf(entry);
        if (idx < 0 || idx >= _list.Items.Count) return;
        _list.Items[idx].Selected = true;
        _list.Items[idx].Focused = true;
        _list.EnsureVisible(idx);
        _detail.ShowEntry(entry);
    }

    private static void Trace(string msg)
    {
        // 仅调试用：设置 BAVIKI_TRACE=1 时才写日志
        if (Environment.GetEnvironmentVariable("BAVIKI_TRACE") != "1") return;
        try
        {
            File.AppendAllText(Path.Combine(Path.GetTempPath(), "baviki-trace.log"), msg + Environment.NewLine);
        }
        catch
        {
            // 调试输出失败不影响功能
        }
    }

    private static TreeNode? FindSubNode(TreeNodeCollection nodes, string subId)
    {
        foreach (TreeNode n in nodes)
        {
            if (n.Tag is SubRef subRef && string.Equals(subRef.Sub.Id, subId, StringComparison.OrdinalIgnoreCase))
                return n;
            var hit = FindSubNode(n.Nodes, subId);
            if (hit is not null) return hit;
        }
        return null;
    }

    /// <summary>把窗口当前内容画成 PNG（供 --shot 用）。</summary>
    public void SaveShot(string path)
    {
        using var bmp = new Bitmap(ClientSize.Width, ClientSize.Height);
        DrawToBitmap(bmp, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    private void FitColumns()
    {
        if (_list.Columns.Count < 6) return;
        int other = _list.Columns[0].Width + _list.Columns[1].Width + _list.Columns[2].Width
                    + _list.Columns[3].Width + _list.Columns[4].Width;
        int rest = _list.ClientSize.Width - other - 6;
        _list.Columns[5].Width = Math.Max(150, rest);
    }

    private void CopyCurrent()
    {
        if (_list.SelectedItems.Count == 0) return;
        if (_list.SelectedItems[0].Tag is not TermEntry entry) return;
        try
        {
            Clipboard.SetText(ExportService.ToTsv(entry));
            _statusLeft.Text = $"已复制：{entry.Zh} / {entry.En} / {entry.Ja} / {entry.Ko}";
        }
        catch
        {
            _statusLeft.Text = "复制失败：剪贴板被其他程序占用";
        }
    }

    // ───────────────────────── 菜单动作 ─────────────────────────

    private void Reload()
    {
        try
        {
            var db = TermDatabase.Load(_db.SourceDirectory);
            _db = db;
            _block = null;
            _sub = null;
            BuildTree();
            RefreshList();
            _statusLeft.Text = $"已重新加载：{db.Count} 条术语";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "重新加载失败：\n\n" + ex.Message, "BAViki", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OpenDataFolder()
    {
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_db.SourceDirectory}\"") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "BAViki", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void Export(bool csv)
    {
        using var dialog = new SaveFileDialog
        {
            Filter = csv ? "CSV 文件|*.csv" : "Markdown 文件|*.md",
            FileName = csv ? "BAViki-四语术语表.csv" : "BAViki-四语术语表.md",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var path = csv
                ? ExportService.ExportCsv(_db, dialog.FileName)
                : ExportService.ExportMarkdown(_db, dialog.FileName);
            _statusLeft.Text = "已导出：" + path;
            MessageBox.Show(this, $"已导出 {_db.Count} 条术语到：\n{path}", "BAViki",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "导出失败：\n\n" + ex.Message, "BAViki", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShowSources()
    {
        const string text =
            "数据构成\n" +
            "· 中文列优先采用简中服（国服）官方译名；国际服（繁中）译名、民间译名与玩家黑话放在“其他中文译名”列。\n" +
            "· 英文、日文、韩文优先采用各服官方文本；官方未公布或译名不统一的条目，标注为社区译名。\n" +
            "· 每条词条都带“来源”字段（官方 / 官方·简中 / 官方·国际服 / 官方+社区 / 社区），界面上可一键只看官方。\n\n" +
            "参考资料\n" +
            "· Nexon Games 官方作品页（韩文/英文校名）\n" +
            "· 萌娘百科《蔚蓝档案/译名对照表》（日服原文 / 国际服 / 简中服 / 民间）\n" +
            "· 基沃托斯古书馆（角色速查表、官方 help 资料）\n" +
            "· GameKee 碧蓝档案 wiki（译名对比与黑话）\n" +
            "· ブルアカ攻略 Wiki 用语集（日文系统术语）\n\n" +
            "BAViki 资料库（非官方 Wiki，数据源自社区）\n" +
            "· kivo.wiki 数据（经 StuArchive 静态镜像）：529 份学生档案、30 个学园、81 件装备、2043 个道具、1048 首音乐\n" +
            "· blue-archive-api（skyia）：武器、定位、属性、地形适性\n" +
            "· BA-characters-internal-id：学生名册与 Spine 编号\n\n" +
            "说明\n" +
            "游戏文本以官方最新版本为准；本工具是术语与译名的对照索引，不收录剧情正文。\n" +
            "如发现错漏，直接改 data 目录下的 JSON，然后在“文件 → 重新加载数据”即可生效。";
        MessageBox.Show(this, text, "数据来源与校订说明", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void OpenWiki()
    {
        try
        {
            var path = WikiLocator.Resolve();
            if (!File.Exists(path))
            {
                MessageBox.Show(this,
                    "还没有生成资料库数据。\n\n先在命令行执行：\nBAViki.exe --build-viki data-raw\\sources",
                    "BAViki 资料库", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var lib = WikiLibrary.Load(path);
            var wiki = new WikiForm(lib);
            wiki.Show(this);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "打开 BAViki 资料库失败：\n" + ex.Message, "BAViki",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ShowAbout()
    {        MessageBox.Show(this,
            $"Blue Archive Viki（BAViki）1.0\n蔚蓝档案四语术语对照 + BAViki 资料库\n\n" +
            $"大块 {_db.Blocks.Count} · 小块 {_db.Blocks.Sum(b => b.Subs.Count)} · 词条 {_db.Count}\n" +
            $"数据目录：{_db.SourceDirectory}",
            "关于 Blue Archive Viki", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Control | Keys.F:
                _search.Inner.Focus();
                _search.Inner.SelectAll();
                return true;
            case Keys.Escape:
                if (_search.Text.Length > 0)
                {
                    _search.Text = "";
                    RefreshList();
                    return true;
                }
                break;
            case Keys.F5:
                Reload();
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }
}
