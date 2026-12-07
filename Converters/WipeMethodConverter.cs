using System;
using System.Globalization;
using System.Windows.Data;
using FileSorter.Models;

namespace FileSorter.Converters;

public class WipeMethodConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is WipeMethod method)
        {
            return method switch
            {
                WipeMethod.None => "None (Fast)",
                WipeMethod.ZeroFill => "Zero Fill (1 pass)",
                WipeMethod.DoD => "DoD 5220.22-M (3 passes)",
                WipeMethod.Gutmann => "Gutmann (35 passes)",
                WipeMethod.Nist => "NIST SP 800-88 (1 pass, verified)",
                _ => method.ToString()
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
                "None (Fast)" => WipeMethod.None,
                "Zero Fill (1 pass)" => WipeMethod.ZeroFill,
                "DoD 5220.22-M (3 passes)" => WipeMethod.DoD,
                "Gutmann (35 passes)" => WipeMethod.Gutmann,
                "NIST SP 800-88 (1 pass, verified)" => WipeMethod.Nist,
                _ => WipeMethod.None
            };
        }
        return WipeMethod.None;
    }
}