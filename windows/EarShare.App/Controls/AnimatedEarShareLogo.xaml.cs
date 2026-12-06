using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace EarShare.App.Controls;

/// <summary>
/// Vector EarShare logo with smooth ring-rotation and equalizer-bar animations
/// for startup loading, session transitions, and active audio sharing.
/// Respects system reduced-motion preferences.
/// </summary>
public partial class AnimatedEarShareLogo : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty AnimationModeProperty =
        DependencyProperty.Register(
            nameof(AnimationMode),
            typeof(string),
            typeof(AnimatedEarShareLogo),
            new PropertyMetadata("Idle", OnAnimationModeChanged));

    private Storyboard? _activeStoryboard;

    public AnimatedEarShareLogo()
    {
        InitializeComponent();
        Loaded += (_, _) => ApplyAnimationState();
        Unloaded += (_, _) => StopAnimation();
    }

    /// <summary>
    /// Supported values: "Idle", "Loading", "Sharing".
    /// </summary>
    public string AnimationMode
    {
        get => (string)GetValue(AnimationModeProperty);
        set => SetValue(AnimationModeProperty, value);
    }

    private static void OnAnimationModeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AnimatedEarShareLogo control && control.IsLoaded)
        {
            control.ApplyAnimationState();
        }
    }

    private void ApplyAnimationState()
    {
        StopAnimation();

        // Accessibility: honor OS reduced-motion setting.
        if (!SystemParameters.ClientAreaAnimation)
        {
            ResetTransforms();
            return;
        }

        string mode = AnimationMode ?? "Idle";
        if (string.Equals(mode, "Idle", StringComparison.OrdinalIgnoreCase))
        {
            // Subtle ambient rotation + gentle glow breathing when idle so the brand icon stays alive.
            var sb = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };

            var idleOuter = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(24));
            Storyboard.SetTarget(idleOuter, OuterRing);
            Storyboard.SetTargetProperty(idleOuter, new PropertyPath("(UIElement.RenderTransform).(RotateTransform.Angle)"));
            sb.Children.Add(idleOuter);

            var glow = new DoubleAnimation(0.14, 0.34, TimeSpan.FromSeconds(2.2))
            {
                AutoReverse = true,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            Storyboard.SetTarget(glow, GlowRing);
            Storyboard.SetTargetProperty(glow, new PropertyPath(OpacityProperty));
            sb.Children.Add(glow);
            _activeStoryboard = sb;
            sb.Begin(this, isControllable: true);
            return;
        }

        bool isLoading = string.Equals(mode, "Loading", StringComparison.OrdinalIgnoreCase);
        double outerSec = isLoading ? 2.4 : 7.5;
        double innerSec = isLoading ? 1.8 : 5.0;
        double eqMs = isLoading ? 360 : 480;

        var activeSb = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };

        var outerAnim = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(outerSec));
        Storyboard.SetTarget(outerAnim, OuterRing);
        Storyboard.SetTargetProperty(outerAnim, new PropertyPath("(UIElement.RenderTransform).(RotateTransform.Angle)"));
        activeSb.Children.Add(outerAnim);

        var innerAnim = new DoubleAnimation(360, 0, TimeSpan.FromSeconds(innerSec));
        Storyboard.SetTarget(innerAnim, InnerRing);
        Storyboard.SetTargetProperty(innerAnim, new PropertyPath("(UIElement.RenderTransform).(RotateTransform.Angle)"));
        activeSb.Children.Add(innerAnim);

        var glowPulse = new DoubleAnimation(0.16, isLoading ? 0.55 : 0.38, TimeSpan.FromMilliseconds(isLoading ? 650 : 1100))
        {
            AutoReverse = true,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(glowPulse, GlowRing);
        Storyboard.SetTargetProperty(glowPulse, new PropertyPath(OpacityProperty));
        activeSb.Children.Add(glowPulse);

        AddEqBarAnimation(activeSb, EqLeft, minScale: 0.45, maxScale: 1.35, durationMs: eqMs, beginOffsetMs: 0);
        AddEqBarAnimation(activeSb, EqCenter, minScale: 0.40, maxScale: 1.15, durationMs: eqMs + 90, beginOffsetMs: 140);
        AddEqBarAnimation(activeSb, EqRight, minScale: 0.50, maxScale: 1.30, durationMs: eqMs + 40, beginOffsetMs: 260);

        _activeStoryboard = activeSb;
        activeSb.Begin(this, isControllable: true);
    }

    private static void AddEqBarAnimation(
        Storyboard sb,
        DependencyObject target,
        double minScale,
        double maxScale,
        double durationMs,
        double beginOffsetMs)
    {
        var anim = new DoubleAnimation(minScale, maxScale, TimeSpan.FromMilliseconds(durationMs))
        {
            AutoReverse = true,
            BeginTime = TimeSpan.FromMilliseconds(beginOffsetMs),
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(anim, target);
        Storyboard.SetTargetProperty(anim, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleY)"));
        sb.Children.Add(anim);
    }

    private void StopAnimation()
    {
        if (_activeStoryboard is not null)
        {
            _activeStoryboard.Stop(this);
            _activeStoryboard = null;
        }
        ResetTransforms();
    }

    private void ResetTransforms()
    {
        OuterRingRotate.Angle = 0;
        InnerRingRotate.Angle = 0;
        EqLeftScale.ScaleY = 1;
        EqCenterScale.ScaleY = 1;
        EqRightScale.ScaleY = 1;
        GlowRing.Opacity = 0.18;
    }
}
