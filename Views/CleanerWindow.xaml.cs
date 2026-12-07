using System.Windows;

namespace FileSorter.Views;

public partial class CleanerWindow : Window
{
    public CleanerWindow()
    {
        InitializeComponent();
    }

    public CleanerWindow(FileSorter.ViewModels.CleanerViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}