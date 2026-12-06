using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace EarShare.App.Controls;

public partial class SignalFlowVisualizer : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty IsActiveProperty =
        DependencyProperty.Register(
            nameof(IsActive),
            typeof(bool),
            typeof(SignalFlowVisualizer),
            new PropertyMetadata(false, OnIsActiveChanged));

    private Storyboard? _storyboard;

    public SignalFlowVisualizer()
    {
        InitializeComponent();
        Loaded += (_, _) => UpdateState();
        Unloaded += (_, _) => StopAnimation();
    }

    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    private static void OnIsActiveChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is SignalFlowVisualizer v && v.IsLoaded)
            v.UpdateState();
    }

    private void UpdateState()
    {
        StopAnimation();

        double targetOpacity = IsActive ? 0.95 : 0.30;
        InputFlowLine.Opacity = targetOpacity;
        TopFlowLine.Opacity = targetOpacity;
        BottomFlowLine.Opacity = targetOpacity;

        if (!IsActive || !SystemParameters.ClientAreaAnimation)
            return;

        var sb = new Storyboard { RepeatBehavior = RepeatBehavior.Forever };

        AddFlow(sb, InputFlowLine);
        AddFlow(sb, TopFlowLine);
        AddFlow(sb, BottomFlowLine);

        var haloScaleX = new DoubleAnimation(0.92, 1.15, TimeSpan.FromMilliseconds(900))
        {
            AutoReverse = true,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(haloScaleX, HubHalo);
        Storyboard.SetTargetProperty(haloScaleX, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleX)"));
        sb.Children.Add(haloScaleX);

        var haloScaleY = new DoubleAnimation(0.92, 1.15, TimeSpan.FromMilliseconds(900))
        {
            AutoReverse = true,
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        Storyboard.SetTarget(haloScaleY, HubHalo);
        Storyboard.SetTargetProperty(haloScaleY, new PropertyPath("(UIElement.RenderTransform).(ScaleTransform.ScaleY)"));
        sb.Children.Add(haloScaleY);

        _storyboard = sb;
        sb.Begin(this, isControllable: true);
    }

    private static void AddFlow(Storyboard sb, Shape path)
    {
        var anim = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(700));
        Storyboard.SetTarget(anim, path);
        Storyboard.SetTargetProperty(anim, new PropertyPath(Shape.StrokeDashOffsetProperty));
        sb.Children.Add(anim);
    }

    private void StopAnimation()
    {
        _storyboard?.Stop(this);
        _storyboard = null;
    }
}
