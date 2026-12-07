using System;
using System.Globalization;
using System.Windows.Data;
using FileSorter.Services;

namespace FileSorter.Converters;

public class SortModeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is SortMode mode)
        {
            return mode switch
            {
                SortMode.ByType => "By Type (Extension)",
                SortMode.ByDate => "By Date",
                SortMode.BySize => "By Size",
                SortMode.ByCustomRules => "By Custom Rules",
                _ => mode.ToString()
            };
        }
        return value;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
