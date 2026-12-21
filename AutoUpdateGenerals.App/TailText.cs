using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Media;

namespace AutoUpdateGenerals.App;

/// <summary>
/// A single line of text that, when it does not fit, starts with an ellipsis and keeps the end of the text.
/// Set <see cref="FullText"/>; font and colour come from the <see cref="TextElement"/> properties set on or above it.
/// Give the element an automation name of the full text so UI Automation reports all of it.
/// </summary>
public sealed class TailText : Decorator
{
    private const string Ellipsis = "…";

    public static readonly DependencyProperty FullTextProperty = DependencyProperty.Register(
        nameof(FullText), typeof(string), typeof(TailText),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure));

    private readonly TextBlock _text = new() { TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center };

    public TailText()
    {
        Child = _text;
    }

    public string FullText
    {
        get => (string)GetValue(FullTextProperty);
        set => SetValue(FullTextProperty, value);
    }

    protected override Size MeasureOverride(Size constraint)
    {
        string shown = Fit(FullText ?? "", constraint.Width);
        if (_text.Text != shown)
        {
            _text.Text = shown;
        }

        _text.Measure(new Size(double.PositiveInfinity, constraint.Height));
        return new Size(Math.Min(_text.DesiredSize.Width, double.IsInfinity(constraint.Width) ? double.MaxValue : constraint.Width),
            _text.DesiredSize.Height);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new TailTextPeer(this);

    /// <summary>Exposes the element as text whose name is the full text, whatever part of it is shown.</summary>
    private sealed class TailTextPeer(TailText owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetClassNameCore() => nameof(TextBlock);

        protected override bool IsControlElementCore() => true;

        protected override bool IsContentElementCore() => true;

        protected override string GetNameCore() =>
            string.IsNullOrEmpty(base.GetNameCore()) ? owner.FullText : base.GetNameCore();
    }

    private string Fit(string full, double width)
    {
        if (double.IsInfinity(width) || width <= 0 || TextWidth(full) <= width)
        {
            return full;
        }

        // The longest tail whose width, with the ellipsis, still fits.
        int low = 0;
        int high = full.Length;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (TextWidth(Ellipsis + full[^middle..]) <= width)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return Ellipsis + full[^low..];
    }

    private double TextWidth(string text)
    {
        var typeface = new Typeface(_text.FontFamily, _text.FontStyle, _text.FontWeight, _text.FontStretch);
        var formatted = new FormattedText(
            text, CultureInfo.CurrentUICulture, _text.FlowDirection, typeface, _text.FontSize, Brushes.Black,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);
        return formatted.WidthIncludingTrailingWhitespace;
    }
}
