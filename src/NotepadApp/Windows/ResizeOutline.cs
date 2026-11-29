namespace NotepadApp;

internal sealed class ResizeOutline : Form
{
    private const int TransparentInput = 0x00000020;
    private const int ToolWindow = 0x00000080;
    private const int NoActivate = 0x08000000;

    internal ResizeOutline()
    {
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        BackColor = TransparencyKey = Color.Fuchsia;
        Opacity = 0.65;
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= TransparentInput | ToolWindow | NoActivate;
            return parameters;
        }
    }

    protected override void OnPaint(PaintEventArgs args)
    {
        base.OnPaint(args);
        int thickness = LogicalToDeviceUnits(2);
        int width = ClientSize.Width;
        int height = ClientSize.Height;
        args.Graphics.FillRectangle(Brushes.Gray, 0, 0, width, thickness);
        args.Graphics.FillRectangle(Brushes.Gray, 0, height - thickness, width, thickness);
        args.Graphics.FillRectangle(Brushes.Gray, 0, 0, thickness, height);
        args.Graphics.FillRectangle(Brushes.Gray, width - thickness, 0, thickness, height);
    }
}
