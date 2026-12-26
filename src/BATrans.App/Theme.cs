using System.Drawing;

namespace BATrans.App;

/// <summary>界面配色与字体（蔚蓝档案风格的浅蓝 + 深藏青）。</summary>
internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(244, 247, 252);
    public static readonly Color Surface = Color.White;
    public static readonly Color Ink = Color.FromArgb(23, 32, 48);
    public static readonly Color InkSoft = Color.FromArgb(112, 124, 143);
    public static readonly Color Accent = Color.FromArgb(47, 118, 243);
    public static readonly Color AccentSoft = Color.FromArgb(233, 241, 255);
    public static readonly Color Divider = Color.FromArgb(227, 232, 241);
    public static readonly Color HeaderTop = Color.FromArgb(19, 30, 47);
    public static readonly Color HeaderBottom = Color.FromArgb(28, 48, 78);
    public static readonly Color RowAlt = Color.FromArgb(249, 251, 255);
    public static readonly Color SelectBg = Color.FromArgb(225, 237, 255);
    public static readonly Color Mark = Color.FromArgb(255, 243, 176);

    public static readonly Font Ui = new("Microsoft YaHei UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font UiSmall = new("Microsoft YaHei UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
    public static readonly Font UiBold = new("Microsoft YaHei UI", 9F, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font Title = new("Microsoft YaHei UI", 15F, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font Brand = new("Segoe UI Semibold", 16F, FontStyle.Bold, GraphicsUnit.Point);
    public static readonly Font ColumnFont = new("Microsoft YaHei UI", 8.75F, FontStyle.Bold, GraphicsUnit.Point);

    public static readonly Color Zh = Color.FromArgb(23, 32, 48);
    public static readonly Color En = Color.FromArgb(47, 118, 243);
    public static readonly Color Ja = Color.FromArgb(176, 88, 196);
    public static readonly Color Ko = Color.FromArgb(20, 150, 130);
}
