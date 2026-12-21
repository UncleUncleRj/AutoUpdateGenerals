using System.Globalization;
using System.Windows.Data;

namespace AutoUpdateGenerals.App;

/// <summary>Turns a fraction (0 to 1) and the width of the track into the width of the fill.</summary>
public sealed class FillWidthConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length == 2 && values[0] is double fraction && values[1] is double track)
        {
            return Math.Max(0, Math.Min(1, fraction) * track);
        }

        return 0.0;
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
