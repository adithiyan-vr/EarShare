using System.Windows;
using System.Windows.Media.Animation;

namespace EarShare.App.Controls;

/// <summary>
/// Minimal 7-bar animated wave indicator displayed while audio sharing is active.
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
        AddBar(sb, Bar1, 0.25, 0.85, 520, 0);
        AddBar(sb, Bar2, 0.40, 1.00, 460, 90);
        AddBar(sb, Bar3, 0.30, 0.90, 580, 180);
        AddBar(sb, Bar4, 0.45, 1.00, 430, 60);
        AddBar(sb, Bar5, 0.28, 0.88, 540, 210);
        AddBar(sb, Bar6, 0.38, 0.96, 490, 130);
        AddBar(sb, Bar7, 0.22, 0.80, 560, 260);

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
