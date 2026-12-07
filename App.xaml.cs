using System.Windows;

namespace FileSorter;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        AppDomain.CurrentDomain.UnhandledException += (s, ex) =>
        {
            System.Windows.MessageBox.Show($"An unexpected error occurred:\n{ex.ExceptionObject}", "File Sorter - Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        };
    }
}
