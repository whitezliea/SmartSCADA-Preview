using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace SmartScada.App.Resources.Converters;

public sealed class StatusToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var status = value?.ToString()?.ToLower() ?? "";

        return status switch
        {
            "online" or "running" or "good" or "connected" or "ready" or "success" or "info" or "ok" => new SolidColorBrush(Color.FromRgb(0, 255, 127)),
            "offline" or "error" or "bad" or "disconnected" or "fault" or "ng" => new SolidColorBrush(Color.FromRgb(255, 107, 107)),
            "warning" or "maintenance" or "idle" or "stopped" or "paused" => new SolidColorBrush(Color.FromRgb(255, 215, 0)),
            _ => new SolidColorBrush(Color.FromRgb(136, 136, 170))
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
