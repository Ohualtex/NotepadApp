namespace NotepadApp;

internal sealed class DeleteNoteDialog : Form
{
    private readonly ConfirmationCheckBox skipConfirmation = new()
    {
        Text = "Don't ask again",
        Dock = DockStyle.Fill,
        Margin = Padding.Empty
    };

    internal bool SkipConfirmation => skipConfirmation.Checked;

    internal DeleteNoteDialog(Form owner, NotesTheme theme)
    {
        int Scale(int value) => owner.LogicalToDeviceUnits(value);

        Text = "Delete note";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        AutoScaleMode = AutoScaleMode.None;
        var boldFont = new Font(owner.Font, owner.Font.Style | FontStyle.Bold);
        Font = boldFont;
        Disposed += (_, _) => boldFont.Dispose();
        BackColor = theme.Surface;
        ForeColor = theme.Ink;
        ClientSize = new Size(Math.Min(Scale(276), owner.ClientSize.Width - Scale(16)), Scale(154));
        Padding = new Padding(1);

        var contents = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            Padding = new Padding(Scale(20), Scale(16), Scale(20), Scale(16)),
            Margin = Padding.Empty
        };
        contents.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        contents.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(32)));
        contents.RowStyles.Add(new RowStyle(SizeType.Absolute, Scale(34)));
        contents.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        contents.Controls.Add(new Label
        {
            Text = "Delete this note?",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = Padding.Empty
        }, 0, 0);
        contents.Controls.Add(skipConfirmation, 0, 1);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = Scale(32),
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
            Margin = Padding.Empty
        };
        var keep = new NoteButton
        {
            Text = "Keep",
            DialogResult = DialogResult.Cancel,
            Size = new Size(Scale(80), Scale(32)),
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
            DialogResult = DialogResult.Yes,
            Size = keep.Size,
            Margin = new Padding(0, 0, Scale(8), 0),
            FillCell = true,
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(178, 34, 52),
            ForeColor = Color.White
        };
        delete.FlatAppearance.BorderSize = 0;
        delete.FlatAppearance.MouseOverBackColor = Color.FromArgb(153, 29, 44);
        delete.FlatAppearance.MouseDownBackColor = Color.FromArgb(124, 24, 37);
        actions.Controls.Add(keep);
        actions.Controls.Add(delete);
        contents.Controls.Add(actions, 0, 2);
        Controls.Add(contents);
        AcceptButton = keep;
        CancelButton = keep;
        ActiveControl = keep;
    }

    internal DialogResult ShowDimmed(Form owner)
    {
        using var shade = new OwnerShade(owner);
        shade.Show(owner);
        return ShowDialog(owner);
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
