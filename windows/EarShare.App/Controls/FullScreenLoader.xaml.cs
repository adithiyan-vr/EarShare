using System.Windows;
using System.Windows.Media.Animation;

namespace EarShare.App.Controls;

/// <summary>
/// Full-screen atmospheric loader with expanding sonic ripples, orbital arcs,
/// animated EarShare logo, harmonic wave visualizer, and smooth fade transitions.
/// </summary>
public partial class FullScreenLoader : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty IsOpenProperty =
        DependencyProperty.Register(
            nameof(IsOpen),
            typeof(bool),
            typeof(FullScreenLoader),
            new PropertyMetadata(false, OnIsOpenChanged));

    private Storyboard? _loopStoryboard;

    public FullScreenLoader()
    {
        InitializeComponent();
        Loaded += (_, _) => SyncOpenState(immediate: true);
        Unloaded += (_, _) => StopLoop();
    }

    public bool IsOpen
    {
        get => (bool)GetValue(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    private static void OnIsOpenChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is FullScreenLoader loader && loader.IsLoaded)
        {
            loader.SyncOpenState(immediate: false);
        }
    }

    private void SyncOpenState(bool immediate)
    {
        bool reducedMotion = !SystemParameters.ClientAreaAnimation;

        if (IsOpen)
        {
            Visibility = Visibility.Visible;
            LoaderWave.IsActive = true;
            StartLoop();

            if (immediate || reducedMotion)
            {
                Opacity = 1.0;
            }
            else
            {
                var fadeIn = new DoubleAnimation(Opacity, 1.0, TimeSpan.FromMilliseconds(200))
                {
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
                };
                BeginAnimation(OpacityProperty, fadeIn);
            }
            return;
        }

        LoaderWave.IsActive = false;

        if (immediate || reducedMotion)
        {
            StopLoop();
            Opacity = 0.0;
            Visibility = Visibility.Collapsed;
            return;
        }

        var fadeOut = new DoubleAnimation(Opacity, 0.0, TimeSpan.FromMilliseconds(320))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        };
        fadeOut.Completed += (_, _) =>
        {
            if (!IsOpen)
            {
                StopLoop();
                Visibility = Visibility.Collapsed;
            }
        };
        BeginAnimation(OpacityProperty, fadeOut);
    }

    private void StartLoop()
    {
        StopLoop();
        if (!SystemParameters.ClientAreaAnimation) return;

        var sb = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };

        AddRipple(sb, Ripple1, beginMs: 0);
        AddRipple(sb, Ripple2, beginMs: 650);
        AddRipple(sb, Ripple3, beginMs: 1300);

        var shimmer = new DoubleAnimation(-96, 260, TimeSpan.FromMilliseconds(1250))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(shimmer, ShimmerPill);
        Storyboard.SetTargetProperty(shimmer, new PropertyPath("(UIElement.RenderTransform).(TranslateTransform.X)"));
        sb.Children.Add(shimmer);

        _loopStoryboard = sb;
        sb.Begin(this, isControllable: true);
    }

    private static void AddRipple(Storyboard sb, DependencyObject ripple, double beginMs)
    {
        var duration = TimeSpan.FromMilliseconds(1950);
        var begin = TimeSpan.FromMilliseconds(beginMs);

        var sx = new DoubleAnimation(0.85, 1.72, duration)
        {
            BeginTime = begin,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(sx, ripple);
        Storyboard.SetTargetProperty(sx, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleX)"));
        sb.Children.Add(sx);

        var sy = new DoubleAnimation(0.85, 1.72, duration)
        {
            BeginTime = begin,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(sy, ripple);
        Storyboard.SetTargetProperty(sy, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleY)"));
        sb.Children.Add(sy);

        var op = new DoubleAnimation(0.58, 0.0, duration)
        {
            BeginTime = begin,
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Storyboard.SetTarget(op, ripple);
        Storyboard.SetTargetProperty(op, new PropertyPath(OpacityProperty));
        sb.Children.Add(op);
    }

    private void StopLoop()
    {
        _loopStoryboard?.Stop(this);
        _loopStoryboard = null;
    }
}
