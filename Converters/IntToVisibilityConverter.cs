using System;
using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FileSorter.Converters;

public class IntToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is int intVal)
        {
            return intVal > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        if (value is long longVal)
        {
            return longVal > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}