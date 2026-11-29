using System.Runtime.InteropServices;

namespace NotepadApp;

internal sealed class NoteEditorForm : ResizableNoteWindow
{
    private readonly RichTextBox content = new()
    {
        Dock = DockStyle.Fill,
        AccessibleName = "Note content",
        DetectUrls = false,
        HideSelection = false,
        BorderStyle = BorderStyle.None
    };
    private readonly Note note;
    private NotesTheme theme;
    private bool changingAppearance;
    private bool chromeVisible;
    private Color paper;
    private Color chrome;
    private const int HeaderHeight = 40;
    private const int TopResizeGrip = 5;
    private const int HeaderStep = 5;
    private int visibleHeaderHeight;
    private readonly System.Windows.Forms.Timer headerTimer = new() { Interval = 15 };
    private readonly BufferedPanel headerViewport = new() { Visible = false, Margin = Padding.Empty };
    private readonly TableLayoutPanel header = new() { ColumnCount = 4, RowCount = 1, Margin = Padding.Empty };
    private readonly Label contentHint = new() { Text = "Write a note…", AutoSize = true, Location = new Point(12, 6), Visible = false };
    private readonly Label status = new() { Dock = DockStyle.Fill, AutoSize = true, Visible = false };
    private readonly BufferedPanel writingArea = new() { Dock = DockStyle.Fill, Margin = Padding.Empty, Padding = new Padding(12, 6, 9, 4) };
    private readonly BufferedPanel drawerViewport = new() { Visible = false };
    private readonly NoteOptionsPanel drawer;
    private readonly System.Windows.Forms.Timer drawerTimer = new() { Interval = 15 };
    private bool drawerOpen;
    private int visibleDrawerHeight;
    private readonly NoteButton newNote = new() { AccessibleName = "New note", Dock = DockStyle.Fill };
    private readonly NoteButton options = new() { AccessibleName = "Note options", Dock = DockStyle.Fill };
    private readonly NoteButton close = new() { AccessibleName = "Close note", Dock = DockStyle.Fill };
    private readonly NoteFormattingToolbar formatTools;

    // Rich Edit paints itself. Buffer the surrounding panels without buffering the whole editor window.
    private sealed class BufferedPanel : Panel
    {
        public BufferedPanel() => DoubleBuffered = true;
    }

    public NoteEditorForm(Note note, NotesTheme theme, Action<Note, string, string?> edit,
        Action<NoteEditorForm, Note> deleteNote, Action<Note, string> changeAccent,
        Action addNote, Action showNotes)
    {
        this.note = note;
        this.theme = theme;
        Text = note.DisplayTitle;
        ClientSize = new Size(390, 350);
        MinimumSize = new Size(305, 240);
        StartPosition = note.WindowPlacement is { Width: > 0, Height: > 0 }
            ? FormStartPosition.Manual
            : FormStartPosition.WindowsDefaultLocation;
        Load += (_, _) => RestoreWindowPlacement(note.WindowPlacement);
        Font = new Font("Segoe UI", 10);

        drawer = new NoteOptionsPanel(
            accent =>
            {
                changeAccent(note, accent);
                ApplyTheme(this.theme);
            },
            () =>
            {
                CloseDrawer();
                showNotes();
            },

            () =>
            {
                CloseDrawer();
                deleteNote(this, note);
            });
        drawer.SetDates(note);
        formatTools = new NoteFormattingToolbar(content, Font.FontFamily, UpdateContent, () => ChooseImage(UpdateContent));
        Controls.Add(BuildWorkspace());
        headerViewport.Controls.Add(header);
        Controls.Add(headerViewport);
        Controls.Add(formatTools);
        formatTools.BringToFront();
        headerViewport.BringToFront();
        drawerViewport.Controls.Add(drawer);
        Controls.Add(drawerViewport);
        drawerTimer.Tick += (_, _) => AdvanceDrawer();
        ConfigureResizeSurface(formatTools);
        Resize += (_, _) => PositionToolbars();
        headerTimer.Tick += (_, _) => AdvanceHeader();
        PositionToolbars();
        // Adding the editor to the form applies its inherited font before RTF is loaded.
        LoadContent(note);
        ApplyTheme(theme);
        SetChromeVisible(false);
        ActiveControl = content;
        Shown += (_, _) => content.Focus();
        Activated += (_, _) => SetChromeVisible(true);
        Deactivate += (_, _) => SetChromeVisible(false);
        contentHint.Click += (_, _) => content.Focus();

        void UpdateNote(string plainText, string? richText)
        {
            edit(note, plainText, richText);
            Text = note.DisplayTitle;
            drawer.SetDates(note);
        }

        void UpdateContent()
        {
            string? richText = content.Rtf;
            bool hasImage = NoteImage.ContainsPicture(richText);
            string plainText = NoteRichContent.PlainText(content, hasImage);
            UpdateNote(plainText, plainText.Length > 0 || hasImage ? richText : null);
        }

        content.TextChanged += (_, _) =>
        {
            UpdateContentHint();
            if (!changingAppearance) UpdateContent();
        };
        content.GotFocus += (_, _) => UpdateContentHint();
        content.LostFocus += (_, _) => UpdateContentHint();
        content.SelectionChanged += (_, _) => formatTools.UpdateFormatState();
        formatTools.UpdateFormatState();
        options.Click += (_, _) => ToggleDrawer();
        content.MouseDown += (_, _) => CloseDrawer();
        contentHint.MouseDown += (_, _) => CloseDrawer();

        newNote.Click += (_, _) => addNote();
        close.Click += (_, _) => Close();
        ApplyTheme(theme);
        Disposed += (_, _) =>
        {
            headerTimer.Dispose();
            drawerTimer.Dispose();
        };
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        if (IsInteractiveResize && keyData == Keys.Escape) return base.ProcessCmdKey(ref message, keyData);
        if (keyData == Keys.Escape && drawerOpen)
        {
            CloseDrawer();
            return true;
        }

        return base.ProcessCmdKey(ref message, keyData);
    }

    private void ToggleDrawer()
    {
        if (drawerOpen)
        {
            CloseDrawer();
            return;
        }

        drawerOpen = true;
        LayoutDrawer();
        drawerViewport.Show();
        drawerViewport.BringToFront();
        BringFrameToFront();
        formatTools.Enabled = false;
        drawerTimer.Start();
    }

    private void CloseDrawer(bool restoreFocus = true)
    {
        if (!drawerOpen) return;
        drawerOpen = false;
        formatTools.Enabled = content.Enabled;
        if (restoreFocus) content.Focus();
        drawerTimer.Start();
    }

    private void AdvanceDrawer()
    {
        int target = drawerOpen ? drawer.Height : 0;
        int step = Math.Max(1, (drawer.Height + 8) / 9);
        visibleDrawerHeight += Math.Clamp(target - visibleDrawerHeight, -step, step);
        PositionDrawer();
        if (visibleDrawerHeight != target) return;

        drawerTimer.Stop();
        if (drawerOpen) drawer.FocusSelection();
        else drawerViewport.Hide();
    }

    private void LayoutDrawer()
    {
        bool fullyOpen = drawerOpen && drawerViewport.Visible && visibleDrawerHeight == drawer.Height;
        Rectangle frame = BorderInterior;
        drawer.FitTo(new Size(frame.Width, Math.Max(0, frame.Height - NoteFormattingToolbar.BarHeight)));
        visibleDrawerHeight = fullyOpen ? drawer.Height : Math.Min(visibleDrawerHeight, drawer.Height);
        PositionDrawer();
    }

    private void PositionDrawer()
    {
        Rectangle frame = BorderInterior;
        drawer.Top = visibleDrawerHeight - drawer.Height;
        drawerViewport.Bounds = new Rectangle(frame.Left, frame.Top, frame.Width, visibleDrawerHeight);
    }

    private void SetChromeVisible(bool visible)
    {
        chromeVisible = visible;
        formatTools.Visible = visible;
        if (!visible) CloseDrawer(restoreFocus: false);
        if (visible) headerViewport.Show();
        if (visibleHeaderHeight != (visible ? HeaderHeight : 0)) headerTimer.Start();
        UpdateContentHint();
        PaintChrome();
    }

    private void AdvanceHeader()
    {
        int target = chromeVisible ? HeaderHeight : 0;
        int distance = target - visibleHeaderHeight;
        visibleHeaderHeight += Math.Clamp(distance, -HeaderStep, HeaderStep);
        PositionHeader();
        if (visibleHeaderHeight == target)
        {
            headerTimer.Stop();
            if (!chromeVisible) headerViewport.Hide();
        }
    }

    private void PositionToolbars()
    {
        PositionHeader();
        Rectangle frame = BorderInterior;
        formatTools.Bounds = new Rectangle(frame.Left, frame.Bottom - NoteFormattingToolbar.BarHeight, frame.Width, NoteFormattingToolbar.BarHeight);
        if (drawerViewport.Visible) LayoutDrawer();
    }

    private void PositionHeader()
    {
        Rectangle frame = BorderInterior;
        headerViewport.Bounds = new Rectangle(frame.Left, frame.Top, frame.Width, HeaderHeight);
        header.Bounds = new Rectangle(0, visibleHeaderHeight - HeaderHeight, headerViewport.Width, HeaderHeight);
    }

    private void UpdateContentHint() => contentHint.Visible = chromeVisible && !content.Focused && content.TextLength == 0;

    public void ApplyTheme(NotesTheme updatedTheme)
    {
        bool inkChanged = content.ForeColor != updatedTheme.Ink;
        theme = updatedTheme;
        Color accent = NotePalette.Resolve(note.Accent).Color;
        paper = theme.NotePaper(accent, selected: false);
        chrome = theme.NotePaper(accent, selected: true);
        BackColor = content.BackColor = paper;
        status.ForeColor = contentHint.ForeColor = theme.MutedInk;

        if (inkChanged)
        {
            changingAppearance = true;
            try
            {
                int start = content.SelectionStart;
                int length = content.SelectionLength;
                content.ForeColor = theme.Ink;
                content.SelectAll();
                content.SelectionColor = theme.Ink;
                content.Select(start, length);
            }
            finally
            {
                changingAppearance = false;
            }
        }

        drawerViewport.BackColor = theme.Surface;
        drawer.Apply(theme, note.Accent);
        PaintChrome();
    }

    private void PaintChrome()
    {
        headerViewport.BackColor = paper;
        header.BackColor = chrome;
        Color contrast = chrome.GetBrightness() < 0.5f ? Color.White : Color.Black;
        Color hover = NoteButtonSurface.Blend(chrome, contrast, 10);
        Color pressed = NoteButtonSurface.Blend(chrome, contrast, 17);
        formatTools.ApplyTheme(theme, paper, contrast);

        foreach (NoteButton button in new[] { newNote, options, close })
        {
            button.BackColor = chrome;
            button.ForeColor = theme.Ink;
            button.FlatAppearance.MouseOverBackColor = hover;
            button.FlatAppearance.MouseDownBackColor = pressed;
        }
    }

    private void LoadContent(Note note)
    {
        if (!NoteRichContent.TryLoad(content, note, note.RichText)) content.Text = note.Content;
    }

    private void ChooseImage(Action updateContent)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Insert image",
            Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp;*.gif)|*.png;*.jpg;*.jpeg;*.bmp;*.gif"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            using var file = dialog.OpenFile();
            InsertImage(file);
            updateContent();
            formatTools.UpdateFormatState();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException or ExternalException or OutOfMemoryException)
        {
            SetStatus($"Could not insert image. {error.Message}");
        }
    }

    private void InsertImage(Stream image)
    {
        var available = new Size(Math.Max(1, content.ClientSize.Width - 16), Math.Max(1, content.ClientSize.Height - 16));
        string picture = NoteImage.CreateRtf(image, available, content.DeviceDpi);
        content.Focus();
        content.SelectedRtf = picture;
    }

    private Control BuildWorkspace()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, HeaderHeight - TopResizeGrip));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, NoteFormattingToolbar.ReservedHeight));

        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, HeaderHeight));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, HeaderHeight));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, HeaderHeight));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var caption = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        ConfigureCaption(caption, topResizeGrip: TopResizeGrip);
        newNote.SetCenteredIcon(NoteButtonIcons.Add);
        options.SetCenteredIcon(NoteButtonIcons.More);
        close.SetCenteredIcon(NoteButtonIcons.Close);
        header.Controls.Add(newNote, 0, 0);
        header.Controls.Add(caption, 1, 0);
        header.Controls.Add(options, 2, 0);
        header.Controls.Add(close, 3, 0);
        foreach (NoteButton button in new[] { newNote, options, close })
        {
            NotesForm.StyleButton(button);
            button.Margin = Padding.Empty;
            button.Padding = Padding.Empty;
            button.FillCell = true;
        }


        content.Margin = Padding.Empty;
        writingArea.Controls.Add(content);
        writingArea.Controls.Add(contentHint);
        contentHint.BringToFront();
        layout.Controls.Add(writingArea, 0, 1);
        layout.Controls.Add(status, 0, 2);
        return layout;
    }

    public void SetAvailability(bool storageReady)
    {
        content.Enabled = newNote.Enabled = storageReady;
        formatTools.Enabled = storageReady && !drawerOpen;
        drawer.SetAvailability(storageReady);
    }

    public void SetStatus(string message)
    {
        status.Text = message;
        status.Visible = message.StartsWith("Could not ", StringComparison.Ordinal);
    }
}
