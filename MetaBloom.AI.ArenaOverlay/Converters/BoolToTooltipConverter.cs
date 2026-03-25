using System;
using System.Globalization;
using System.Windows.Data;

namespace MetaBloom.AI.ArenaOverlay.Converters
{
    public class BoolToTooltipConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
            {
                return boolValue ? null : "Premium subscription required";
            }
            return null;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}