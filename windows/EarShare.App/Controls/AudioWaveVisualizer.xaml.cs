using System.Windows;
using System.Windows.Media.Animation;

namespace EarShare.App.Controls;

/// <summary>
/// 14-bar harmonic wave indicator active while sharing or loading.
/// Respects OS reduced-motion preferences.
/// </summary>
public partial class AudioWaveVisualizer : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty IsActiveProperty =
        DependencyProperty.Register(
            nameof(IsActive),
            typeof(bool),
            typeof(AudioWaveVisualizer),
            new PropertyMetadata(false, OnIsActiveChanged));

    private Storyboard? _storyboard;

    public AudioWaveVisualizer()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateAnimation();
        Unloaded += (_, _) => StopAnimation();
    }

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    private static void OnIsActiveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AudioWaveVisualizer viz && viz.IsLoaded)
            viz.UpdateAnimation();
    }

    private void UpdateAnimation()
    {
        StopAnimation();
        if (!IsActive || !SystemParameters.ClientAreaAnimation)
            return;

        var sb = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };
        AddBar(sb, Bar1, 0.20, 0.65, 520, 0);
        AddBar(sb, Bar2, 0.30, 0.85, 470, 50);
        AddBar(sb, Bar3, 0.25, 0.72, 560, 100);
        AddBar(sb, Bar4, 0.40, 0.95, 430, 150);
        AddBar(sb, Bar5, 0.32, 0.88, 510, 200);
        AddBar(sb, Bar6, 0.45, 1.00, 440, 80);
        AddBar(sb, Bar7, 0.28, 0.92, 530, 130);
        AddBar(sb, Bar8, 0.42, 0.98, 460, 180);
        AddBar(sb, Bar9, 0.30, 0.82, 550, 230);
        AddBar(sb, Bar10, 0.38, 0.94, 480, 110);
        AddBar(sb, Bar11, 0.26, 0.78, 520, 160);
        AddBar(sb, Bar12, 0.34, 0.90, 490, 210);
        AddBar(sb, Bar13, 0.24, 0.70, 540, 260);
        AddBar(sb, Bar14, 0.20, 0.60, 500, 310);

        _storyboard = sb;
        sb.Begin(this, isControllable: true);
    }

    private static void AddBar(Storyboard sb, DependencyObject target, double from, double to, double ms, double offsetMs)
    {
        var anim = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms))
        {
            AutoReverse = true,
            BeginTime = TimeSpan.FromMilliseconds(offsetMs),
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(anim, target);
        Storyboard.SetTargetProperty(anim, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleY)"));
        sb.Children.Add(anim);
    }

    private void StopAnimation()
    {
        if (_storyboard is not null)
        {
            _storyboard.Stop(this);
            _storyboard = null;
        }
    }
}
