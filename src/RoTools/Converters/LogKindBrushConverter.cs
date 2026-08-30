using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using RoTools.Services;

namespace RoTools.Converters;

/// <summary>Colours a log line by severity. Both themes share these hues.</summary>
public sealed class LogKindBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush Info = new(Color.Parse("#7FA9FF"));
    private static readonly SolidColorBrush Action = new(Color.Parse("#4ADCA1"));
    private static readonly SolidColorBrush Warning = new(Color.Parse("#E0A227"));
    private static readonly SolidColorBrush Error = new(Color.Parse("#FF6B72"));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value switch
        {
            LogKind.Action => Action,
            LogKind.Warning => Warning,
            LogKind.Error => Error,
            _ => Info,
        };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
