namespace NotepadApp;

internal sealed class NoteFormattingToolbar : FlowLayoutPanel
{
    private const int FormatToolWidth = 44;
    internal const int BarHeight = 44;
    private const int Inset = 5;
    internal const int ReservedHeight = BarHeight - Inset;

    private readonly RichTextBox content;
    private readonly ToolTip formatToolTip = new();
    private readonly Dictionary<FontStyle, CheckBox> styleButtons = [];
    private readonly NoteToggleButton bullets = CreateFormatButton("", "Bulleted list");
    private readonly NoteButton insertImage = new() { AccessibleName = "Insert image" };
    private Color separatorColor;

    public NoteFormattingToolbar(RichTextBox content, FontFamily fontFamily, Action updateContent, Action chooseImage)
    {
        this.content = content;
        Visible = false;
        Margin = Padding.Empty;
        WrapContents = false;
        Padding = new Padding(0, Inset, 0, Inset);
        ConfigureButtons(fontFamily, updateContent, chooseImage);
    }

    internal void ApplyTheme(NotesTheme theme, Color paper, Color contrast)
    {
        BackColor = paper;
        separatorColor = NoteButtonSurface.Blend(paper, theme.MutedInk, 13);
        Color toolInk = NoteButtonSurface.Blend(theme.MutedInk, paper, 13);
        foreach (ButtonBase button in Controls)
        {
            button.BackColor = paper;
            button.ForeColor = toolInk;
            button.FlatAppearance.MouseOverBackColor = NoteButtonSurface.Blend(paper, contrast, 8);
            button.FlatAppearance.MouseDownBackColor = NoteButtonSurface.Blend(paper, contrast, 14);
            button.FlatAppearance.CheckedBackColor = NoteButtonSurface.Blend(paper, contrast, 19);
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs args)
    {
        base.OnPaint(args);
        using var separator = new SolidBrush(separatorColor);
        args.Graphics.FillRectangle(separator, 0, 0, ClientSize.Width, 1);
    }

    private static NoteToggleButton CreateFormatButton(string label, string accessibleName) => new()
    {
        Text = label,
        AccessibleName = accessibleName,
        Appearance = Appearance.Button,
        AutoCheck = false,
        AutoSize = true,
        TextAlign = ContentAlignment.MiddleCenter
    };

    private void ConfigureButtons(FontFamily fontFamily, Action updateContent, Action chooseImage)
    {
        var styles = new[] {
            (FontStyle.Bold, "B", "Bold"), (FontStyle.Italic, "I", "Italic"),
            (FontStyle.Underline, "U", "Underline"), (FontStyle.Strikeout, "ab", "Strikethrough")
        };

        foreach (var (style, label, description) in styles)
        {
            var button = CreateFormatButton(label, description);
            var font = new Font(fontFamily, 11, style);
            button.Font = font;
            button.Disposed += (_, _) => font.Dispose();
            button.Click += (_, _) =>
            {
                content.Focus();
                RichTextFormatting.ToggleStyle(content, style);
                updateContent();
                UpdateFormatState();
            };
            styleButtons.Add(style, button);
            Controls.Add(button);
        }

        bullets.Click += (_, _) =>
        {
            content.Focus();
            content.SelectionBullet = !content.SelectionBullet;
            updateContent();
            UpdateFormatState();
        };
        Controls.Add(bullets);
        foreach (NoteToggleButton button in Controls)
        {
            ConfigureToolCell(button);
            button.FillCell = true;
        }

        bullets.SetCenteredIcon((graphics, ink) =>
        {
            using var brush = new SolidBrush(ink);
            using var pen = new Pen(ink, 1.2f);
            for (int y = -6; y <= 6; y += 4)
            {
                graphics.FillEllipse(brush, -8, y - 1, 2, 2);
                graphics.DrawLine(pen, -3, y, 8, y);
            }
        });

        ConfigureToolCell(insertImage);
        insertImage.FillCell = true;
        insertImage.SetCenteredIcon((graphics, ink) =>
        {
            using var pen = new Pen(ink, 1.2f);
            graphics.DrawRectangle(pen, -8, -6, 16, 12);
            graphics.DrawEllipse(pen, 2, -4, 2, 2);
            graphics.DrawLines(pen,
            [
                new Point(-7, 4), new Point(-3, -1), new Point(1, 3), new Point(4, 0), new Point(7, 4)
            ]);
        });
        insertImage.Click += (_, _) => chooseImage();
        Controls.Add(insertImage);
    }

    private void ConfigureToolCell(ButtonBase button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.AutoSize = false;
        button.Size = new Size(FormatToolWidth, BarHeight - 2 * Inset);
        button.Margin = Padding.Empty;
        button.Padding = Padding.Empty;
        formatToolTip.SetToolTip(button, button.AccessibleName);
    }

    internal void UpdateFormatState()
    {
        FontStyle activeStyles = RichTextFormatting.GetActiveStyles(content);
        foreach (var (style, button) in styleButtons)
            button.Checked = (activeStyles & style) != 0;

        bullets.Checked = content.SelectionBullet;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) formatToolTip.Dispose();
        base.Dispose(disposing);
    }
}
