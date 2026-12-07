using System.Windows;
using FileSorter.ViewModels;

namespace FileSorter.Views;

public partial class ProtectedPathsWindow : Window
{
    public ProtectedPathsWindow()
    {
        InitializeComponent();
    }

    public ProtectedPathsWindow(FileSorter.Services.IProtectedPathsService protectedPathsService)
    {
        InitializeComponent();
        DataContext = new ProtectedPathsViewModel(protectedPathsService);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}