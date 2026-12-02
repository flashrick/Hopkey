using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Hopkey.App.Favorites;

/// <summary>
/// One line of text, centred and ellipsized; while <see cref="IsActive"/> and the text doesn't fit, it scrolls back and
/// forth (≈30 DIP/s, 0.6 s pause at each end) with soft faded edges. No motion when client-area animation is off.
/// </summary>
public sealed class MarqueeText : Border
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(MarqueeText), new PropertyMetadata("", (d, _) => ((MarqueeText)d).OnTextChanged()));

    public static readonly DependencyProperty IsActiveProperty = DependencyProperty.Register(
        nameof(IsActive), typeof(bool), typeof(MarqueeText), new PropertyMetadata(false, (d, _) => ((MarqueeText)d).Update()));

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public bool IsActive { get => (bool)GetValue(IsActiveProperty); set => SetValue(IsActiveProperty, value); }

    private readonly TextBlock _text;
    private readonly TranslateTransform _shift = new();
    private static readonly Brush s_fadeMask = CreateMask();

    public MarqueeText()
    {
        ClipToBounds = true;
        _text = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center, RenderTransform = _shift };
        Child = _text;
        SizeChanged += (_, _) => Update();
    }

    private void OnTextChanged()
    {
        _text.Text = Text;
        Update();
    }

    private static Brush CreateMask()
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        b.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
        b.GradientStops.Add(new GradientStop(Colors.Black, 0.08));
        b.GradientStops.Add(new GradientStop(Colors.Black, 0.92));
        b.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
        b.Freeze();
        return b;
    }

    private void Update()
    {
        _shift.BeginAnimation(TranslateTransform.XProperty, null);
        _shift.X = 0;
        double avail = ActualWidth;
        double natural = 0;
        if (avail > 0 && IsActive && SystemParameters.ClientAreaAnimation)
        {
            var probe = new TextBlock { Text = Text, FontFamily = _text.FontFamily, FontSize = _text.FontSize, FontWeight = _text.FontWeight };
            probe.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            natural = probe.DesiredSize.Width;
        }
        if (natural <= avail + 0.5)
        {
            _text.TextTrimming = TextTrimming.CharacterEllipsis;
            _text.HorizontalAlignment = HorizontalAlignment.Center;
            _text.Width = double.NaN;
            OpacityMask = null;
            return;
        }
        _text.TextTrimming = TextTrimming.None;
        _text.HorizontalAlignment = HorizontalAlignment.Left;
        _text.Width = natural;
        OpacityMask = s_fadeMask;
        // Start a little inside so the first letters aren't under the left fade; end with the last letters clear of the right one.
        double pad = 8;
        double from = pad, to = avail - natural - pad;
        double travel = from - to;
        var move = TimeSpan.FromSeconds(travel / 30.0);
        var hold = TimeSpan.FromSeconds(0.6);
        var a = new DoubleAnimationUsingKeyFrames { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = true };
        a.KeyFrames.Add(new LinearDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
        a.KeyFrames.Add(new LinearDoubleKeyFrame(from, KeyTime.FromTimeSpan(hold)));
        a.KeyFrames.Add(new LinearDoubleKeyFrame(to, KeyTime.FromTimeSpan(hold + move)));
        a.KeyFrames.Add(new LinearDoubleKeyFrame(to, KeyTime.FromTimeSpan(hold + move + hold)));
        a.Freeze();
        _shift.BeginAnimation(TranslateTransform.XProperty, a);
    }
}
