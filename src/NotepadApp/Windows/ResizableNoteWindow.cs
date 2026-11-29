using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace NotepadApp;

internal class ResizableNoteWindow : Form
{
    private const int CornerRadius = 6;
    private const int BorderWidth = 1;
    private const int NativeCaption = 0x00C00000;
    private const int NativeSizingFrame = 0x00040000;
    private const int NativeExtendedEdges = 0x00020301; // Dialog frame, window edge, client edge, and static edge.

    private bool interactiveResize;
    private readonly CornerStroke topLeftStroke = new(right: false);
    private readonly CornerStroke topRightStroke = new(right: true);

    protected bool IsInteractiveResize => interactiveResize;
    protected virtual Padding ResizeInsets => Padding;
    protected Rectangle BorderInterior => InsetForBorder(ClientRectangle);
    public override Rectangle DisplayRectangle => InsetForBorder(base.DisplayRectangle);

    private int BorderThickness => WindowState == FormWindowState.Normal ? LogicalToDeviceUnits(BorderWidth) : 0;

    private Rectangle InsetForBorder(Rectangle bounds)
    {
        int inset = BorderThickness;
        return new Rectangle(bounds.X + inset, bounds.Y + inset,
            Math.Max(0, bounds.Width - inset * 2), Math.Max(0, bounds.Height - inset * 2));
    }

    protected ResizableNoteWindow()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
        FormBorderStyle = FormBorderStyle.None;
        MinimizeBox = false;
        MaximizeBox = false;
        Padding = new Padding(5);
        Controls.Add(topLeftStroke);
        Controls.Add(topRightStroke);
        Deactivate += (_, _) => KeyboardFocusIndicator.Clear();
        Disposed += (_, _) => Region = null;
    }

    protected override void OnHandleCreated(EventArgs args)
    {
        base.OnHandleCreated(args);
        ApplyRoundedRegion();
        if (ShowInTaskbar) TaskbarAppearance.Apply(Handle);
    }

    protected override void OnClientSizeChanged(EventArgs args)
    {
        base.OnClientSizeChanged(args);
        ApplyRoundedRegion();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs args)
    {
        base.OnDpiChanged(args);
        ApplyRoundedRegion();
    }

    protected override void OnShown(EventArgs args)
    {
        BringFrameToFront();
        base.OnShown(args);
    }

    protected override void OnBackColorChanged(EventArgs args)
    {
        base.OnBackColorChanged(args);
        topLeftStroke.BackColor = topRightStroke.BackColor = FrameColor;
    }

    protected void BringFrameToFront()
    {
        topLeftStroke.BringToFront();
        topRightStroke.BringToFront();
    }

    private Color FrameColor => BackColor.GetBrightness() < 0.5f
        ? Color.FromArgb(83, 83, 83)
        : Color.FromArgb(185, 185, 185);

    private void ApplyRoundedRegion()
    {
        if (!IsHandleCreated || Disposing || IsDisposed) return;
        int radius = Math.Min(LogicalToDeviceUnits(CornerRadius), Math.Min(Width, Height) / 2);
        if (WindowState != FormWindowState.Normal || radius <= 0)
        {
            topLeftStroke.Hide();
            topRightStroke.Hide();
            Region = null;
            return;
        }

        using var path = new GraphicsPath();
        AddRoundedRectangle(path, new Rectangle(Point.Empty, Size), radius);
        Region = new Region(path);
        topLeftStroke.UpdateBounds(ClientSize.Width, radius, BorderThickness, FrameColor);
        topRightStroke.UpdateBounds(ClientSize.Width, radius, BorderThickness, FrameColor);
    }

    protected override void OnPaintBackground(PaintEventArgs args)
    {
        base.OnPaintBackground(args);
        int inset = BorderThickness;
        if (inset == 0) return;

        // The native window region clips the outside of this ring.
        using var path = new GraphicsPath();
        path.AddRectangle(ClientRectangle);
        Rectangle interior = BorderInterior;
        if (interior.Width > 0 && interior.Height > 0)
        {
            int radius = Math.Clamp(LogicalToDeviceUnits(CornerRadius) - inset, 0,
                Math.Min(interior.Width, interior.Height) / 2);
            AddRoundedRectangle(path, interior, radius);
        }

        using var brush = new SolidBrush(FrameColor);
        args.Graphics.FillPath(brush, path);
    }

    private static void AddRoundedRectangle(GraphicsPath path, Rectangle bounds, int radius)
    {
        if (radius == 0)
        {
            path.AddRectangle(bounds);
            return;
        }

        int diameter = radius * 2;
        path.StartFigure();
        path.AddArc(bounds.Left, bounds.Top, diameter, diameter, 180, 90);
        path.AddArc(bounds.Right - diameter, bounds.Top, diameter, diameter, 270, 90);
        path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
        path.AddArc(bounds.Left, bounds.Bottom - diameter, diameter, diameter, 90, 90);
        path.CloseFigure();
    }

    // Header controls can cover the rounded stroke where it enters their rectangular bounds.
    private sealed class CornerStroke : Control
    {
        private readonly bool right;
        private (int Radius, int Thickness) geometry;

        internal CornerStroke(bool right)
        {
            this.right = right;
            SetStyle(ControlStyles.Selectable, false);
            TabStop = false;
            Hide();
        }

        internal void UpdateBounds(int windowWidth, int radius, int thickness, Color color)
        {
            int size = radius + thickness;
            if (geometry != (radius, thickness))
            {
                geometry = (radius, thickness);
                int innerRadius = Math.Max(0, radius - thickness);
                var inner = new Rectangle(right ? -radius : thickness, thickness, radius * 2, radius * 2);
                using var path = new GraphicsPath();
                AddRoundedRectangle(path, inner, innerRadius);
                var stroke = new Region(new Rectangle(0, 0, size, size));
                stroke.Exclude(path);
                Region = stroke;
            }

            BackColor = color;
            Bounds = new Rectangle(right ? windowWidth - size : 0, 0, size, size);
            Show();
        }

        protected override void WndProc(ref Message message)
        {
            const int hitTest = 0x0084;
            const int transparent = -1;
            if (message.Msg == hitTest) message.Result = transparent;
            else base.WndProc(ref message);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Region = null;
            base.Dispose(disposing);
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.Style &= ~NativeCaption;
            parameters.Style |= NativeSizingFrame;
            parameters.ExStyle &= ~NativeExtendedEdges;
            return parameters;
        }
    }

    protected override void OnMouseDown(MouseEventArgs args)
    {
        base.OnMouseDown(args);
        if (args.Button == MouseButtons.Left) StartResize(args.Location);
    }

    protected void ConfigureResizeSurface(Control surface)
    {
        Point InWindow(Point point) => PointToClient(surface.PointToScreen(point));
        surface.MouseMove += (_, args) => surface.Cursor = ResizeCursor(EdgeAt(InWindow(args.Location)));
        surface.MouseDown += (_, args) =>
        {
            if (args.Button == MouseButtons.Left) StartResize(InWindow(args.Location));
        };
    }

    protected override void WndProc(ref Message message)
    {
        const int calculateClient = 0x0083;
        if (message.Msg == calculateClient)
        {
            // Keep the full client area while allowing Windows to track sizing edges.
            message.Result = 0;
            return;
        }

        base.WndProc(ref message);
    }

    protected override void OnResizeBegin(EventArgs args)
    {
        interactiveResize = true;
        base.OnResizeBegin(args);
    }

    protected override void OnResizeEnd(EventArgs args)
    {
        interactiveResize = false;
        base.OnResizeEnd(args);
        if (!Disposing && !IsDisposed) OnInteractiveResizeEnded();
    }

    private void StartResize(Point point) => StartResize(EdgeAt(point), PointToScreen(point));

    private void StartResize(ResizeEdge edge, Point pointer)
    {
        int hit = edge switch
        {
            ResizeEdge.Left => 10,
            ResizeEdge.Right => 11,
            ResizeEdge.Top => 12,
            ResizeEdge.Left | ResizeEdge.Top => 13,
            ResizeEdge.Right | ResizeEdge.Top => 14,
            ResizeEdge.Bottom => 15,
            ResizeEdge.Left | ResizeEdge.Bottom => 16,
            ResizeEdge.Right | ResizeEdge.Bottom => 17,
            _ => 0
        };
        if (hit == 0) return;

        const uint nonClientLeftDown = 0x00a1;
        ReleaseCapture();
        nint position = unchecked((int)((uint)(ushort)pointer.X | (uint)(ushort)pointer.Y << 16));
        SendMessageW(Handle, nonClientLeftDown, hit, position);
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool ReleaseCapture();

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SendMessageW(nint window, uint message, nint wParam, nint lParam);

    protected override void OnMouseMove(MouseEventArgs args)
    {
        base.OnMouseMove(args);
        Cursor = ResizeCursor(EdgeAt(args.Location));
    }

    protected override void OnMouseLeave(EventArgs args)
    {
        base.OnMouseLeave(args);
        Cursor = Cursors.Default;
    }

    private ResizeEdge EdgeAt(Point point)
    {
        if (!ClientRectangle.Contains(point)) return ResizeEdge.None;

        Padding insets = ResizeInsets;
        ResizeEdge horizontal = point.X < insets.Left ? ResizeEdge.Left :
            point.X >= ClientSize.Width - insets.Right ? ResizeEdge.Right : ResizeEdge.None;
        ResizeEdge vertical = point.Y < insets.Top ? ResizeEdge.Top :
            point.Y >= ClientSize.Height - insets.Bottom ? ResizeEdge.Bottom : ResizeEdge.None;
        return horizontal | vertical;
    }

    internal NoteWindowPlacement GetWindowPlacement()
    {
        Rectangle bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
        return new NoteWindowPlacement(bounds.X, bounds.Y, bounds.Width, bounds.Height);
    }

    protected void RestoreWindowPlacement(NoteWindowPlacement? placement)
    {
        if (placement is not { Width: > 0, Height: > 0 }) return;

        Rectangle area = Screen.FromPoint(new Point(placement.X, placement.Y)).WorkingArea;
        int width = Math.Clamp(placement.Width, Math.Min(MinimumSize.Width, area.Width), area.Width);
        int height = Math.Clamp(placement.Height, Math.Min(MinimumSize.Height, area.Height), area.Height);
        int left = Math.Clamp(placement.X, area.Left, area.Right - width);
        int top = Math.Clamp(placement.Y, area.Top, area.Bottom - height);
        Bounds = new Rectangle(left, top, width, height);
    }

    protected virtual void OnInteractiveResizeEnded() { }

    private static Cursor ResizeCursor(ResizeEdge edge) => edge switch
    {
        ResizeEdge.Left or ResizeEdge.Right => Cursors.SizeWE,
        ResizeEdge.Top or ResizeEdge.Bottom => Cursors.SizeNS,
        (ResizeEdge.Left | ResizeEdge.Top) or (ResizeEdge.Right | ResizeEdge.Bottom) => Cursors.SizeNWSE,
        (ResizeEdge.Right | ResizeEdge.Top) or (ResizeEdge.Left | ResizeEdge.Bottom) => Cursors.SizeNESW,
        _ => Cursors.Default
    };

    [Flags]
    private enum ResizeEdge
    {
        None = 0,
        Left = 1,
        Top = 2,
        Right = 4,
        Bottom = 8
    }

    protected void ConfigureCaption(Control control, Action? clickCaption = null, int topResizeGrip = 0)
    {
        Point pointerStart = Point.Empty;
        Point windowStart = Point.Empty;
        bool dragging = false;
        bool pressed = false;

        control.MouseDown += (_, args) =>
        {
            if (args.Button != MouseButtons.Left) return;
            pointerStart = Cursor.Position;
            if (args.Y < topResizeGrip)
            {
                StartResize(ResizeEdge.Top, pointerStart);
                return;
            }

            windowStart = Location;
            pressed = true;
            dragging = false;
            control.Capture = true;
        };

        control.MouseMove += (_, args) =>
        {
            if (topResizeGrip > 0)
                control.Cursor = args.Y < topResizeGrip ? Cursors.SizeNS : Cursors.Default;

            if (!control.Capture || (args.Button & MouseButtons.Left) == 0) return;
            Point pointer = Cursor.Position;
            int dx = pointer.X - pointerStart.X;
            int dy = pointer.Y - pointerStart.Y;
            if (!dragging && Math.Abs(dx) < SystemInformation.DragSize.Width / 2 &&
                Math.Abs(dy) < SystemInformation.DragSize.Height / 2) return;

            dragging = true;
            Location = new Point(windowStart.X + dx, windowStart.Y + dy);
        };

        control.MouseUp += (_, args) =>
        {
            if (args.Button != MouseButtons.Left) return;
            if (!pressed) return;
            pressed = false;
            control.Capture = false;
            if (!dragging) clickCaption?.Invoke();
        };
    }
}
