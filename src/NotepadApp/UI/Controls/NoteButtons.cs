using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace NotepadApp;

internal sealed class NoteButton : Button
{
    private readonly NoteButtonSurface surface;

    public NoteButton()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        surface = new NoteButtonSurface(this);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Action<Graphics, Color>? PaintIcon { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool FillCell { get; set; }

    internal void SetCenteredIcon(Action<Graphics, Color> draw) => PaintIcon = NoteButtonSurface.CenterIcon(this, draw);

    protected override void OnPaint(PaintEventArgs args) => surface.Paint(args.Graphics, false, PaintIcon, FillCell);
}

internal sealed class NoteToggleButton : CheckBox
{
    private readonly NoteButtonSurface surface;

    public NoteToggleButton()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        surface = new NoteButtonSurface(this);
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal Action<Graphics, Color>? PaintIcon { get; set; }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    internal bool FillCell { get; set; }

    internal void SetCenteredIcon(Action<Graphics, Color> draw) => PaintIcon = NoteButtonSurface.CenterIcon(this, draw);

    protected override void OnPaint(PaintEventArgs args) => surface.Paint(args.Graphics, Checked, PaintIcon, FillCell);
}

internal sealed class NoteRadioButton : RadioButton
{
    private readonly NoteButtonSurface surface;
    private Color indicatorColor;

    public NoteRadioButton()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        surface = new NoteButtonSurface(this);
    }

    internal void ApplyTheme(NotesTheme theme)
    {
        FlatStyle = FlatStyle.Flat;
        BackColor = theme.Surface;
        ForeColor = theme.Ink;
        FlatAppearance.MouseOverBackColor = theme.HeaderHover;
        FlatAppearance.MouseDownBackColor = theme.HeaderPressed;
        indicatorColor = theme.Selection;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs args) =>
        surface.Paint(args.Graphics, Checked, DrawChoice, fillCell: true);

    private void DrawChoice(Graphics graphics, Color ink)
    {
        float scale = DeviceDpi / 96f;
        float diameter = 16 * scale;
        var ring = new RectangleF(8 * scale, (Height - diameter) / 2f, diameter, diameter);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Color ringInk = Checked && Enabled ? indicatorColor : ink;
        using var outline = new Pen(ringInk, 1.3f * scale);
        graphics.DrawEllipse(outline, ring);
        if (Checked)
        {
            using var dot = new SolidBrush(ringInk);
            graphics.FillEllipse(dot, RectangleF.Inflate(ring, -4 * scale, -4 * scale));
        }

        int textLeft = (int)Math.Ceiling(ring.Right + 10 * scale);
        var bounds = Rectangle.FromLTRB(textLeft, 0, Math.Max(textLeft, Width - 8), Height);
        TextRenderer.DrawText(graphics, Text, Font, bounds, ink,
            TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis
            | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }
}

internal sealed class NoteButtonSurface
{
    private readonly ButtonBase button;
    private bool hovered;
    private bool mousePressed;
    private bool keyPressed;

    public NoteButtonSurface(ButtonBase button)
    {
        this.button = button;
        KeyboardFocusIndicator.Watch(button);
        button.MouseEnter += (_, _) => SetHovered(true);
        button.MouseMove += (_, args) => SetHovered(button.ClientRectangle.Contains(args.Location));
        button.MouseLeave += (_, _) => SetHovered(false);
        button.MouseDown += (_, args) =>
        {
            if (args.Button != MouseButtons.Left) return;
            mousePressed = true;
            button.Invalidate();
        };
        button.MouseUp += (_, args) =>
        {
            if (args.Button == MouseButtons.Left) ReleaseMouse();
        };
        button.MouseCaptureChanged += (_, _) =>
        {
            if (!button.Capture) ReleaseMouse();
        };
        button.KeyDown += (_, args) =>
        {
            if (args.KeyCode != Keys.Space) return;
            keyPressed = true;
            button.Invalidate();
        };
        button.KeyUp += (_, args) =>
        {
            if (args.KeyCode != Keys.Space) return;
            keyPressed = false;
            button.Invalidate();
        };
        button.LostFocus += (_, _) => ResetInteraction();
        button.VisibleChanged += (_, _) => ResetInteraction();
        button.EnabledChanged += (_, _) => ResetInteraction();
    }

    internal static Action<Graphics, Color> CenterIcon(Control button, Action<Graphics, Color> draw) =>
        (graphics, ink) => DrawCenteredIcon(graphics, button.ClientRectangle, button.DeviceDpi, draw, ink);

    internal static void DrawCenteredIcon(Graphics graphics, Rectangle bounds, int dpi, Action<Graphics, Color> draw, Color ink)
    {
        GraphicsState state = graphics.Save();
        try
        {
            float scale = dpi / 96f;
            graphics.TranslateTransform(bounds.X + (bounds.Width - 1) / 2f, bounds.Y + (bounds.Height - 1) / 2f);
            graphics.ScaleTransform(scale, scale);
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            draw(graphics, ink);
        }
        finally
        {
            graphics.Restore(state);
        }
    }

    public void Paint(Graphics graphics, bool selected, Action<Graphics, Color>? paintIcon, bool fillCell = false)
    {
        Color fill = button.BackColor;
        if (button.Enabled)
        {
            if ((mousePressed && button.Capture && hovered) || (keyPressed && button.Focused))
                fill = Fallback(button.FlatAppearance.MouseDownBackColor, fill);
            else if (hovered) fill = Fallback(button.FlatAppearance.MouseOverBackColor, fill);
            else if (selected) fill = Fallback(button.FlatAppearance.CheckedBackColor, fill);
        }

        Color ink = button.Enabled ? button.ForeColor : Blend(fill, button.ForeColor, 57);
        graphics.Clear(button.Parent?.BackColor ?? button.BackColor);
        var rectangle = new Rectangle(0, 0, button.Width - 1, button.Height - 1);
        if (rectangle.Width <= 0 || rectangle.Height <= 0) return;
        using var background = new SolidBrush(fill);
        if (fillCell)
            graphics.FillRectangle(background, button.ClientRectangle);
        else if (rectangle.Width >= 10 && rectangle.Height >= 10)
        {
            using var shape = new GraphicsPath();
            const int diameter = 10;
            shape.AddArc(rectangle.Left, rectangle.Top, diameter, diameter, 180, 90);
            shape.AddArc(rectangle.Right - diameter, rectangle.Top, diameter, diameter, 270, 90);
            shape.AddArc(rectangle.Right - diameter, rectangle.Bottom - diameter, diameter, diameter, 0, 90);
            shape.AddArc(rectangle.Left, rectangle.Bottom - diameter, diameter, diameter, 90, 90);
            shape.CloseFigure();
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.FillPath(background, shape);
        }
        else graphics.FillRectangle(background, rectangle);

        if (paintIcon is not null)
        {
            paintIcon(graphics, ink);
        }
        else
        {
            var bounds = Rectangle.FromLTRB(button.Padding.Left, button.Padding.Top,
                button.Width - button.Padding.Right, button.Height - button.Padding.Bottom);
            var flags = TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            if (button.TextAlign != ContentAlignment.MiddleLeft) flags |= TextFormatFlags.HorizontalCenter;
            TextRenderer.DrawText(graphics, button.Text, button.Font, bounds, ink, flags);
        }

        KeyboardFocusIndicator.Draw(button, graphics, button.ClientRectangle);
    }

    public static Color Blend(Color start, Color end, int weight) => Color.FromArgb(
        (start.R * (100 - weight) + end.R * weight) / 100,
        (start.G * (100 - weight) + end.G * weight) / 100,
        (start.B * (100 - weight) + end.B * weight) / 100);

    private static Color Fallback(Color requested, Color fill) => requested.IsEmpty ? fill : requested;

    private void SetHovered(bool value)
    {
        if (hovered == value) return;
        hovered = value;
        button.Invalidate();
    }

    private void ReleaseMouse()
    {
        mousePressed = false;
        hovered = hovered && button.ClientRectangle.Contains(button.PointToClient(Cursor.Position));
        button.Invalidate();
    }

    private void ResetInteraction()
    {
        hovered = mousePressed = keyPressed = false;
        button.Invalidate();
    }
}

internal static class NoteButtonIcons
{
    internal const float OutlineWidth = 1.25f;
    internal const float SearchControlOutlineWidth = 1.5f;

    internal static void Add(Graphics graphics, Color ink)
    {
        using var pen = new Pen(ink, OutlineWidth);
        graphics.DrawLine(pen, -10, 0, 10, 0);
        graphics.DrawLine(pen, 0, -10, 0, 10);
    }

    internal static void Search(Graphics graphics, Color ink)
    {
        using var pen = new Pen(ink, SearchControlOutlineWidth) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        graphics.DrawEllipse(pen, -5.75f, -6.75f, 9.5f, 9.5f);
        graphics.DrawLine(pen, 2.4f, 1.4f, 7.25f, 6.25f);
    }

    internal static void Close(Graphics graphics, Color ink) => Close(graphics, ink, OutlineWidth);

    internal static void Close(Graphics graphics, Color ink, float width)
    {
        using var pen = new Pen(ink, width);
        graphics.DrawLine(pen, -6.5f, -6.5f, 6.5f, 6.5f);
        graphics.DrawLine(pen, -6.5f, 6.5f, 6.5f, -6.5f);
    }

    internal static void More(Graphics graphics, Color ink)
    {
        using var brush = new SolidBrush(ink);
        for (int x = -6; x <= 6; x += 6)
            graphics.FillEllipse(brush, x - 1, -1, 2, 2);
    }

    internal static void OpenNote(Graphics graphics, Color ink)
    {
        using var pen = new Pen(ink, OutlineWidth) { LineJoin = LineJoin.Round };
        graphics.DrawLines(pen, [new PointF(0, -5), new PointF(-7, -5), new PointF(-7, 6),
            new PointF(4, 6), new PointF(4, 0)]);
        graphics.DrawLine(pen, 0, 0, 7, -7);
        graphics.DrawLines(pen, [new PointF(3, -7), new PointF(7, -7), new PointF(7, -3)]);
    }


    internal static void CloseNote(Graphics graphics, Color ink)
    {
        using var pen = new Pen(ink, OutlineWidth) { LineJoin = LineJoin.Round };
        graphics.DrawLines(pen, [new PointF(-1, 6), new PointF(-1, 1), new PointF(-6, 1)]);
        graphics.DrawLine(pen, -7, 7, -1, 1);
        graphics.DrawLines(pen, [new PointF(1, -6), new PointF(1, -1), new PointF(6, -1)]);
        graphics.DrawLine(pen, 7, -7, 1, -1);
    }

    internal static void Export(Graphics graphics, Color ink)
    {
        using var pen = new Pen(ink, OutlineWidth) { LineJoin = LineJoin.Round };
        graphics.DrawLine(pen, 0, -7, 0, 2);
        graphics.DrawLines(pen, [new PointF(-4, -2), new PointF(0, 2), new PointF(4, -2)]);
        graphics.DrawLines(pen, [new PointF(-7, 2), new PointF(-7, 7), new PointF(7, 7), new PointF(7, 2)]);
    }

    internal static void Delete(Graphics graphics, Color ink)
    {
        using var pen = new Pen(ink, OutlineWidth) { LineJoin = LineJoin.Round };
        graphics.DrawLines(pen, [new PointF(-5, -5), new PointF(-4.5f, 7), new PointF(4.5f, 7), new PointF(5, -5)]);
        graphics.DrawLine(pen, -7, -5, 7, -5);
        graphics.DrawLines(pen, [new PointF(-2.5f, -5), new PointF(-2, -7), new PointF(2, -7), new PointF(2.5f, -5)]);
        graphics.DrawLine(pen, -2, -2, -2, 4);
        graphics.DrawLine(pen, 2, -2, 2, 4);
    }

    internal static void Back(Graphics graphics, Color ink)
    {
        using var pen = new Pen(ink, OutlineWidth)
        {
            StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round
        };
        graphics.DrawLine(pen, -8, 0, 8, 0);
        graphics.DrawLines(pen, [new PointF(-2, -6), new PointF(-8, 0), new PointF(-2, 6)]);
    }
}
