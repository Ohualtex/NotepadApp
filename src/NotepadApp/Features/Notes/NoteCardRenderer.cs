using System.Drawing.Drawing2D;

namespace NotepadApp;

internal sealed class NoteCardRenderer(Control viewport) : IDisposable
{
    private readonly Font cardTitle = new("Segoe UI", 10, FontStyle.Bold);
    private readonly Font cardDate = new("Segoe UI", 8);
    private readonly NotePreviewRenderer previewRenderer = new();

    internal Rectangle GetActionsBounds(Graphics graphics, Rectangle row)
    {
        return GetActionsBounds(row, GetLineHeight(cardDate, graphics));
    }

    private static Rectangle GetActionsBounds(Rectangle row, int metadataHeight)
    {
        const int rightInset = 14;
        const int topInset = 12;
        int width = Math.Min(row.Width - 2 * rightInset, Math.Max(30, metadataHeight * 2));
        return new Rectangle(row.Right - rightInset - width, row.Top + topInset, width, metadataHeight);
    }

    internal void Draw(DrawItemEventArgs args, Note note, NotesTheme theme, string searchQuery,
        bool hovered, bool pressed, bool menuOpen, bool resizing)
    {
        Font font = viewport.Font;
        Rectangle card = Rectangle.Inflate(args.Bounds, -2, -4);
        if (card.Width < 16 || card.Height < 16) return;

        bool focused = viewport.Focused && args.State.HasFlag(DrawItemState.Selected);
        Color accent = NotePalette.Resolve(note.Accent).Color;
        Color paper = theme.NotePaper(accent, focused);
        if (hovered)
            paper = NoteButtonSurface.Blend(theme.NotePaper(accent, false), theme.NotePaper(accent, true), pressed || focused ? 100 : 45);
        using var background = new SolidBrush(paper);
        using var shape = new GraphicsPath();
        const int diameter = 16;
        shape.AddArc(card.Left, card.Top, diameter, diameter, 180, 90);
        shape.AddArc(card.Right - diameter, card.Top, diameter, diameter, 270, 90);
        shape.AddArc(card.Right - diameter, card.Bottom - diameter, diameter, diameter, 0, 90);
        shape.AddArc(card.Left, card.Bottom - diameter, diameter, diameter, 90, 90);
        shape.CloseFigure();
        SmoothingMode previousSmoothing = args.Graphics.SmoothingMode;
        args.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        args.Graphics.FillPath(background, shape);
        args.Graphics.SmoothingMode = previousSmoothing;
        if (focused) KeyboardFocusIndicator.Draw(viewport, args.Graphics, Rectangle.Inflate(card, -2, -2));

        Rectangle text = Rectangle.Inflate(card, -12, -8);
        int metadataHeight = GetLineHeight(cardDate, args.Graphics);
        const TextFormatFlags dateFlags = TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.Right;
        if (hovered || menuOpen)
        {
            Rectangle actions = GetActionsBounds(args.Bounds, metadataHeight);
            NoteButtonSurface.DrawCenteredIcon(args.Graphics, actions, viewport.DeviceDpi, NoteButtonIcons.More, theme.MutedInk);
        }
        else
        {
            TextRenderer.DrawText(args.Graphics, GetCardTimestamp(note.CreatedAt, DateTimeOffset.UtcNow), cardDate,
                new Rectangle(text.Left, text.Top, text.Width, metadataHeight), theme.MutedInk, dateFlags);
        }

        var (title, preview, placeholder) = GetCardText(note, searchQuery);
        int previewTop = text.Top + metadataHeight + 4;
        if (title.Length > 0)
        {
            int titleHeight = GetLineHeight(cardTitle, args.Graphics);
            DrawSearchText(args.Graphics, title, searchQuery, theme.Highlight,
                new Rectangle(text.Left, previewTop, text.Width, titleHeight), cardTitle, theme.Ink, singleLine: true);
            previewTop += titleHeight;
        }

        if (preview.Length == 0 || previewTop >= text.Bottom) return;
        var previewBounds = Rectangle.FromLTRB(text.Left, previewTop, text.Right, text.Bottom);
        if (placeholder || !previewRenderer.Draw(args.Graphics, previewBounds, note, searchQuery, font, theme, paper, resizing))
            DrawSearchText(args.Graphics, preview, searchQuery, theme.Highlight, previewBounds, font, placeholder ? theme.MutedInk : theme.Ink, singleLine: placeholder);
    }

    private const int MaxCardLines = 5;
    private const int CardItemVerticalPadding = 8 + 16 + 4;
    private const int CardItemHorizontalPadding = 4 + 24;

    private static int GetLineHeight(Font font, Graphics graphics) => (int)Math.Ceiling(font.GetHeight(graphics));

    private static string GetCardTimestamp(DateTimeOffset created, DateTimeOffset now)
    {
        TimeSpan age = now - created;
        return created.ToLocalTime().ToString(age >= TimeSpan.Zero && age < TimeSpan.FromHours(24) ? "HH:mm" : "MMM d");
    }

    private static (string Title, string Preview, bool Placeholder) GetCardText(Note note, string searchQuery)
    {
        string title = NoteSearch.GetSnippet(note.Title, searchQuery, 110);
        string preview = NoteSearch.GetSnippet(note.Content, searchQuery, 1200);
        if (preview.Length == 0 && NoteImage.ContainsPicture(note.RichText)) preview = "Image";
        bool placeholder = title.Length == 0 && preview.Length == 0;
        return (title, placeholder ? "Write a note…" : preview, placeholder);
    }

    internal int MeasureHeight(Graphics graphics, Note note, int width, string searchQuery)
    {
        Font font = viewport.Font;
        var (title, preview, placeholder) = GetCardText(note, searchQuery);
        int height = CardItemVerticalPadding + GetLineHeight(cardDate, graphics);
        int availableLines = MaxCardLines;
        if (title.Length > 0)
        {
            height += GetLineHeight(cardTitle, graphics);
            availableLines--;
        }

        if (preview.Length == 0) return height;
        int lineHeight = GetLineHeight(font, graphics);
        int textWidth = Math.Max(1, width - CardItemHorizontalPadding);
        if (!placeholder)
        {
            int richHeight = previewRenderer.MeasureHeight(graphics, note, searchQuery, font, textWidth, lineHeight, availableLines);
            if (richHeight > 0) return height + richHeight;

            using var format = new StringFormat(StringFormatFlags.LineLimit) { Trimming = StringTrimming.EllipsisCharacter };
            graphics.MeasureString(preview, font, new SizeF(textWidth, lineHeight * availableLines), format, out _, out int lines);
            availableLines = Math.Clamp(lines, 1, availableLines);
        }
        else availableLines = 1;

        return height + lineHeight * availableLines;
    }

    private static void DrawSearchText(Graphics graphics, string text, string searchQuery, Color highlightColor,
        Rectangle bounds, Font font, Color foreground, bool singleLine)
    {
        if (text.Length == 0 || bounds.Width <= 0) return;

        using var format = new StringFormat(StringFormatFlags.LineLimit | (singleLine ? StringFormatFlags.NoWrap : 0))
        {
            Trimming = StringTrimming.EllipsisCharacter
        };

        if (searchQuery.Length > 0)
        {
            List<CharacterRange> matches = [];
            int start = 0;
            while (start < text.Length)
            {
                int index = NoteSearch.Find(text, searchQuery, start, out int length);
                if (index < 0) break;
                matches.Add(new CharacterRange(index, length));
                start = index + length;
            }

            using var highlight = new SolidBrush(highlightColor);
            // GDI+ accepts at most 32 measured character ranges at a time.
            foreach (var batch in matches.Chunk(32))
            {
                format.SetMeasurableCharacterRanges(batch);
                foreach (var region in graphics.MeasureCharacterRanges(text, font, bounds, format))
                {
                    using var measured = region;
                    measured.Intersect(bounds);
                    graphics.FillRegion(highlight, measured);
                }
            }
        }

        using var textBrush = new SolidBrush(foreground);
        graphics.DrawString(text, font, textBrush, bounds, format);
    }

    public void Dispose()
    {
        cardTitle.Dispose();
        cardDate.Dispose();
        previewRenderer.Dispose();
    }
}
