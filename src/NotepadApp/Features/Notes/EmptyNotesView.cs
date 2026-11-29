using System.Drawing.Drawing2D;

namespace NotepadApp;

internal sealed class EmptyNotesView : Control
{
    private const string NoNotesMessage = "No notes yet :(";
    private const string NoMatchesMessage = "No matching notes.";
    private const int ArtworkWidth = 128;
    private const int ArtworkHeight = 104;
    private static readonly Color Lavender = NotePalette.Resolve(NotePalette.DefaultId).Color;
    private static readonly Color Sky = NotePalette.Resolve("sky").Color;
    private NotesTheme theme = NotesTheme.Resolve(ThemePreference.Light);
    private bool searchActive;

    public EmptyNotesView()
    {
        Dock = DockStyle.Fill;
        AccessibleName = NoNotesMessage;
        AccessibleRole = AccessibleRole.StaticText;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }

    internal void SetSearchActive(bool active)
    {
        if (searchActive == active) return;
        searchActive = active;
        AccessibleName = searchActive ? NoMatchesMessage : NoNotesMessage;
        Invalidate();
    }

    internal void ApplyTheme(NotesTheme updated)
    {
        theme = updated;
        BackColor = theme.Surface;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs args)
    {
        base.OnPaint(args);
        float dpiScale = DeviceDpi / 96f;
        int textHeight = Font.Height + 8;
        int gap = Math.Min((int)(16 * dpiScale), Math.Max(0, (Height - textHeight) / 5));
        float scale = Math.Min(dpiScale, Math.Min((Width - 12f) / ArtworkWidth, (Height - textHeight - gap) / (float)ArtworkHeight));
        int textTop = Math.Max(0, (Height - textHeight) / 2);
        if (scale > 0)
        {
            int artHeight = (int)(ArtworkHeight * scale);
            int top = Math.Min((int)(76 * dpiScale), Math.Max(0, (Height - artHeight - gap - textHeight) / 3));
            if (searchActive)
            {
                GraphicsState saved = args.Graphics.Save();
                try
                {
                    args.Graphics.TranslateTransform((Width - ArtworkWidth * scale) / 2f, top);
                    args.Graphics.ScaleTransform(scale, scale);
                    args.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    DrawArtwork(args.Graphics);
                }
                finally
                {
                    args.Graphics.Restore(saved);
                }
            }
            textTop = top + artHeight + gap;
        }

        string message = searchActive ? NoMatchesMessage : NoNotesMessage;
        TextRenderer.DrawText(args.Graphics, message, Font, new Rectangle(0, textTop, Width, textHeight), theme.MutedInk,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }

    private void DrawArtwork(Graphics graphics)
    {
        using var back = new SolidBrush(NoteButtonSurface.Blend(theme.Surface, Sky, 36));
        graphics.FillPolygon(back, [new Point(40, 6), new Point(96, 18), new Point(84, 75), new Point(28, 63)]);

        using var note = new SolidBrush(NoteButtonSurface.Blend(theme.Surface, Lavender, 54));
        using var card = new GraphicsPath();
        card.AddRoundedRectangle(new Rectangle(17, 20, 65, 61), new Size(7, 7));
        graphics.FillPath(note, card);

        using var lines = new Pen(NoteButtonSurface.Blend(theme.MutedInk, Lavender, 64), 2.5f)
            { StartCap = LineCap.Round, EndCap = LineCap.Round };
        graphics.DrawLine(lines, 28, 37, 61, 37);
        graphics.DrawLine(lines, 28, 48, 55, 48);
        graphics.DrawLine(lines, 28, 59, 46, 59);

        using var lens = new SolidBrush(NoteButtonSurface.Blend(theme.Surface, Sky, 20));
        using var rim = new Pen(NoteButtonSurface.Blend(theme.Ink, Sky, 65), 5.5f)
            { StartCap = LineCap.Round, EndCap = LineCap.Round };
        graphics.DrawLine(rim, 99, 78, 114, 93);
        graphics.FillEllipse(lens, 63, 42, 43, 43);
        graphics.DrawEllipse(rim, 63, 42, 43, 43);

        using var glint = new Pen(NoteButtonSurface.Blend(theme.Surface, Sky, 45), 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        graphics.DrawArc(glint, 71, 50, 27, 27, 195, 65);
    }
}
