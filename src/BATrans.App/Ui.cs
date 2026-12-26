using System.Drawing;
using System.Drawing.Drawing2D;

namespace BATrans.App;

internal sealed class BufferedListView : ListView
{
    public BufferedListView()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }
}

internal sealed class BufferedTreeView : TreeView
{
    public BufferedTreeView()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
    }
}

/// <summary>带 1px 边框 + 圆角的白色卡片面板。</summary>
internal class CardPanel : Panel
{
    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 10;

    [System.ComponentModel.Browsable(false)]
    [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = Theme.Divider;

    public CardPanel()
    {
        DoubleBuffered = true;
        BackColor = Theme.Surface;
        ResizeRedraw = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = RoundRect(rect, Radius);
        using var brush = new SolidBrush(BackColor);
        e.Graphics.FillPath(brush, path);
        using var pen = new Pen(BorderColor);
        e.Graphics.DrawPath(pen, path);
        base.OnPaint(e);
    }

    public static GraphicsPath RoundRect(Rectangle r, int radius)
    {
        var path = new GraphicsPath();
        if (radius <= 0)
        {
            path.AddRectangle(r);
            return path;
        }
        int d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

/// <summary>圆角搜索框，内部承载一个去边框的 TextBox。</summary>
internal sealed class SearchBox : Control
{
    public TextBox Inner { get; } = new()
    {
        BorderStyle = BorderStyle.None,
        BackColor = Theme.Surface,
        ForeColor = Theme.Ink,
        Font = Theme.Ui,
        Location = new Point(34, 10)
    };

    private bool _hover;

    public SearchBox()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Surface;
        Height = 36;
        Controls.Add(Inner);
        Inner.GotFocus += (_, _) => Invalidate();
        Inner.LostFocus += (_, _) => Invalidate();
        Inner.TextChanged += (_, _) => OnTextChanged(EventArgs.Empty);
        Inner.KeyDown += (_, e) => OnKeyDown(e);
        NativeMethods.SetCueBanner(Inner, "搜索任意语言：白子 / Shiroko / シロコ / 시로코 …");
    }

    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string Text
    {
        get => Inner.Text;
        set => Inner.Text = value ?? "";
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        Inner.Width = Math.Max(40, Width - 46);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { Inner.Focus(); base.OnMouseDown(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = CardPanel.RoundRect(rect, Height / 2);
        using (var brush = new SolidBrush(Theme.Surface))
            e.Graphics.FillPath(brush, path);
        var border = Inner.Focused ? Theme.Accent : (_hover ? Color.FromArgb(196, 208, 228) : Theme.Divider);
        using (var pen = new Pen(border, Inner.Focused ? 1.6f : 1f))
            e.Graphics.DrawPath(pen, path);

        // 放大镜
        using var iconPen = new Pen(Theme.InkSoft, 1.6f);
        var cx = 17; var cy = Height / 2 - 2;
        e.Graphics.DrawEllipse(iconPen, cx - 5, cy - 5, 9, 9);
        e.Graphics.DrawLine(iconPen, cx + 3, cy + 3, cx + 7, cy + 7);
    }
}

/// <summary>扁平按钮。</summary>
internal sealed class FlatButton : Button
{
    public FlatButton(string text, bool primary = false)
    {
        Text = text;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Font = Theme.Ui;
        Height = 30;
        AutoSize = true;
        Padding = new Padding(12, 3, 12, 4);
        Cursor = Cursors.Hand;
        BackColor = primary ? Theme.Accent : Theme.AccentSoft;
        ForeColor = primary ? Color.White : Theme.Accent;
        MouseEnter += (_, _) => { BackColor = primary ? Color.FromArgb(36, 101, 216) : Color.FromArgb(219, 232, 255); };
        MouseLeave += (_, _) => { BackColor = primary ? Theme.Accent : Theme.AccentSoft; };
    }
}

internal sealed class GhostButton : Button
{
    public GhostButton(string text)
    {
        Text = text;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 1;
        FlatAppearance.BorderColor = Theme.Divider;
        Font = Theme.UiSmall;
        Height = 28;
        AutoSize = true;
        Padding = new Padding(10, 2, 10, 2);
        Cursor = Cursors.Hand;
        BackColor = Theme.Surface;
        ForeColor = Theme.InkSoft;
        MouseEnter += (_, _) => { BackColor = Theme.Bg; };
        MouseLeave += (_, _) => { BackColor = Theme.Surface; };
    }
}
