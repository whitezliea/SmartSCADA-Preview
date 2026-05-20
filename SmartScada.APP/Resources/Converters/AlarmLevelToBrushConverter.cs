using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace SmartScada.App.Resources.Converters;

public sealed class AlarmLevelToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var level = value?.ToString()?.ToLower() ?? "";

        return level switch
        {
            "emergency" => new SolidColorBrush(Color.FromRgb(255, 0, 0)),
            "critical" => new SolidColorBrush(Color.FromRgb(255, 69, 0)),
            "warning" => new SolidColorBrush(Color.FromRgb(255, 215, 0)),
            "info" => new SolidColorBrush(Color.FromRgb(0, 191, 255)),
            _ => new SolidColorBrush(Color.FromRgb(136, 136, 170))
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
