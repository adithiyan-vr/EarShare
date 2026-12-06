using System.Windows;
using System.Windows.Media.Animation;

namespace EarShare.App.Controls;

public partial class OrbitalSpinner : System.Windows.Controls.UserControl
{
    private Storyboard? _storyboard;

    public OrbitalSpinner()
    {
        InitializeComponent();
        Loaded += (_, _) => Start();
        Unloaded += (_, _) => Stop();
    }

    private void Start()
    {
        Stop();
        if (!SystemParameters.ClientAreaAnimation) return;

        var sb = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };

        var r1 = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.4));
        Storyboard.SetTarget(r1, OuterArc);
        Storyboard.SetTargetProperty(r1, new PropertyPath("(UIElement.RenderTransform).(RotateTransform.Angle)"));
        sb.Children.Add(r1);

        var r2 = new DoubleAnimation(360, 0, TimeSpan.FromSeconds(1.0));
        Storyboard.SetTarget(r2, InnerArc);
        Storyboard.SetTargetProperty(r2, new PropertyPath("(UIElement.RenderTransform).(RotateTransform.Angle)"));
        sb.Children.Add(r2);

        var pulse = new DoubleAnimation(0.4, 1.0, TimeSpan.FromMilliseconds(550))
        {
            AutoReverse = true,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(pulse, CoreDot);
        Storyboard.SetTargetProperty(pulse, new PropertyPath(OpacityProperty));
        sb.Children.Add(pulse);

        _storyboard = sb;
        sb.Begin(this, isControllable: true);
    }

    private void Stop()
    {
        _storyboard?.Stop(this);
        _storyboard = null;
    }
}
