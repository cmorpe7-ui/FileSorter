using System.Windows;

namespace FileSorter;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Closing += MainWindow_Closing;
        StateChanged += MainWindow_StateChanged;
    }

    private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (DataContext is ViewModels.MainViewModel vm)
            vm.Cancel();
    }

    private void MainWindow_StateChanged(object? sender, System.EventArgs e)
    {
        if (MaximizeButton != null)
        {
            // Switch between Maximize and Restore glyph
            MaximizeButton.Content = WindowState == WindowState.Maximized
                ? "\uE923"
                : "\uE922";
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState.Minimized;

    private void MaximizeButton_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();
}
