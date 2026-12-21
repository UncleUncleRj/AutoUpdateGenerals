using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace AutoUpdateGenerals.App;

/// <summary>
/// The fill of the release box. <see cref="Value"/> (0 to 1) is where the fill should be; <see cref="Displayed"/>
/// eases to it over a moment so the edge glides. With Windows animations off it jumps.
/// </summary>
public sealed class GlideBar : Control
{
    private static readonly Duration GlideTime = new(TimeSpan.FromMilliseconds(150));

    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(
        nameof(Value), typeof(double), typeof(GlideBar), new PropertyMetadata(0.0, OnValueChanged));

    public static readonly DependencyProperty DisplayedProperty = DependencyProperty.Register(
        nameof(Displayed), typeof(double), typeof(GlideBar), new PropertyMetadata(0.0));

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public double Displayed
    {
        get => (double)GetValue(DisplayedProperty);
        set => SetValue(DisplayedProperty, value);
    }

    private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var bar = (GlideBar)d;
        double target = Math.Clamp((double)e.NewValue, 0, 1);

        // Going back to empty, or having no animations, shows the value at once.
        if (target == 0 || !SystemParameters.ClientAreaAnimation)
        {
            bar.BeginAnimation(DisplayedProperty, null);
            bar.Displayed = target;
            return;
        }

        bar.BeginAnimation(DisplayedProperty, new DoubleAnimation(target, GlideTime)
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut },
        });
    }
}
