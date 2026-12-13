using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace IconicLauncher.Controls;

public sealed class SnowField : FrameworkElement
{
    private const int MaxFlakes = 240;
    private static readonly Brush DotBrush = CreateDotBrush();
    private static readonly Geometry CrystalGeometry = CreateCrystal();

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(SnowField), new PropertyMetadata(false, (d, _) => ((SnowField)d).Sync()));

    public static readonly DependencyProperty DensityProperty = DependencyProperty.Register(
        nameof(Density), typeof(double), typeof(SnowField), new PropertyMetadata(9.0));

    public static readonly DependencyProperty MinSizeProperty = DependencyProperty.Register(
        nameof(MinSize), typeof(double), typeof(SnowField), new PropertyMetadata(2.0));

    public static readonly DependencyProperty MaxSizeProperty = DependencyProperty.Register(
        nameof(MaxSize), typeof(double), typeof(SnowField), new PropertyMetadata(12.0));

    public static readonly DependencyProperty StrengthProperty = DependencyProperty.Register(
        nameof(Strength), typeof(double), typeof(SnowField), new PropertyMetadata(0.7));

    public bool IsActive { get => (bool)GetValue(IsActiveProperty); set => SetValue(IsActiveProperty, value); }
    public double Density { get => (double)GetValue(DensityProperty); set => SetValue(DensityProperty, value); }
    public double MinSize { get => (double)GetValue(MinSizeProperty); set => SetValue(MinSizeProperty, value); }
    public double MaxSize { get => (double)GetValue(MaxSizeProperty); set => SetValue(MaxSizeProperty, value); }
    public double Strength { get => (double)GetValue(StrengthProperty); set => SetValue(StrengthProperty, value); }

    private sealed class Flake
    {
        public required DrawingVisual Visual { get; init; }
        public RotateTransform? Rotation { get; init; }
        public double X;
        public double Y;
        public double Size;
        public double Speed;
        public double Sway;
        public double SwayRate;
        public double Phase;
        public double Spin;
    }

    private readonly VisualCollection _visuals;
    private readonly List<Flake> _flakes = new();
    private readonly Random _random = new();
    private readonly Stopwatch _clock = new();
    private readonly DispatcherTimer _timer;
    private Window? _window;
    private double _time;

    public SnowField()
    {
        _visuals = new VisualCollection(this);
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _timer.Tick += (_, _) => Advance();
        IsHitTestVisible = false;
        ClipToBounds = true;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        IsVisibleChanged += (_, _) => Sync();
        SizeChanged += (_, _) => Sync();
    }

    protected override int VisualChildrenCount => _visuals.Count;

    protected override Visual GetVisualChild(int index) => _visuals[index];

    private static bool CanAnimate => SystemParameters.ClientAreaAnimation && RenderCapability.Tier >> 16 > 0;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _window = Window.GetWindow(this);
        if (_window != null)
        {
            _window.StateChanged += OnWindowStateChanged;
        }
        Sync();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_window != null)
        {
            _window.StateChanged -= OnWindowStateChanged;
            _window = null;
        }
        Stop();
    }

    private void OnWindowStateChanged(object? sender, EventArgs e) => Sync();

    private void Sync()
    {
        if (!IsActive || !CanAnimate)
        {
            Stop();
            _flakes.Clear();
            _visuals.Clear();
            return;
        }
        if (!IsLoaded || !IsVisible || ActualWidth < 1 || ActualHeight < 1 || _window?.WindowState == WindowState.Minimized)
        {
            Stop();
            return;
        }
        Populate();
        if (_timer.IsEnabled) return;
        _clock.Restart();
        _timer.Start();
    }

    private void Stop()
    {
        _timer.Stop();
        _clock.Reset();
    }

    private void Populate()
    {
        var target = (int)Math.Clamp(Density * ActualWidth * ActualHeight / 100000, 1, MaxFlakes);
        while (_flakes.Count > target)
        {
            _flakes.RemoveAt(_flakes.Count - 1);
            _visuals.RemoveAt(_visuals.Count - 1);
        }
        while (_flakes.Count < target)
        {
            var flake = CreateFlake();
            _flakes.Add(flake);
            _visuals.Add(flake.Visual);
            Place(flake);
        }
    }

    private Flake CreateFlake()
    {
        var depth = Math.Pow(_random.NextDouble(), 2.2);
        var size = MinSize + (MaxSize - MinSize) * depth;
        var crystal = size >= 7;
        var rotation = crystal ? new RotateTransform(_random.Next(60)) : null;
        var visual = new DrawingVisual { Opacity = Strength * (0.45 + 0.55 * _random.NextDouble()), Transform = rotation };
        using (var dc = visual.RenderOpen())
        {
            if (crystal)
            {
                var pen = new Pen(Brushes.White, 2.0 / size * 1.05) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                pen.Freeze();
                dc.PushTransform(new ScaleTransform(size / 2, size / 2));
                dc.DrawGeometry(null, pen, CrystalGeometry);
                dc.Pop();
            }
            else
            {
                dc.DrawEllipse(DotBrush, null, new Point(0, 0), size / 2, size / 2);
            }
        }
        return new Flake
        {
            Visual = visual,
            Rotation = rotation,
            X = _random.NextDouble() * ActualWidth,
            Y = _random.NextDouble() * ActualHeight,
            Size = size,
            Speed = 14 + 34 * depth + 8 * _random.NextDouble(),
            Sway = 5 + 14 * _random.NextDouble(),
            SwayRate = 0.35 + 0.6 * _random.NextDouble(),
            Phase = _random.NextDouble() * Math.PI * 2,
            Spin = (_random.NextDouble() - 0.5) * 34
        };
    }

    private void Advance()
    {
        var dt = Math.Min(_clock.Elapsed.TotalSeconds, 0.1);
        _clock.Restart();
        _time += dt;
        var width = ActualWidth;
        var height = ActualHeight;
        foreach (var flake in _flakes)
        {
            flake.Y += flake.Speed * dt;
            flake.X += 5 * dt;
            if (flake.Y > height + flake.Size)
            {
                flake.Y = -flake.Size;
                flake.X = _random.NextDouble() * width;
            }
            if (flake.X > width + 20)
            {
                flake.X = -20;
            }
            if (flake.Rotation != null)
            {
                flake.Rotation.Angle += flake.Spin * dt;
            }
            Place(flake);
        }
    }

    private void Place(Flake flake)
    {
        flake.Visual.Offset = new Vector(flake.X + Math.Sin(_time * flake.SwayRate + flake.Phase) * flake.Sway, flake.Y);
    }

    private static Brush CreateDotBrush()
    {
        var brush = new RadialGradientBrush();
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF), 0));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0xD0, 0xEC, 0xF8, 0xFF), 0.5));
        brush.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xD6, 0xF2, 0xFC), 1));
        brush.Freeze();
        return brush;
    }

    private static Geometry CreateCrystal()
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            for (var i = 0; i < 6; i++)
            {
                var angle = i * Math.PI / 3;
                ctx.BeginFigure(new Point(0, 0), false, false);
                ctx.LineTo(Polar(angle, 1), true, false);
                foreach (var side in new[] { -1, 1 })
                {
                    var root = Polar(angle, 0.55);
                    var tip = Polar(angle + side * Math.PI / 4, 0.34);
                    ctx.BeginFigure(root, false, false);
                    ctx.LineTo(new Point(root.X + tip.X, root.Y + tip.Y), true, false);
                }
            }
        }
        geometry.Freeze();
        return geometry;
    }

    private static Point Polar(double angle, double radius) => new(Math.Cos(angle) * radius, Math.Sin(angle) * radius);
}
