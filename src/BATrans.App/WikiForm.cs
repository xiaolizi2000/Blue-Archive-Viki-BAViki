using System.Drawing;
using System.Net.Http;
using System.Text;
using BATrans.Core;

namespace BATrans.App;

/// <summary>资料库窗口：左侧分类、中间条目、右侧档案详情，带头像与全文简介。</summary>
internal sealed class WikiForm : Form
{
    private readonly WikiLibrary _lib;
    private readonly ListView _colList = new();
    private readonly ListView _recList = new();
    private readonly TextBox _search = new();
    private readonly CheckBox _global = new();
    private readonly Label _count = new();
    private readonly Panel _detail = new();
    private Image? _avatarImage;
    private readonly Label _title = new();
    private readonly Label _subtitle = new();
    private readonly FlowLayoutPanel _fields = new();
    private readonly RichTextBox _body = new();
    private readonly Label _source = new();

    private string _colId = "students";
    private string _avatarUrl = "";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };

    /// <summary>各分类条目列表的分组依据字段。</summary>
    private static readonly Dictionary<string, string> GroupFields = new()
    {
        ["students"] = "学校",
        ["items"] = "类型",
        ["musics"] = "专辑",
        ["equipments"] = "类型",
    };

    public WikiForm(WikiLibrary lib)
    {
        _lib = lib;
        Text = "BAViki 资料库 · 蔚蓝档案（非官方 Wiki）";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1280, 860);
        MinimumSize = new Size(980, 640);
        BackColor = Theme.Bg;
        Font = Theme.Ui;
        DoubleBuffered = true;

        Controls.Add(BuildBody());
        Controls.Add(BuildHeader());

        Shown += (_, _) =>
        {
            FillCollections();
            SelectCollection(_colId);
        };
    }

    private Control BuildHeader()
    {
        var head = new Panel { Dock = DockStyle.Top, Height = 96, BackColor = Theme.HeaderBottom };
        head.Paint += (_, e) =>
        {
            using var pen = new Pen(Color.FromArgb(40, 255, 255, 255));
            e.Graphics.DrawLine(pen, 0, head.Height - 1, head.Width, head.Height - 1);
        };

        var title = new Label
        {
            Text = "BAViki 资料库",
            Font = new Font("Segoe UI Semibold", 17F, FontStyle.Bold),
            ForeColor = Color.White,
            AutoSize = true,
            Location = new Point(24, 14)
        };
        var sub = new Label
        {
            Text = "角色档案 · 学园组织 · 装备 · 道具 · 音乐 · 数据源    ｜    来源：kivo.wiki 静态镜像（StuArchive）、社区 JSON / CSV / API",
            Font = Theme.UiSmall,
            ForeColor = Color.FromArgb(186, 206, 232),
            AutoSize = true,
            Location = new Point(26, 48)
        };

        _search.PlaceholderText = "搜索名字 / 学校 / 声优 / 生日 / 说明…";
        _search.Location = new Point(24, 64);
        _search.Size = new Size(420, 26);
        _search.BorderStyle = BorderStyle.FixedSingle;
        _search.BackColor = Color.White;
        _search.Font = Theme.Ui;
        _search.TextChanged += (_, _) => RefreshRecords();

        _global.Text = "全库搜索";
        _global.ForeColor = Color.FromArgb(200, 216, 238);
        _global.AutoSize = true;
        _global.Location = new Point(458, 68);
        _global.CheckedChanged += (_, _) => RefreshRecords();

        _count.Text = "";
        _count.ForeColor = Color.FromArgb(200, 216, 238);
        _count.Font = Theme.UiSmall;
        _count.AutoSize = true;
        _count.Location = new Point(980, 70);

        head.Controls.AddRange(new Control[] { title, sub, _search, _global, _count });
        return head;
    }

    private Control BuildBody()
    {
        var table = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 1,
            Padding = new Padding(14, 14, 14, 12),
            BackColor = Theme.Bg
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 214));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        table.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        table.Controls.Add(Card(BuildCollections(), "分类索引"), 0, 0);
        table.Controls.Add(Card(BuildRecords(), "条目"), 1, 0);
        table.Controls.Add(Card(BuildDetail(), "档案"), 2, 0);
        return table;
    }

    private static Control Card(Control inner, string caption)
    {
        var card = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = Theme.Surface,
            Padding = new Padding(10, 8, 10, 10),
            Margin = new Padding(0, 0, 10, 0)
        };
        var head = new Label
        {
            Text = caption,
            Dock = DockStyle.Top,
            Height = 28,
            Font = Theme.UiBold,
            ForeColor = Theme.Ink,
            TextAlign = ContentAlignment.MiddleLeft
        };
        inner.Dock = DockStyle.Fill;
        card.Controls.Add(inner);
        card.Controls.Add(head);
        return card;
    }

    private Control BuildCollections()
    {
        _colList.View = View.Details;
        _colList.HeaderStyle = ColumnHeaderStyle.None;
        _colList.FullRowSelect = true;
        _colList.MultiSelect = false;
        _colList.HideSelection = false;
        _colList.BorderStyle = BorderStyle.None;
        _colList.Font = Theme.Ui;
        _colList.Columns.Add("分类", 126);
        _colList.Columns.Add("数量", 62, HorizontalAlignment.Right);
        _colList.SelectedIndexChanged += (_, _) =>
        {
            if (_colList.SelectedItems.Count == 0) return;
            if (_colList.SelectedItems[0].Tag is string id && id != _colId)
            {
                _colId = id;
                RefreshRecords();
            }
        };
        return _colList;
    }

    private Control BuildRecords()
    {
        _recList.View = View.Details;
        _recList.FullRowSelect = true;
        _recList.MultiSelect = false;
        _recList.HideSelection = false;
        _recList.BorderStyle = BorderStyle.None;
        _recList.Font = Theme.Ui;
        _recList.ShowItemToolTips = true;
        _recList.Columns.Add("名称（中/日/英）", 282);
        _recList.Columns.Add("摘要", 160);
        _recList.SelectedIndexChanged += (_, _) =>
        {
            var rec = _recList.SelectedItems.Count > 0 ? _recList.SelectedItems[0].Tag as WikiRecord : null;
            ShowRecord(rec);
        };
        _recList.Resize += (_, _) =>
        {
            if (_recList.Columns.Count == 2)
                _recList.Columns[1].Width = Math.Max(100, _recList.ClientSize.Width - _recList.Columns[0].Width - 24);
        };
        return _recList;
    }

    private Control BuildDetail()
    {
        _detail.AutoScroll = true;
        _detail.BackColor = Theme.Surface;

        _detail.Paint += (_, e) =>
        {
            var box = new Rectangle(0, 0, 104, 104);
            using var back = new SolidBrush(Color.FromArgb(238, 243, 250));
            e.Graphics.FillRectangle(back, box);
            if (_avatarImage is not null)
            {
                var ratio = Math.Min(104f / _avatarImage.Width, 104f / _avatarImage.Height);
                var w = (int)(_avatarImage.Width * ratio);
                var h = (int)(_avatarImage.Height * ratio);
                e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawImage(_avatarImage, new Rectangle((104 - w) / 2, (104 - h) / 2, w, h));
            }
        };

        _title.Font = new Font("Microsoft YaHei UI", 14F, FontStyle.Bold);
        _title.ForeColor = Theme.Ink;
        _title.AutoSize = false;
        _title.Location = new Point(0, 4);
        _title.Size = new Size(560, 32);

        _subtitle.Font = Theme.Ui;
        _subtitle.ForeColor = Theme.InkSoft;
        _subtitle.AutoSize = false;
        _subtitle.Location = new Point(0, 36);
        _subtitle.Size = new Size(560, 24);

        _fields.Location = new Point(0, 0);
        _fields.AutoSize = true;
        _fields.FlowDirection = FlowDirection.TopDown;
        _fields.WrapContents = false;

        _body.ReadOnly = true;
        _body.BorderStyle = BorderStyle.None;
        _body.BackColor = Theme.Surface;
        _body.Font = new Font("Microsoft YaHei UI", 9.5F);
        _body.ForeColor = Theme.Ink;
        _body.ScrollBars = RichTextBoxScrollBars.None;

        _source.Font = Theme.UiSmall;
        _source.ForeColor = Color.FromArgb(160, 170, 186);
        _source.AutoSize = false;
        _source.Size = new Size(560, 20);

        _detail.Controls.AddRange(new Control[] { _title, _subtitle, _fields, _body, _source });
        return _detail;
    }

    // ------------------------------------------------------------ 数据填充

    private void FillCollections()
    {
        _colList.BeginUpdate();
        _colList.Items.Clear();
        foreach (var c in _lib.Collections)
        {
            var item = new ListViewItem(c.Zh) { Tag = c.Id };
            item.SubItems.Add(c.Records.Count.ToString());
            if (c.Id == _colId) item.Selected = true;
            _colList.Items.Add(item);
        }
        _colList.EndUpdate();
    }

    public void SelectCollection(string id)
    {
        _colId = id;
        foreach (ListViewItem it in _colList.Items)
            if ((string?)it.Tag == id) { it.Selected = true; it.EnsureVisible(); }
        RefreshRecords();
    }

    public void SelectRecord(string recordId)
    {
        foreach (ListViewItem it in _recList.Items)
        {
            if (it.Tag is WikiRecord r && r.Id == recordId)
            {
                it.Selected = true;
                it.EnsureVisible();
                ShowRecord(r);
                return;
            }
        }
    }

    public void SaveShot(string path)
    {
        if (_avatarImage is null && _avatarUrl.Length > 0)
        {
            var bytes = Cache.GetSync(_avatarUrl);
            if (bytes is not null)
            {
                using var ms = new MemoryStream(bytes);
                using var raw = Image.FromStream(ms);
                _avatarImage = new Bitmap(raw);
                _detail.Refresh();
            }
        }

        using var bmp = new Bitmap(ClientSize.Width, ClientSize.Height);
        DrawToBitmap(bmp, new Rectangle(0, 0, ClientSize.Width, ClientSize.Height));
        bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
    }

    /// <summary>条目名后接日文名与英文名，方便直接对照。</summary>
    private static string DisplayName(WikiRecord r)
    {
        var jp = r.Fields.FirstOrDefault(f => f.Label == "日文名")?.Value ?? "";
        var en = r.Fields.FirstOrDefault(f => f.Label == "英文名")?.Value ?? "";
        if (jp.Length == 0 && en.Length == 0) return r.Title;
        var sb = new StringBuilder(r.Title);
        if (jp.Length > 0) sb.Append("　").Append(jp);
        if (en.Length > 0) sb.Append("  ").Append(en);
        return sb.ToString();
    }

    private void RefreshRecords()
    {
        var q = _search.Text.Trim().ToLowerInvariant();
        var records = new List<WikiRecord>();
        if (q.Length == 0 && !_global.Checked)
        {
            var col = _lib.Get(_colId);
            if (col is not null) records.AddRange(col.Records);
        }
        else
        {
            var pools = _global.Checked || q.Length > 0
                ? _lib.Collections.Where(c => _global.Checked || c.Id == _colId)
                : _lib.Collections.Where(c => c.Id == _colId);
            foreach (var c in pools)
            {
                foreach (var r in c.Records)
                {
                    if (q.Length == 0 || r.Search.Contains(q))
                        records.Add(r);
                }
            }
        }

        // 按分类字段把条目分组（角色按学校、道具按类型、音乐按专辑），全库搜索时不分
        var groupField = !_global.Checked && GroupFields.TryGetValue(_colId, out var gf) ? gf : "";
        var taken = records.Take(4000).ToList();

        _recList.BeginUpdate();
        _recList.Items.Clear();
        _recList.Groups.Clear();
        _recList.ShowGroups = groupField.Length > 0;

        if (groupField.Length == 0)
        {
            foreach (var r in taken)
            {
                var it = new ListViewItem(DisplayName(r)) { Tag = r };
                it.SubItems.Add(r.Subtitle);
                _recList.Items.Add(it);
            }
        }
        else
        {
            string Key(WikiRecord r)
            {
                var v = r.Fields.FirstOrDefault(f => f.Label == groupField)?.Value ?? "";
                return v.Length == 0 ? "其他" : v;
            }

            var order = taken.Select(Key)
                .GroupBy(k => k)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key, StringComparer.CurrentCulture)
                .Select(g => g.Key)
                .ToList();

            var map = new Dictionary<string, ListViewGroup>();
            foreach (var k in order)
            {
                var g = new ListViewGroup($"{k}（{taken.Count(r => Key(r) == k)}）");
                map[k] = g;
                _recList.Groups.Add(g);
            }

            // 分组头已经写了学校/类型，摘要里就不必再重复一遍
            string Sub(WikiRecord r)
            {
                var k = Key(r);
                var s = r.Subtitle;
                if (s.StartsWith(k, StringComparison.Ordinal))
                    s = s.Substring(k.Length).TrimStart(' ', '·', '，', ',', '、', '／', '/');
                return s.Length == 0 ? k : s;
            }

            foreach (var r in taken)
            {
                var it = new ListViewItem(DisplayName(r)) { Tag = r };
                it.SubItems.Add(Sub(r));
                it.Group = map[Key(r)];
                _recList.Items.Add(it);
            }
        }
        _recList.EndUpdate();

        var col2 = _lib.Get(_colId);
        _count.Text = _global.Checked || q.Length > 0
            ? $"匹配 {records.Count} 条 · 全库 {_lib.TotalRecords} 条"
            : $"{col2?.Zh} {records.Count} 条 · 全库 {_lib.TotalRecords} 条";

        if (_recList.Items.Count > 0)
        {
            _recList.Items[0].Selected = true;
            ShowRecord(_recList.Items[0].Tag as WikiRecord);
        }
        else
        {
            ShowRecord(null);
        }
    }

    private void ShowRecord(WikiRecord? rec)
    {
        _detail.SuspendLayout();
        foreach (Control c in _detail.Controls) c.Visible = false;
        _fields.Controls.Clear();
        _body.Text = "";
        _source.Text = "";
        _avatarImage = null;
        _avatarUrl = rec is null ? "" : rec.Image;

        if (rec is null)
        {
            _title.Text = "没有匹配的条目";
            _title.Visible = true;
            _subtitle.Text = "";
            _subtitle.Visible = false;
            _detail.ResumeLayout();
            return;
        }

        _title.Text = rec.Title;
        _title.Visible = true;
        _subtitle.Text = rec.Subtitle;
        _subtitle.Visible = rec.Subtitle.Length > 0;

        var hasImage = rec.Image.Length > 0;
        var left = hasImage ? 120 : 0;
        _title.Location = new Point(left, 2);
        _subtitle.Location = new Point(left, 34);

        var width = Math.Max(360, _detail.ClientSize.Width - 24);
        _title.Width = width - left;
        _subtitle.Width = width - left;

        var y = 64;
        foreach (var f in rec.Fields)
        {
            if (string.IsNullOrWhiteSpace(f.Value)) continue;
            _fields.Controls.Add(FieldRow(f.Label, f.Value, width));
        }
        _fields.Location = new Point(0, y);
        _fields.Width = width;
        _fields.Visible = true;

        var fieldsHeight = _fields.PreferredSize.Height;
        var bodyTop = y + fieldsHeight + 10;
        _body.Location = new Point(2, bodyTop);
        _body.Width = width - 6;

        if (rec.Body.Length > 0)
        {
            _body.Text = rec.Body;
            var need = TextRenderer.MeasureText(_body.Text, _body.Font, new Size(_body.Width - 8, int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl).Height + 16;
            _body.Height = Math.Min(Math.Max(80, need), 520);
            _body.Visible = true;
            bodyTop += _body.Height + 8;
        }
        else
        {
            _body.Visible = false;
        }

        _source.Text = rec.Source.Length > 0 ? "来源：" + rec.Source : "";
        _source.Location = new Point(2, bodyTop + 4);
        _source.Width = width - 6;
        _source.Visible = _source.Text.Length > 0;

        _detail.ResumeLayout();

        if (hasImage) LoadAvatar(rec.Image);
    }

    private static Control FieldRow(string label, string value, int width)
    {
        var tall = value.Length > 44;
        var rowH = tall ? 38 : 22;
        var row = new Panel { Width = width, Height = rowH, Margin = new Padding(0, 0, 0, 2) };
        var l = new Label
        {
            Text = label,
            ForeColor = Theme.InkSoft,
            Font = Theme.UiSmall,
            Width = 96,
            Height = rowH,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(0, 0)
        };
        var v = new Label
        {
            Text = value,
            ForeColor = label.Contains("声优") ? Theme.En : Theme.Ink,
            Font = Theme.Ui,
            Width = width - 100,
            Height = rowH,
            TextAlign = tall ? ContentAlignment.MiddleLeft : ContentAlignment.MiddleLeft,
            AutoEllipsis = !tall,
            Location = new Point(98, 0)
        };
        row.Controls.Add(v);
        row.Controls.Add(l);
        return row;
    }

    private async void LoadAvatar(string url)
    {
        try
        {
            var bytes = await Cache.GetAsync(url);
            if (bytes is null || IsDisposed) return;
            using var ms = new MemoryStream(bytes);
            using var raw = Image.FromStream(ms);
            _avatarImage = new Bitmap(raw);
            _detail.Invalidate(new Rectangle(0, 0, 104, 104));
        }
        catch
        {
            _avatarImage = null;
        }
    }
}

/// <summary>头像/封面下载缓存，落盘到 %LOCALAPPDATA%\BATrans\cache。</summary>
internal static class Cache
{
    public static byte[]? GetSync(string url) => Task.Run(() => GetAsync(url)).GetAwaiter().GetResult();

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(12) };
    private static readonly string Dir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BATrans", "cache");

    public static async Task<byte[]?> GetAsync(string url)
    {
        try
        {
            var name = Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(Encoding.UTF8.GetBytes(url)));
            var path = Path.Combine(Dir, name + ".img");
            if (File.Exists(path)) return await File.ReadAllBytesAsync(path);
            Directory.CreateDirectory(Dir);
            var bytes = await Http.GetByteArrayAsync(url);
            await File.WriteAllBytesAsync(path, bytes);
            return bytes;
        }
        catch
        {
            return null;
        }
    }
}
