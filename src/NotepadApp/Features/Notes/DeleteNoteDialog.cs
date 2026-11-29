namespace NotepadApp;

internal sealed class DeleteNoteDialog : Form, IMessageFilter
{
    private readonly ConfirmationCheckBox skipConfirmation = new()
    {
        Text = "Don't ask again",
        Dock = DockStyle.Fill,
        Margin = Padding.Empty
    };

    private OwnerShade? shade;

    internal bool Confirmed { get; private set; }
    internal bool SkipConfirmation => skipConfirmation.Checked;

    internal DeleteNoteDialog(Form owner, NotesTheme theme)
    {
        int Scale(int value) => owner.LogicalToDeviceUnits(value);

        Text = "Delete note";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        var boldFont = new Font(owner.Font, owner.Font.Style | FontStyle.Bold);
        Font = boldFont;
        Disposed += (_, _) => boldFont.Dispose();
        BackColor = theme.Surface;
        ForeColor = theme.Ink;
        const string prompt = "Delete this note?";
        const int border = 2;
        int buttonGap = Scale(8);
        int preferredButtonWidth = Scale(80);
        int minimumButtonWidth = TextRenderer.MeasureText("Delete", boldFont).Width + Scale(8);
        int textWidth = Math.Max(TextRenderer.MeasureText(prompt, boldFont).Width,
            TextRenderer.MeasureText(skipConfirmation.Text, boldFont).Width + Scale(32));
        int minimumContentWidth = Math.Max(textWidth, 2 * minimumButtonWidth + buttonGap);
        int minimumInset = Scale(8);
        // Keep both actions readable when a small post-it uses a large display scale.
        int width = Math.Max(minimumContentWidth + 2 * minimumInset + border,
            Math.Min(Scale(276), owner.ClientSize.Width - Scale(16)));
        int horizontalInset = Math.Clamp((width - border - Math.Max(textWidth, 2 * preferredButtonWidth + buttonGap)) / 2,
            minimumInset, Scale(20));
        int buttonWidth = Math.Min(preferredButtonWidth, (width - border - 2 * horizontalInset - buttonGap) / 2);
        buttonWidth = Math.Max(minimumButtonWidth, buttonWidth);

        int actionHeight = Scale(32);
        int promptHeight = Scale(32);
        int checkBoxHeight = Scale(34);
        int minimumHeight = promptHeight + checkBoxHeight + actionHeight + border + 2 * Scale(6);
        int height = Math.Max(minimumHeight, Math.Min(Scale(154), owner.ClientSize.Height - Scale(16)));
        int verticalInset = Math.Min(Scale(16), (height - promptHeight - checkBoxHeight - actionHeight - border) / 2);
        ClientSize = new Size(width, height);
        Padding = new Padding(1);

        var contents = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(horizontalInset, verticalInset, horizontalInset, verticalInset),
            Margin = Padding.Empty
        };
        contents.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        contents.RowStyles.Add(new RowStyle(SizeType.Absolute, promptHeight));
        contents.RowStyles.Add(new RowStyle(SizeType.Absolute, checkBoxHeight));
        contents.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        contents.Controls.Add(new Label
        {
            Text = prompt,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        }, 0, 0);
        contents.Controls.Add(skipConfirmation, 0, 1);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = actionHeight,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = Padding.Empty
        };
        var keep = new NoteButton
        {
            Text = "Keep",
            Size = new Size(buttonWidth, actionHeight),
            Margin = Padding.Empty,
            FillCell = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = theme.Control,
            ForeColor = theme.Ink
        };
        keep.FlatAppearance.BorderSize = 0;
        keep.FlatAppearance.MouseOverBackColor = theme.HeaderPressed;
        keep.FlatAppearance.MouseDownBackColor = theme.HeaderPressed;
        var delete = new NoteButton
        {
            Text = "Delete",
            Size = keep.Size,
            Margin = new Padding(0, 0, buttonGap, 0),
            FillCell = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(178, 34, 52),
            ForeColor = Color.White
        };
        delete.FlatAppearance.BorderSize = 0;
        delete.FlatAppearance.MouseOverBackColor = Color.FromArgb(153, 29, 44);
        delete.FlatAppearance.MouseDownBackColor = Color.FromArgb(124, 24, 37);
        keep.Click += (_, _) => Close();
        delete.Click += (_, _) =>
        {
            Confirmed = true;
            Close();
        };
        actions.Controls.Add(keep);
        actions.Controls.Add(delete);
        contents.Controls.Add(actions, 0, 2);
        Controls.Add(contents);
        AcceptButton = keep;
        CancelButton = keep;
        ActiveControl = keep;
    }

    internal void ShowDimmed(Form owner)
    {
        Rectangle workingArea = Screen.FromControl(owner).WorkingArea;
        Location = new Point(
            Math.Clamp(owner.Left + (owner.Width - Width) / 2, workingArea.Left, Math.Max(workingArea.Left, workingArea.Right - Width)),
            Math.Clamp(owner.Top + (owner.Height - Height) / 2, workingArea.Top, Math.Max(workingArea.Top, workingArea.Bottom - Height)));
        shade = new OwnerShade(owner);
        shade.Show(owner);
        Application.AddMessageFilter(this);
        Show(owner);
    }

    bool IMessageFilter.PreFilterMessage(ref Message message)
    {
        const int leftDown = 0x0201;
        const int rightDown = 0x0204;
        const int middleDown = 0x0207;
        const int frameLeftDown = 0x00A1;
        const int frameRightDown = 0x00A4;
        const int frameMiddleDown = 0x00A7;
        if (message.Msg is not (leftDown or rightDown or middleDown or frameLeftDown or frameRightDown or frameMiddleDown))
            return false;

        if (Control.FromChildHandle(message.HWnd)?.FindForm() is not (NotesForm or NoteEditorForm)) return false;
        Close();
        return true;
    }

    protected override void OnFormClosed(FormClosedEventArgs args)
    {
        StopDimming();
        base.OnFormClosed(args);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) StopDimming();
        base.Dispose(disposing);
    }

    private void StopDimming()
    {
        if (shade is null) return;
        Application.RemoveMessageFilter(this);
        shade.Dispose();
        shade = null;
    }

    protected override void OnPaint(PaintEventArgs args)
    {
        base.OnPaint(args);
        using var border = new Pen(NoteButtonSurface.Blend(BackColor, ForeColor, 22));
        args.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    private sealed class ConfirmationCheckBox : CheckBox
    {
        internal ConfirmationCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            KeyboardFocusIndicator.Watch(this);
        }

        protected override void OnPaint(PaintEventArgs args)
        {
            Graphics graphics = args.Graphics;
            graphics.Clear(BackColor);
            int lineWidth = LogicalToDeviceUnits(2);
            int size = LogicalToDeviceUnits(18);
            int left = (lineWidth + 1) / 2;
            int top = (Height - size) / 2;
            var box = new Rectangle(left, top, size, size);
            using var pen = new Pen(ForeColor, lineWidth) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round };
            graphics.DrawRectangle(pen, box);

            if (Checked)
            {
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                graphics.DrawLines(pen,
                [
                    new PointF(box.Left + size * 0.23f, box.Top + size * 0.5f),
                    new PointF(box.Left + size * 0.42f, box.Top + size * 0.7f),
                    new PointF(box.Left + size * 0.78f, box.Top + size * 0.29f)
                ]);
            }

            int textLeft = box.Right + LogicalToDeviceUnits(9);
            var textBounds = new Rectangle(textLeft, 0, Math.Max(0, Width - textLeft), Height);
            TextRenderer.DrawText(graphics, Text, Font, textBounds, ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
            KeyboardFocusIndicator.Draw(this, graphics, ClientRectangle);
        }
    }

    private sealed class OwnerShade : Form
    {
        internal OwnerShade(Form owner)
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            BackColor = Color.Black;
            Opacity = 0.42;
            Bounds = owner.Bounds;
            Region = owner.Region?.Clone();
            Disposed += (_, _) => Region = null;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                const int transparentInput = 0x00000020;
                const int noActivate = 0x08000000;
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= transparentInput | noActivate;
                return parameters;
            }
        }
    }
}
