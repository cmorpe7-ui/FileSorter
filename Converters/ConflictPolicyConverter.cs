using System;
using System.Globalization;
using System.Windows.Data;
using FileSorter.Models;

namespace FileSorter.Converters;

public class ConflictPolicyConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is ConflictPolicy policy)
        {
            return policy switch
            {
                ConflictPolicy.Rename => "Rename (file (1).ext)",
                ConflictPolicy.Skip => "Skip file",
                ConflictPolicy.Overwrite => "Overwrite existing",
                ConflictPolicy.HashSkip => "Skip if identical (hash)",
                _ => policy.ToString()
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
                "Rename (file (1).ext)" => ConflictPolicy.Rename,
                "Skip file" => ConflictPolicy.Skip,
                "Overwrite existing" => ConflictPolicy.Overwrite,
                "Skip if identical (hash)" => ConflictPolicy.HashSkip,
                _ => ConflictPolicy.Rename
            };
        }
        return ConflictPolicy.Rename;
    }
}