using System.Globalization;
using System.Windows.Data;

namespace TruckSense.App;

public sealed class InstrumentHeightConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var height = value is double h ? h : 920;
        var size = Math.Clamp(292 + (height - 920) * .48, 240, 480);
        return parameter as string == "Controller" ? size - 42 : size;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
