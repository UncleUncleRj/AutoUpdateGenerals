using System.Globalization;
using System.Windows.Data;

namespace AutoUpdateGenerals.App;

/// <summary>True for the release-list entry that is marked "(installed)".</summary>
public sealed class InstalledEntryConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string text && text.EndsWith("(installed)", StringComparison.Ordinal);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
