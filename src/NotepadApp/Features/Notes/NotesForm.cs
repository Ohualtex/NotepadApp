using System.Drawing.Drawing2D;
using System.Text.Json;
using Microsoft.Win32;

namespace NotepadApp;

internal sealed class NotesForm : ResizableNoteWindow
{
    private static readonly Padding WindowInsets = new(5, 0, 3, 5);
    private AppPreferences preferences = new();
    private string? lastNoteAccent;
    private NotesTheme theme = NotesTheme.Resolve(ThemePreference.Light);
    private readonly Control workspace;
    private readonly NotesSettingsView settings;
    private readonly NoteButton settingsButton = new() { AccessibleName = "Settings", Dock = DockStyle.Fill };
    private readonly NoteButton closeButton = new() { AccessibleName = "Close NotepadApp", Dock = DockStyle.Fill };
    private const int SearchBarHeight = 38;
    private readonly TableLayoutPanel searchRow = new()
    {
        Height = SearchBarHeight, MinimumSize = new Size(0, SearchBarHeight), Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1
    };
    private readonly Label searchHint = new() { Text = "Search notes", TextAlign = ContentAlignment.MiddleLeft };
    private readonly Font listHeading = new("Segoe UI", 14, FontStyle.Bold);
    private readonly ContextMenuStrip cardMenu = new();
    private const string OpenNoteActionText = "Open note";
    private const string CloseNoteActionText = "Close note";
    private readonly ToolStripMenuItem editorCardAction = new(OpenNoteActionText) { Padding = new Padding(8, 8, 12, 8) };
    private readonly ToolStripMenuItem exportCardAction = new("Export TXT") { Padding = new Padding(8, 8, 12, 8) };
    private readonly ToolStripMenuItem deleteCardAction = new("Delete note") { Padding = new Padding(8, 8, 12, 8) };
    private Note? cardMenuNote;
    private DeleteNoteDialog? pendingDeleteDialog;
    private readonly NoteStore store;
    private readonly NoteCardRenderer cardRenderer;
    private readonly System.Windows.Forms.Timer autoSave = new() { Interval = 700 };
    private readonly Dictionary<Guid, NoteEditorForm> editors = [];
    private readonly BufferedNoteList noteList = new()
    {
        Dock = DockStyle.Fill,
        AccessibleName = "Notes"
    };
    private readonly NoteButton add = new() { AccessibleName = "New note", Dock = DockStyle.Fill };
    private readonly NoteButton export = new() { Text = "Export all notes (.txt)", AutoSize = true, Enabled = false };
    private readonly TextBox search = new()
    {
        AccessibleName = "Search notes",
        BorderStyle = BorderStyle.None
    };
    private readonly NoteButton clearSearch = new()
    {
        AccessibleName = "Clear search", Size = new Size(SearchBarHeight, SearchBarHeight), Dock = DockStyle.Fill,
        Margin = Padding.Empty, FillCell = true, Visible = false
    };
    private readonly EmptyNotesView emptyNotes = new() { Visible = false };
    private readonly Label status = new() { Dock = DockStyle.Fill, AutoSize = true, Padding = new Padding(0, 8, 0, 0), Visible = false };
    private List<Note> notes = [];
    private bool dirty;
    private bool storageReady;
    private bool preferencesLoaded;
    private bool closingEditors;
    private string searchQuery = "";
    private int hoveredCard = -1;
    private bool cardPressed;
    private int measuredCardWidth;
    private bool pointerOverCards;

    protected override Padding ResizeInsets => WindowInsets;

    public NotesForm(NoteStore store)
    {
        this.store = store;
        cardRenderer = new NoteCardRenderer(noteList);
        Text = "NotepadApp";
        Font = new Font("Segoe UI", 10);

        Size = new Size(430, 760);
        MinimumSize = new Size(320, 360);
        StartPosition = FormStartPosition.CenterScreen;
        Padding = new Padding(0, 0, 0, WindowInsets.Bottom);
        DoubleBuffered = true;
        workspace = BuildWorkspace();
        settings = new NotesSettingsView(ShowNotes, Close, export,
            mode => ChangePreferences(preferences with { Theme = mode }),
            confirm => ChangePreferences(preferences with { ConfirmBeforeDeleting = confirm }))
        {
            Dock = DockStyle.Fill,
            Visible = false
        };
        Controls.Add(workspace);
        Controls.Add(settings);
        ConfigureCaption(settings.Caption, topResizeGrip: 5);
        settings.Body.Padding = new Padding(WindowInsets.Left, 0, WindowInsets.Right, 0);
        ConfigureResizeSurface(settings.Body);
        add.SetCenteredIcon(NoteButtonIcons.Add);
        settingsButton.SetCenteredIcon(PaintSettingsIcon);
        closeButton.SetCenteredIcon(NoteButtonIcons.Close);
        clearSearch.SetCenteredIcon((graphics, ink) => NoteButtonIcons.Close(graphics, ink, NoteButtonIcons.SearchControlOutlineWidth));
        settingsButton.Click += (_, _) => ShowSettings();
        closeButton.Click += (_, _) => Close();
        cardMenu.Items.AddRange([editorCardAction, exportCardAction, deleteCardAction]);
        editorCardAction.Click += (_, _) =>
        {
            if (editorCardAction.Tag is not Note note || !notes.Contains(note)) return;
            if (editorCardAction.Text == CloseNoteActionText)
            {
                if (editors.TryGetValue(note.Id, out var editor)) editor.Close();
            }
            else OpenEditor(note);
        };
        exportCardAction.Click += (_, _) =>
        {
            if (exportCardAction.Tag is Note note && notes.Contains(note)) ExportNote(note);
        };
        deleteCardAction.Click += (_, _) =>
        {
            if (deleteCardAction.Tag is Note note) DeleteNote(this, note);
        };
        cardMenu.Closed += (_, _) =>
        {
            if (cardMenuNote is not Note note) return;
            cardMenuNote = null;
            if (!noteList.IsDisposed) InvalidateCard(noteList.IndexOf(note));
        };
        LoadPreferences();
        if (preferences.ListWindowPlacement is { Width: > 0, Height: > 0 })
        {
            StartPosition = FormStartPosition.Manual;
            Load += (_, _) => RestoreWindowPlacement(preferences.ListWindowPlacement);
        }

        noteList.ClientSizeChanged += (_, _) => UpdateCardHeights();
        noteList.HandleCreated += (_, _) => UpdateCardHeights(force: true);
        noteList.MouseEnter += (_, _) => pointerOverCards = true;
        noteList.ViewportScrolled += (_, _) =>
        {
            if (pointerOverCards)
                SetCardHover(noteList.IndexFromPoint(noteList.PointToClient(Cursor.Position)), pressed: false);
        };
        noteList.DrawItem += DrawNoteCard;
        noteList.MouseMove += (_, args) => SetCardHover(noteList.IndexFromPoint(args.Location), (args.Button & MouseButtons.Left) != 0);
        noteList.MouseDown += (_, args) => SetCardHover(noteList.IndexFromPoint(args.Location), args.Button == MouseButtons.Left);
        noteList.MouseUp += (_, args) => SetCardHover(noteList.IndexFromPoint(args.Location), pressed: false);
        noteList.MouseLeave += (_, _) =>
        {
            pointerOverCards = false;
            SetCardHover(-1, pressed: false);
        };
        noteList.MouseClick += (_, args) =>
        {
            if (args.Button == MouseButtons.Left) OpenCardAt(args.Location);
        };
        noteList.NoteActivated += OpenEditor;
        search.TextChanged += (_, _) =>
        {
            searchQuery = search.Text.Trim();
            clearSearch.Visible = search.TextLength > 0;
            RefreshList(noteList.SelectedItem as Note, resetScroll: true);
        };
        clearSearch.Click += (_, _) =>
        {
            search.Clear();
            search.Focus();
        };
        autoSave.Tick += (_, _) => SaveNotes();
        Disposed += (_, _) =>
        {
            SystemEvents.UserPreferenceChanged -= SystemPreferenceChanged;
            autoSave.Dispose();
            listHeading.Dispose();
            cardRenderer.Dispose();
            editorCardAction.Image?.Dispose();
            exportCardAction.Image?.Dispose();
            deleteCardAction.Image?.Dispose();
            cardMenu.Dispose();
        };
        add.Click += (_, _) => AddNote();
        export.Click += (_, _) => ExportAllNotes();
        FormClosing += (_, args) =>
        {
            if (args.CloseReason == CloseReason.UserClosing && Visible && editors.Count > 0)
            {
                args.Cancel = true;
                SaveListWindowPlacement();
                Hide();
                return;
            }

            args.Cancel = !ResolveChanges() || !RememberWindowPlacements(notes, this);
            if (!args.Cancel && Visible) SaveListWindowPlacement();
        };
        FormClosed += (_, _) => CloseEditors();
        SystemEvents.UserPreferenceChanged += SystemPreferenceChanged;
        LoadNotes();
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        if (IsInteractiveResize && keyData == Keys.Escape) return base.ProcessCmdKey(ref message, keyData);
        if (keyData == (Keys.Control | Keys.F))
        {
            if (settings.Visible) ShowNotes();
            search.Focus();
            search.SelectAll();
            return true;
        }

        if (keyData == Keys.Escape && settings.Visible)
        {
            ShowNotes();
            return true;
        }

        if (keyData == Keys.Escape && search.Focused && search.TextLength > 0)
        {
            search.Clear();
            return true;
        }

        return base.ProcessCmdKey(ref message, keyData);
    }

    private static void PaintSettingsIcon(Graphics graphics, Color ink)
    {
        const int teeth = 8;
        var outline = new PointF[teeth * 4];

        for (int tooth = 0; tooth < teeth; tooth++)
        {
            float angle = tooth * 45 - 90;
            int point = tooth * 4;
            outline[point] = At(angle - 15, 7);
            outline[point + 1] = At(angle - 10, 9.4f);
            outline[point + 2] = At(angle + 10, 9.4f);
            outline[point + 3] = At(angle + 15, 7);
        }

        using var pen = new Pen(ink, NoteButtonIcons.OutlineWidth) { LineJoin = LineJoin.Round };
        graphics.DrawPolygon(pen, outline);
        const float opening = 3.3f;
        graphics.DrawEllipse(pen, -opening, -opening, opening * 2, opening * 2);

        static PointF At(float degrees, float radius)
        {
            float radians = degrees * MathF.PI / 180;
            return new PointF(MathF.Cos(radians) * radius, MathF.Sin(radians) * radius);
        }
    }


    private Control BuildWorkspace()
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        var heading = new Label { Text = "Notes", Font = listHeading, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(10 + WindowInsets.Left, 0, 10 + WindowInsets.Right, 0) };
        var header = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        header.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        header.Controls.Add(add, 0, 0);
        var caption = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        header.Controls.Add(caption, 1, 0);
        header.Controls.Add(settingsButton, 2, 0);
        header.Controls.Add(closeButton, 3, 0);
        ConfigureCaption(caption, topResizeGrip: 5);
        foreach (NoteButton button in new[] { add, settingsButton, closeButton })
        {
            button.Margin = Padding.Empty;
            button.FillCell = true;
        }
        layout.Controls.Add(header, 0, 0);
        layout.Controls.Add(heading, 0, 1);

        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        searchRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        searchRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var magnifier = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        var paintMagnifier = NoteButtonSurface.CenterIcon(magnifier, NoteButtonIcons.Search);
        magnifier.Paint += (_, args) => paintMagnifier(args.Graphics, theme.MutedInk);
        magnifier.Click += (_, _) => search.Focus();

        var searchInput = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        searchInput.Controls.Add(search);
        searchInput.Controls.Add(searchHint);
        searchHint.BringToFront();
        searchInput.Layout += (_, _) =>
        {
            int height = search.PreferredHeight;
            int top = (searchInput.ClientSize.Height - height) / 2;
            search.Bounds = searchHint.Bounds = new Rectangle(2, top, Math.Max(0, searchInput.ClientSize.Width - 6), height);
        };
        void UpdateSearchHint() => searchHint.Visible = search.TextLength == 0 && !search.Focused;
        search.TextChanged += (_, _) => UpdateSearchHint();
        search.GotFocus += (_, _) => UpdateSearchHint();
        search.LostFocus += (_, _) => UpdateSearchHint();
        searchHint.Click += (_, _) => search.Focus();
        searchRow.Controls.Add(magnifier, 0, 0);
        searchRow.Controls.Add(searchInput, 1, 0);
        searchRow.Controls.Add(clearSearch, 2, 0);
        searchRow.Margin = new Padding(10 + WindowInsets.Left, 10, 14 + WindowInsets.Right, 10);
        layout.Controls.Add(searchRow, 0, 2);

        var results = new Panel { Dock = DockStyle.Fill, Margin = new Padding(10 + WindowInsets.Left, 0, WindowInsets.Right, 0) };
        results.Controls.Add(noteList);
        results.Controls.Add(emptyNotes);
        layout.Controls.Add(results, 0, 3);
        status.Margin = new Padding(10 + WindowInsets.Left, 0, 10 + WindowInsets.Right, 10);
        layout.Controls.Add(status, 0, 4);
        ConfigureResizeSurface(layout);
        return layout;
    }

    private void ShowSettings()
    {
        workspace.Hide();
        settings.Show();
        settings.BringToFront();
        BringFrameToFront();
        ActiveControl = null;
    }

    private void ShowNotes()
    {
        settings.Hide();
        workspace.Show();
        ActiveControl = null;
    }

    private void LoadPreferences()
    {
        try
        {
            preferences = store.LoadPreferences();
            lastNoteAccent = StoredAccent(preferences.LastNoteAccent);
            preferencesLoaded = true;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            settings.SetNotice($"Could not load settings. {error.Message}");
        }

        ApplyTheme();
    }

    private void ChangePreferences(AppPreferences updated, bool applyTheme = true)
    {
        updated = updated with { LastNoteAccent = lastNoteAccent };
        if (preferences == updated) return;
        settings.SetNotice(null);
        try
        {
            store.SavePreferences(updated);
            preferences = updated;
            preferencesLoaded = true;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            settings.SetNotice($"Could not save settings. {error.Message}");
        }

        if (applyTheme) ApplyTheme();
    }

    private void SaveListWindowPlacement()
    {
        // Leave an unreadable settings file intact unless the user explicitly changes a preference.
        if (!preferencesLoaded) return;
        NoteWindowPlacement placement = GetWindowPlacement();
        var updated = preferences with { ListWindowPlacement = placement, LastNoteAccent = lastNoteAccent };
        if (updated == preferences) return;
        try
        {
            store.SavePreferences(updated);
            preferences = updated;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            string message = $"Could not save the notes list window position. {error.Message}";
            settings.SetNotice(message);
            SetStatus(message, showNotice: true);
        }
    }

    private void SystemPreferenceChanged(object? sender, UserPreferenceChangedEventArgs args)
    {
        if (!IsHandleCreated || Disposing || IsDisposed) return;
        BeginInvoke(() =>
        {
            if (!IsDisposed && preferences.Theme == ThemePreference.System) ApplyTheme();
        });
    }

    private void ApplyTheme()
    {
        theme = NotesTheme.Resolve(preferences.Theme);
        BackColor = workspace.BackColor = noteList.BackColor = theme.Surface;
        ForeColor = workspace.ForeColor = noteList.ForeColor = search.ForeColor = theme.Ink;
        search.BackColor = searchRow.BackColor = theme.Control;
        searchHint.ForeColor = theme.MutedInk;
        emptyNotes.ApplyTheme(theme);
        cardMenu.Renderer = new CardMenuRenderer(theme) { RoundedEdges = false };
        cardMenu.BackColor = theme.Surface;
        editorCardAction.ForeColor = exportCardAction.ForeColor = theme.Ink;
        deleteCardAction.ForeColor = theme.Surface.GetBrightness() < 0.5f
            ? Color.FromArgb(251, 177, 180)
            : Color.FromArgb(151, 49, 54);
        int iconSize = LogicalToDeviceUnits(20);
        cardMenu.ImageScalingSize = new Size(iconSize, iconSize);
        UpdateCardMenuIcon(editorCardAction,
            editorCardAction.Text == CloseNoteActionText ? NoteButtonIcons.CloseNote : NoteButtonIcons.OpenNote, iconSize);
        UpdateCardMenuIcon(exportCardAction, NoteButtonIcons.Export, iconSize);
        UpdateCardMenuIcon(deleteCardAction, NoteButtonIcons.Delete, iconSize);
        foreach (NoteButton button in new[] { add, settingsButton, closeButton })
            StyleHeaderButton(button, theme);
        StyleHeaderButton(clearSearch, theme);
        clearSearch.BackColor = theme.Control;
        searchRow.Invalidate(true);
        noteList.Invalidate();
        settings.Apply(theme, preferences);
        foreach (var editor in editors.Values) editor.ApplyTheme(theme);
    }

    internal static void StyleHeaderButton(NoteButton button, NotesTheme theme)
    {
        StyleButton(button);
        button.BackColor = theme.Surface;
        button.ForeColor = theme.Ink;
        button.FlatAppearance.MouseOverBackColor = theme.HeaderHover;
        button.FlatAppearance.MouseDownBackColor = theme.HeaderPressed;
        button.Padding = Padding.Empty;
    }

    internal static void StyleButton(ButtonBase button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = Color.FromArgb(67, 72, 83);
        button.FlatAppearance.MouseDownBackColor = Color.FromArgb(40, 44, 52);
        button.BackColor = Color.FromArgb(50, 55, 65);
        button.ForeColor = Color.WhiteSmoke;
        button.Padding = new Padding(8, 4, 8, 4);
    }

    private void SetCardHover(int index, bool pressed)
    {
        if (hoveredCard == index && cardPressed == pressed) return;
        int previous = hoveredCard;
        hoveredCard = index;
        cardPressed = pressed;
        InvalidateCard(previous);
        if (index != previous) InvalidateCard(index);
    }

    private void InvalidateCard(int index)
    {
        if (index >= 0 && index < noteList.Items.Count)
            noteList.Invalidate(noteList.GetItemRectangle(index));
    }

    private void OpenCardAt(Point point)
    {
        int index = noteList.IndexFromPoint(point);
        if (index < 0) return;

        var note = (Note)noteList.Items[index];
        Rectangle row = noteList.GetItemRectangle(index);
        using Graphics graphics = noteList.CreateGraphics();
        Rectangle actions = cardRenderer.GetActionsBounds(graphics, row);
        if (!actions.Contains(point))
        {
            OpenEditor(note);
            return;
        }

        cardMenuNote = note;
        editorCardAction.Tag = exportCardAction.Tag = deleteCardAction.Tag = note;
        bool isOpen = editors.ContainsKey(note.Id);
        string actionText = isOpen ? CloseNoteActionText : OpenNoteActionText;
        if (editorCardAction.Text != actionText)
        {
            editorCardAction.Text = actionText;
            UpdateCardMenuIcon(editorCardAction, isOpen ? NoteButtonIcons.CloseNote : NoteButtonIcons.OpenNote,
                cardMenu.ImageScalingSize.Width);
        }
        deleteCardAction.Enabled = storageReady;
        InvalidateCard(index);
        cardMenu.Show(noteList, new Point(actions.Right, actions.Bottom), ToolStripDropDownDirection.BelowLeft);
    }

    private void UpdateCardMenuIcon(ToolStripMenuItem item, Action<Graphics, Color> drawIcon, int size)
    {
        var image = new Bitmap(size, size);
        using (Graphics graphics = Graphics.FromImage(image))
            NoteButtonSurface.DrawCenteredIcon(graphics, new Rectangle(0, 0, size, size), DeviceDpi, drawIcon, item.ForeColor);

        Image? previous = item.Image;
        item.Image = image;
        previous?.Dispose();
    }

    private sealed class CardMenuRenderer(NotesTheme theme) : ToolStripProfessionalRenderer(new CardMenuColors(theme))
    {
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs args)
        {
            Rectangle bounds = args.TextRectangle;
            int opticalOffset = args.ToolStrip?.LogicalToDeviceUnits(2) ?? 2;
            args.TextRectangle = new Rectangle(bounds.X, -opticalOffset, bounds.Width, args.Item.Height);
            args.TextFormat |= TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
            base.OnRenderItemText(args);
        }
    }

    private sealed class CardMenuColors(NotesTheme theme) : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => theme.Surface;
        public override Color ImageMarginGradientBegin => theme.Surface;
        public override Color ImageMarginGradientMiddle => theme.Surface;
        public override Color ImageMarginGradientEnd => theme.Surface;
        public override Color MenuBorder => theme.HeaderPressed;
        public override Color MenuItemBorder => theme.HeaderHover;
        public override Color MenuItemSelected => theme.HeaderHover;
        public override Color MenuItemSelectedGradientBegin => theme.HeaderHover;
        public override Color MenuItemSelectedGradientEnd => theme.HeaderHover;
        public override Color MenuItemPressedGradientBegin => theme.HeaderPressed;
        public override Color MenuItemPressedGradientMiddle => theme.HeaderPressed;
        public override Color MenuItemPressedGradientEnd => theme.HeaderPressed;
    }

    private void DrawNoteCard(object? sender, DrawItemEventArgs args)
    {
        if (args.Index < 0 || args.Index >= noteList.Items.Count) return;
        Note note = noteList.Items[args.Index];
        cardRenderer.Draw(args, note, theme, searchQuery, hoveredCard == args.Index, cardPressed,
            ReferenceEquals(cardMenuNote, note));
    }

    private int[] MeasureCardHeights(IReadOnlyList<Note> visible)
    {
        measuredCardWidth = noteList.CardWidth;
        using Graphics graphics = noteList.CreateGraphics();
        var heights = new int[visible.Count];
        for (int index = 0; index < visible.Count; index++)
            heights[index] = cardRenderer.MeasureHeight(graphics, visible[index], measuredCardWidth, searchQuery);
        return heights;
    }

    private void UpdateCardHeights(bool force = false)
    {
        if (!noteList.IsHandleCreated || noteList.Items.Count == 0 || (!force && measuredCardWidth == noteList.CardWidth)) return;
        noteList.SetHeights(MeasureCardHeights(noteList.Items), preserveViewport: true);
    }

    private void LoadNotes()
    {
        autoSave.Stop();
        try
        {
            var loaded = store.Load();
            CloseEditors();
            notes = loaded;
            storageReady = true;
            dirty = false;
            RefreshList(notes.FirstOrDefault());
            SetStatus(notes.Count == 0 ? "No saved notes. Select New note to begin." : $"Loaded {notes.Count} notes.");
        }
        catch (Exception error) when (IsStorageError(error))
        {
            storageReady = false;
            SetStatus($"Could not load notes. {error.Message} Fix the file and reopen NotepadApp.", showNotice: true);
        }
    }

    private void RefreshList(Note? selection, bool resetScroll = false)
    {
        cardMenu.Close();
        int offset = resetScroll ? 0 : noteList.ScrollOffset;
        SetCardHover(-1, pressed: false);
        var visibleNotes = notes.Where(note => NoteSearch.Matches(note, searchQuery))
            .OrderByDescending(note => note.UpdatedAt).ToArray();
        Note? selected = visibleNotes.Contains(selection) ? selection : visibleNotes.FirstOrDefault();

        noteList.SetCards(visibleNotes, MeasureCardHeights(visibleNotes), selected, offset);
        export.Enabled = notes.Count > 0;
        noteList.Visible = visibleNotes.Length > 0;
        emptyNotes.SetSearchActive(searchQuery.Length > 0);
        emptyNotes.Visible = visibleNotes.Length == 0;
    }

    private void OpenEditor(Note note)
    {
        if (editors.TryGetValue(note.Id, out var existing))
        {
            if (existing.WindowState == FormWindowState.Minimized) existing.WindowState = FormWindowState.Normal;
            existing.Activate();
            return;
        }

        var editor = new NoteEditorForm(note, theme, EditNote, DeleteNote, ChangeNoteAccent, AddNote, BringUpNotes);
        editors.Add(note.Id, editor);
        editor.Activated += (_, _) =>
        {
            if (!closingEditors) RememberNoteAccent(note);
        };
        editor.FormClosing += (_, args) =>
        {
            if (!closingEditors && notes.Contains(note))
                args.Cancel = !RememberWindowPlacements([note], editor);
        };
        editor.FormClosed += (_, _) => EditorClosed(note.Id);
        editor.SetAvailability(storageReady);
        editor.SetStatus(status.Text);
        editor.Show();
    }

    private void EditorClosed(Guid id)
    {
        editors.Remove(id);
        if (closingEditors || Visible || editors.Count > 0) return;

        // Wait until any action that closed the editor, such as deleting its note, has finished.
        BeginInvoke(() =>
        {
            if (IsDisposed || Visible || editors.Count > 0) return;

            if (SaveNotes())
            {
                Close();
            }
            else
            {
                BringUpNotes();
            }
        });
    }

    private void BringUpNotes()
    {
        ShowNotes();
        Show();
        Activate();
    }

    private void CloseEditors()
    {
        // The list saves the open windows together before reload or exit.
        closingEditors = true;
        try
        {
            foreach (var editor in editors.Values.ToArray()) editor.Close();
        }
        finally
        {
            closingEditors = false;
        }
    }

    private bool RememberWindowPlacements(IEnumerable<Note> candidates, IWin32Window owner)
    {
        var placements = new Dictionary<Guid, NoteWindowPlacement>();
        foreach (var note in candidates)
        {
            if (!editors.TryGetValue(note.Id, out var editor)) continue;
            NoteWindowPlacement placement = editor.GetWindowPlacement();
            if (placement != note.WindowPlacement) placements.Add(note.Id, placement);
        }

        if (placements.Count == 0) return true;

        try
        {
            if (storageReady) store.SaveWindowPlacements(placements);
            foreach (var note in candidates)
            {
                if (placements.TryGetValue(note.Id, out var placement)) note.WindowPlacement = placement;
            }

            return true;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            return MessageBox.Show(owner, $"Could not save note window positions. {error.Message}\n\nContinue without saving the positions?",
                "Window positions", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }
    }

    private void AddNote()
    {
        search.Clear();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var note = new Note { CreatedAt = now, UpdatedAt = now, Accent = lastNoteAccent };
        notes.Insert(0, note);
        RefreshList(note);
        noteList.ScrollTo(0);
        SetDirty();
        OpenEditor(note);
    }

    private void EditNote(Note note, string content, string? richText)
    {
        if (note.Content == content && note.RichText == richText) return;
        note.Content = content;
        note.RichText = richText;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        note.UpdatedAt = now < note.CreatedAt ? note.CreatedAt : now;
        int index = noteList.IndexOf(note);
        if ((index >= 0) != NoteSearch.Matches(note, searchQuery))
        {
            RefreshList(noteList.SelectedItem as Note);
        }
        else if (index >= 0)
        {
            if (index > 0 && ((Note)noteList.Items[index - 1]).UpdatedAt < note.UpdatedAt)
            {
                RefreshList(noteList.SelectedItem as Note);
            }
            else
            {
                using Graphics graphics = noteList.CreateGraphics();
                noteList.SetRowHeight(index, cardRenderer.MeasureHeight(graphics, note, noteList.CardWidth, searchQuery));
                noteList.Invalidate();
            }
        }
        SetDirty();
    }

    private static string? StoredAccent(string? accent)
    {
        string id = NotePalette.Resolve(accent).Id;
        return id == NotePalette.DefaultId ? null : id;
    }

    private void RememberNoteAccent(Note note)
    {
        lastNoteAccent = StoredAccent(note.Accent);
        if (preferencesLoaded) ChangePreferences(preferences, applyTheme: false);
    }

    private void ChangeNoteAccent(Note note, string accentId)
    {
        if (NotePalette.Resolve(note.Accent).Id == accentId) return;

        note.Accent = StoredAccent(accentId);
        RememberNoteAccent(note);
        noteList.Invalidate();
        SetDirty();
    }

    private void DeleteNote(Form owner, Note note)
    {
        if (!storageReady || !notes.Contains(note)) return;
        if (pendingDeleteDialog is not null)
        {
            pendingDeleteDialog.Activate();
            return;
        }

        bool isEmpty = string.IsNullOrWhiteSpace(note.Title) && string.IsNullOrWhiteSpace(note.Content) &&
            !NoteImage.ContainsPicture(note.RichText);
        if (isEmpty || !preferences.ConfirmBeforeDeleting)
        {
            RemoveNote(note);
            return;
        }

        var dialog = new DeleteNoteDialog(owner, theme);
        pendingDeleteDialog = dialog;
        dialog.FormClosed += (_, _) =>
        {
            pendingDeleteDialog = null;
            if (!dialog.Confirmed || Disposing || IsDisposed || !storageReady || !notes.Contains(note)) return;
            if (dialog.SkipConfirmation)
                ChangePreferences(preferences with { ConfirmBeforeDeleting = false });
            RemoveNote(note);
        };
        try
        {
            dialog.ShowDimmed(owner);
        }
        catch
        {
            pendingDeleteDialog = null;
            dialog.Dispose();
            throw;
        }
    }

    private void RemoveNote(Note note)
    {
        int index = notes.IndexOf(note);
        notes.RemoveAt(index);
        if (editors.TryGetValue(note.Id, out var editor)) editor.Close();
        RefreshList(notes.Count == 0 ? null : notes[Math.Min(index, notes.Count - 1)]);
        SetDirty();
    }

    private void SetDirty()
    {
        dirty = true;
        autoSave.Stop();
        if (storageReady) autoSave.Start();
        SetStatus("Unsaved changes");
    }

    private void SetStatus(string message, bool showNotice = false)
    {
        status.Text = message;
        status.Visible = showNotice;
        add.Enabled = storageReady;
        foreach (var editor in editors.Values)
        {
            editor.SetAvailability(storageReady);
            editor.SetStatus(message);
        }
    }

    private bool SaveNotes()
    {
        autoSave.Stop();
        if (!dirty) return true;
        if (!storageReady) return false;
        try
        {
            store.Save(notes);
            dirty = false;
            SetStatus($"Saved {notes.Count} notes.");
            return true;
        }
        catch (Exception error) when (IsStorageError(error))
        {
            SetStatus($"Could not save notes. {error.Message}", showNotice: true);
            return false;
        }
    }

    private bool ResolveChanges()
    {
        if (SaveNotes()) return true;

        return MessageBox.Show(this, "The changes could not be saved. Continue without saving?",
            "Unsaved changes", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
    }

    private static SaveFileDialog CreateTextExportDialog(string title, string fileName) => new()
    {
        Title = title,
        Filter = "Text files (*.txt)|*.txt",
        DefaultExt = "txt",
        AddExtension = true,
        FileName = fileName
    };

    private void ExportNote(Note note)
    {
        using var dialog = CreateTextExportDialog("Export note", "Note.txt");
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            NoteStore.ExportNote(note, dialog.FileName);
        }
        catch (Exception error) when (IsStorageError(error))
        {
            SetStatus($"Could not export the note. {error.Message}", showNotice: true);
        }
    }

    private void ExportAllNotes()
    {
        if (notes.Count == 0) return;

        using var dialog = CreateTextExportDialog("Export all notes", "NotepadApp-notes.txt");
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            NoteStore.Export(notes, dialog.FileName);
            settings.SetNotice($"Exported {notes.Count} notes to {Path.GetFileName(dialog.FileName)}.");
        }
        catch (Exception error) when (IsStorageError(error))
        {
            settings.SetNotice($"Could not export notes. {error.Message}");
        }
    }

    private static bool IsStorageError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException or InvalidDataException;
}
