using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace IconicLauncher.Controls;

public sealed class Icicles : FrameworkElement
{
    private readonly record struct Spike(int Letter, double At, double Width, double Length);

    private static readonly Spike[] Spikes =
    {
        new(0, 0.50, 4.6, 11),
        new(2, 0.38, 3.8, 7),
        new(2, 0.60, 4.4, 13),
        new(3, 0.15, 4.4, 9),
        new(3, 0.86, 3.8, 5.5),
        new(5, 0.52, 4.4, 10),
        new(5, 0.74, 3.2, 5)
    };

    private static readonly Brush IceBrush = CreateIceBrush();
    private static readonly Pen GlintPen = CreateGlintPen();

    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(Icicles),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

    public Icicles()
    {
        IsHitTestVisible = false;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var text = Format(Text);
        return new Size(text.WidthIncludingTrailingWhitespace, text.Height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var baseline = Format(Text).Baseline;
        foreach (var spike in Spikes)
        {
            if (spike.Letter >= Text.Length) continue;
            var left = Format(Text[..spike.Letter]).WidthIncludingTrailingWhitespace;
            var ink = Format(Text.Substring(spike.Letter, 1)).BuildGeometry(new Point(left, 0)).Bounds;
            if (ink.IsEmpty) continue;
            var x = ink.Left + ink.Width * spike.At;
            var top = baseline - 2.5;
            var tip = baseline + spike.Length;
            var half = spike.Width / 2;
            var shape = new StreamGeometry();
            using (var ctx = shape.Open())
            {
                ctx.BeginFigure(new Point(x - half, top), true, true);
                ctx.LineTo(new Point(x + half, top), true, true);
                ctx.BezierTo(new Point(x + half * 0.9, top + 4), new Point(x + half * 0.3, baseline + spike.Length * 0.5), new Point(x, tip), true, true);
                ctx.BezierTo(new Point(x - half * 0.3, baseline + spike.Length * 0.5), new Point(x - half * 0.9, top + 4), new Point(x - half, top), true, true);
            }
            shape.Freeze();
            dc.DrawGeometry(IceBrush, null, shape);
            dc.DrawLine(GlintPen, new Point(x - half * 0.3, baseline + 0.5), new Point(x - half * 0.05, baseline + spike.Length * 0.6));
        }
    }

    private FormattedText Format(string value) => new(
        value,
        CultureInfo.InvariantCulture,
        FlowDirection.LeftToRight,
        new Typeface(TextElement.GetFontFamily(this), TextElement.GetFontStyle(this), TextElement.GetFontWeight(this), TextElement.GetFontStretch(this)),
        TextElement.GetFontSize(this),
        Brushes.White,
        VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static Brush CreateIceBrush()
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0x69, 0xCC, 0xF0), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(0x69, 0xCC, 0xF0), 0.2));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(0xA9, 0xE3, 0xF8), 0.45));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xE0, 0xEA, 0xF9, 0xFF), 1));
        brush.Freeze();
        return brush;
    }

    private static Pen CreateGlintPen()
    {
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF)), 0.8) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        return pen;
    }
}
