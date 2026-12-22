using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace AutoUpdateGenerals.App;

/// <summary>
/// A small ring for a button that is waiting: a dim full circle with a quarter-arc in <see cref="Control.Foreground"/>
/// that turns once a second while the ring is on screen. With Windows animations off the arc stands still.
/// </summary>
[TemplatePart(Name = "PART_Rotor", Type = typeof(UIElement))]
public sealed class SpinnerRing : Control
{
    private static readonly Duration Turn = new(TimeSpan.FromSeconds(1));

    private RotateTransform? _rotor;

    public SpinnerRing()
    {
        IsVisibleChanged += (_, _) => Update();
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        // A transform set in a template is frozen and cannot be animated, so the ring gets its own.
        _rotor = null;
        if (GetTemplateChild("PART_Rotor") is UIElement rotor)
        {
            _rotor = new RotateTransform();
            rotor.RenderTransform = _rotor;
        }

        Update();
    }

    private void Update()
    {
        if (_rotor is null)
        {
            return;
        }

        if (IsVisible && SystemParameters.ClientAreaAnimation)
        {
            _rotor.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, Turn)
            {
                RepeatBehavior = RepeatBehavior.Forever,
            });
        }
        else
        {
            _rotor.BeginAnimation(RotateTransform.AngleProperty, null);
        }
    }
}
