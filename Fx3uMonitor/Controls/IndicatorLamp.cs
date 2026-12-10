using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace Fx3uMonitor.Controls;

/// <summary>
/// 工業風圓形狀態指示燈元件（預設 ON 亮綠燈、OFF 熄滅，亦可指定紅/黃/綠燈色）。
/// </summary>
public sealed class IndicatorLamp : Control
{
    private bool _isOn;
    private string _labelText = string.Empty;
    private Color _onColor = Color.FromArgb(22, 163, 74);

    public IndicatorLamp()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.UserPaint |
            ControlStyles.SupportsTransparentBackColor,
            true);

        Size = new Size(76, 66);
        Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
        BackColor = Color.Transparent;
    }

    [Browsable(true)]
    [Category("Appearance")]
    [DefaultValue(false)]
    public bool IsOn
    {
        get => _isOn;
        set
        {
            if (_isOn != value)
            {
                _isOn = value;
                Invalidate();
            }
        }
    }

    [Browsable(true)]
    [Category("Appearance")]
    [DefaultValue("")]
    public string LabelText
    {
        get => _labelText;
        set
        {
            if (_labelText != value)
            {
                _labelText = value ?? string.Empty;
                Invalidate();
            }
        }
    }

    [Browsable(true)]
    [Category("Appearance")]
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
    public Color OnColor
    {
        get => _onColor;
        set
        {
            if (_onColor != value)
            {
                _onColor = value;
                Invalidate();
            }
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);

        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int diameter = Math.Min(Width - 16, Height - 26);
        diameter = Math.Max(diameter, 20);
        int x = (Width - diameter) / 2;
        int y = 4;

        Rectangle lampRect = new(x, y, diameter, diameter);

        // 亮燈時加上柔和外光暈
        if (_isOn)
        {
            Rectangle glowRect = Rectangle.Inflate(lampRect, 4, 4);
            using var glowBrush = new SolidBrush(Color.FromArgb(70, _onColor));
            g.FillEllipse(glowBrush, glowRect);
        }

        // 外框金屬環
        using (var bezelBrush = new LinearGradientBrush(
            lampRect,
            Color.FromArgb(148, 163, 184),
            Color.FromArgb(51, 65, 85),
            LinearGradientMode.ForwardDiagonal))
        {
            g.FillEllipse(bezelBrush, lampRect);
        }

        // 燈體主色
        Rectangle innerRect = Rectangle.Inflate(lampRect, -3, -3);
        Color centerLight = ControlPaint.Light(_onColor, 0.7f);
        using (var path = new GraphicsPath())
        {
            path.AddEllipse(innerRect);
            using var bodyBrush = new PathGradientBrush(path)
            {
                CenterPoint = new PointF(innerRect.X + innerRect.Width * 0.35f, innerRect.Y + innerRect.Height * 0.32f),
                CenterColor = _isOn ? centerLight : Color.FromArgb(100, 116, 139),
                SurroundColors = [_isOn ? _onColor : Color.FromArgb(51, 65, 85)]
            };
            g.FillEllipse(bodyBrush, innerRect);
        }

        // 燈面反光高光
        Rectangle highlightRect = new(
            innerRect.X + innerRect.Width / 5,
            innerRect.Y + innerRect.Height / 8,
            innerRect.Width / 2,
            innerRect.Height / 3);
        using (var highlightBrush = new SolidBrush(Color.FromArgb(_isOn ? 140 : 60, Color.White)))
        {
            g.FillEllipse(highlightBrush, highlightRect);
        }

        // 點位名稱標籤
        Rectangle textRect = new(0, lampRect.Bottom + 3, Width, Height - lampRect.Bottom - 3);
        Color textColor = _isOn ? ControlPaint.Dark(_onColor, 0.15f) : Color.FromArgb(51, 65, 85);
        TextRenderer.DrawText(
            g,
            _labelText,
            Font,
            textRect,
            textColor,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
    }
}
