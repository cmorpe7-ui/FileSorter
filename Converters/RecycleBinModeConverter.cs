using System;
using System.Globalization;
using System.Windows.Data;
using FileSorter.Models;

namespace FileSorter.Converters;

public class RecycleBinModeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is RecycleBinMode mode)
        {
            return mode switch
            {
                RecycleBinMode.PermanentDelete => "Permanent Delete",
                RecycleBinMode.RecycleBin => "Move to Recycle Bin",
                _ => mode.ToString()
            };
        }
        return value?.ToString() ?? string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is string str)
        {
            return str switch
            {
                "Permanent Delete" => RecycleBinMode.PermanentDelete,
                "Move to Recycle Bin" => RecycleBinMode.RecycleBin,
                _ => RecycleBinMode.PermanentDelete
            };
        }
        return RecycleBinMode.PermanentDelete;
    }
}