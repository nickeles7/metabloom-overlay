using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace MetaBloom.AI.ArenaOverlay.Converters
{
    public class BoolToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is bool boolValue)
            {
                // Gold for Premium, Gray for Free
                return boolValue
                    ? new SolidColorBrush(Color.FromRgb(255, 215, 0))  // Gold
                    : new SolidColorBrush(Color.FromRgb(128, 128, 128)); // Gray
            }
            return new SolidColorBrush(Colors.Gray);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}