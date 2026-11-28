using System.Runtime.InteropServices;

namespace NotepadApp;

internal sealed class KeyboardFocusIndicator : IMessageFilter, IDisposable
{
    private const int KeyDown = 0x0100;
    private const int FirstMouseButton = 0x0201;
    private const int MouseWheel = 0x020A;
    private const int LastMouseButton = 0x020D;
    private const int FirstNonClientMouseButton = 0x00A1;
    private const int LastNonClientMouseButton = 0x00AD;

    [ThreadStatic]
    private static KeyboardFocusIndicator? current;

    private bool showOutline;

    public KeyboardFocusIndicator()
    {
        current = this;
        Application.AddMessageFilter(this);
    }

    public bool PreFilterMessage(ref Message message)
    {
        if (message.Msg == KeyDown && ((Keys)(int)message.WParam & Keys.KeyCode) is
            Keys.Tab or Keys.Up or Keys.Down or Keys.Left or Keys.Right or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown)
        {
            SetOutline(true);
        }
        else if (showOutline)
        {
            bool pointerAction = message.Msg is >= FirstMouseButton and <= LastMouseButton and not MouseWheel
                or >= FirstNonClientMouseButton and <= LastNonClientMouseButton;
            if (pointerAction) SetOutline(false);
        }

        return false;
    }

    internal static void Clear() => current?.SetOutline(false);

    internal static void Watch(Control control)
    {
        control.GotFocus += (_, _) => control.Invalidate();
        control.LostFocus += (_, _) => control.Invalidate();
    }

    internal static void Draw(Control control, Graphics graphics, Rectangle bounds)
    {
        if (current?.showOutline != true || !control.Focused || !control.Enabled) return;
        Rectangle outline = Rectangle.Inflate(bounds, -3, -3);
        if (outline.Width <= 0 || outline.Height <= 0) return;

        Color surface = control.FindForm()?.BackColor ?? control.BackColor;
        using var pen = new Pen(surface.GetBrightness() < 0.5f ? Color.White : Color.Black, 2f);
        graphics.DrawRectangle(pen, outline.X, outline.Y, outline.Width - 1, outline.Height - 1);
    }

    private void SetOutline(bool visible)
    {
        if (showOutline == visible) return;
        showOutline = visible;
        Control.FromChildHandle(GetFocus())?.Invalidate();
    }

    public void Dispose()
    {
        Application.RemoveMessageFilter(this);
        if (current == this) current = null;
    }

    [DllImport("user32.dll")]
    private static extern nint GetFocus();
}
