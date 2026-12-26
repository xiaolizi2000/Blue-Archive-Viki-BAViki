using System.Drawing;
using BATrans.Core;

namespace BATrans.App;

/// <summary>右下角详情面板：显示一条词条的全部字段，并可一键复制。</summary>
internal sealed class TermDetailPanel : CardPanel
{
    private readonly Label _title = new();
    private readonly Label _meta = new();
    private readonly TextBox _zh = Field(11F, Color.FromArgb(23, 32, 48));
    private readonly TextBox _zhAlt = Field(10F, Color.FromArgb(112, 124, 143));
    private readonly TextBox _en = Field(10.5F, Color.FromArgb(30, 86, 190));
    private readonly TextBox _ja = Field(10.5F, Color.FromArgb(140, 68, 166));
    private readonly TextBox _ko = Field(10.5F, Color.FromArgb(16, 124, 108));
    private readonly TextBox _full = Field(9.5F, Color.FromArgb(60, 72, 92));
    private readonly TextBox _note = Field(9F, Color.FromArgb(90, 102, 120));
    private readonly Button _copyAll = new FlatButton("复制四语", true);
    private readonly Button _copyZh = new GhostButton("复制中文");
    private readonly Button _copyRow = new GhostButton("复制整行");

    private TermEntry? _current;
    private readonly TableLayoutPanel? _grid;

    public TermDetailPanel()
    {
        Radius = 12;
        Padding = new Padding(20, 16, 18, 14);

        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 11,
            BackColor = Color.Transparent
        };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 8));
        for (int i = 0; i < 5; i++) grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));   // 8 全名（无全名时收成 0）
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // 9 备注
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));   // 10 按钮
        _grid = grid;

        _title.Dock = DockStyle.Fill;
        _title.Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold);
        _title.ForeColor = Color.FromArgb(23, 32, 48);
        _title.TextAlign = ContentAlignment.MiddleLeft;
        _title.AutoEllipsis = true;

        _meta.Dock = DockStyle.Fill;
        _meta.Font = Theme.UiSmall;
        _meta.ForeColor = Color.FromArgb(128, 140, 158);
        _meta.TextAlign = ContentAlignment.MiddleLeft;
        _meta.AutoEllipsis = true;

        grid.Controls.Add(_title, 0, 0);
        grid.SetColumnSpan(_title, 2);
        grid.Controls.Add(_meta, 0, 1);
        grid.SetColumnSpan(_meta, 2);

        AddRow(grid, 3, "中文", _zh);
        AddRow(grid, 4, "其他中文", _zhAlt);
        AddRow(grid, 5, "English", _en);
        AddRow(grid, 6, "日本語", _ja);
        AddRow(grid, 7, "한국어", _ko);
        AddRow(grid, 8, "全名", _full);

        _note.Multiline = true;
        _note.ScrollBars = ScrollBars.Vertical;
        _note.Dock = DockStyle.Fill;
        var noteHost = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 3, 0, 3) };
        noteHost.Controls.Add(_note);
        var noteLabel = MakeLabel("备注");
        noteLabel.Padding = new Padding(0, 5, 8, 0);
        grid.Controls.Add(noteLabel, 0, 9);
        grid.Controls.Add(noteHost, 1, 9);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 0),
            BackColor = Color.Transparent
        };
        buttons.Controls.Add(_copyAll);
        buttons.Controls.Add(_copyZh);
        buttons.Controls.Add(_copyRow);
        grid.Controls.Add(buttons, 0, 10);
        grid.SetColumnSpan(buttons, 2);

        Controls.Add(grid);

        _copyAll.Click += (_, _) => Copy(_current is null ? "" : ExportService.ToTsv(_current));
        _copyZh.Click += (_, _) => Copy(_current is null ? "" : _current.ZhDisplay);
        _copyRow.Click += (_, _) => Copy(_current is null ? "" : ToMarkdownRow(_current));

        ShowEntry(null);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var brush = new SolidBrush(Theme.Accent);
        e.Graphics.FillRectangle(brush, 14, 18, 4, 20);
    }

    private static TextBox Field(float size, Color color) => new()
    {
        BorderStyle = BorderStyle.None,
        BackColor = Color.White,
        ForeColor = color,
        Font = new Font("Microsoft YaHei UI", size, FontStyle.Regular),
        ReadOnly = true,
        TabStop = false,
        Dock = DockStyle.Fill,
        TextAlign = HorizontalAlignment.Left
    };

    private static Label MakeLabel(string text)
    {
        var l = new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            Font = Theme.UiSmall,
            ForeColor = Color.FromArgb(128, 140, 158),
            TextAlign = ContentAlignment.MiddleRight,
            Padding = new Padding(0, 0, 10, 0)
        };
        return l;
    }

    private static void AddRow(TableLayoutPanel grid, int row, string name, TextBox box)
    {
        grid.Controls.Add(MakeLabel(name), 0, row);
        var host = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 4, 0, 4) };
        host.Controls.Add(box);
        grid.Controls.Add(host, 1, row);
    }

    public TermEntry? Current => _current;

    public void ShowEntry(TermEntry? entry)
    {
        _current = entry;
        _title.Text = entry is null ? "未选择词条" : entry.Zh;
        _meta.Text = entry is null
            ? "在上方列表中选择一条词条，即可查看中 / 英 / 日 / 韩四语对照。"
            : $"{entry.Location}　·　{entry.Source}　·　{entry.Id}" +
              (string.IsNullOrWhiteSpace(entry.Meta) ? "" : "　·　" + entry.Meta);
        _zh.Text = entry?.Zh ?? "";
        _zhAlt.Text = entry?.ZhAlt ?? "";
        _en.Text = entry?.En ?? "";
        _ja.Text = entry?.Ja ?? "";
        _ko.Text = entry?.Ko ?? "";
        _full.Text = entry?.FullDisplay ?? "";
        _note.Text = entry?.Note ?? "";

        // 非角色词条没有全名，把这一行收起来，给备注留空间
        bool hasFull = entry is not null && entry.HasFull;
        if (_grid is not null && _grid.RowCount > 8)
        {
            _grid.RowStyles[8].Height = hasFull ? 24 : 0;
            foreach (Control c in _grid.Controls)
                if (_grid.GetRow(c) == 8) c.Visible = hasFull;
        }
        _copyAll.Enabled = entry is not null;
        _copyZh.Enabled = entry is not null;
        _copyRow.Enabled = entry is not null;
    }

    private static string ToMarkdownRow(TermEntry e) =>
        $"| {e.Zh} | {e.ZhAlt} | {e.En} | {e.Ja} | {e.Ko} | {e.Note} |";

    private static void Copy(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        try
        {
            Clipboard.SetText(text);
        }
        catch
        {
            // 剪贴板被其他程序占用时忽略
        }
    }
}
