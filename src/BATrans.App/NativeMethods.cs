using System.Runtime.InteropServices;

namespace BATrans.App;

internal static class NativeMethods
{
    private const int EM_SETCUEBANNER = 0x1501;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

    /// <summary>给文本框加灰色提示文字（占位符）。</summary>
    public static void SetCueBanner(TextBox box, string text)
    {
        if (box.IsHandleCreated) SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, text);
        else box.HandleCreated += (_, _) => SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, text);
    }
}
