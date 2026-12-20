using BililiveRecorder.Core.Config;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;

namespace BililiveRecorder.WinUI.Converters;

/// <summary>Bridges WinUI NumberBox's double value with config fields stored as UInt32.</summary>
public sealed class UIntToDoubleConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is uint number ? (double)number : 0d;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        var maximum = (parameter as string) switch
        {
            "Seconds" => RecordingLimits.MaxSeconds,
            "Count" => uint.MaxValue,
            _ => RecordingLimits.MaxMilliseconds,
        };
        if (value is not double number || !RecordingLimits.IsPositiveInteger(number, maximum))
            return DependencyProperty.UnsetValue;

        return (uint)number;
    }
}
