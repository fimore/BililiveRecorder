using Microsoft.UI.Xaml.Data;

namespace BililiveRecorder.WinUI.Converters;

/// <summary>Bridges WinUI NumberBox's double value with config fields stored as UInt32.</summary>
public sealed class UIntToDoubleConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        value is uint number ? (double)number : 0d;

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        var number = value is double doubleValue ? doubleValue : 0d;
        return (uint)Math.Clamp(Math.Round(number), 0d, uint.MaxValue);
    }
}
