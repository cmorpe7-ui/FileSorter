using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using FileSorter.Services;

namespace FileSorter.ViewModels;

public class ProtectedPathsViewModel : INotifyPropertyChanged
{
    private readonly IProtectedPathsService _protectedPathsService;

    public ProtectedPathsViewModel(IProtectedPathsService protectedPathsService)
    {
        _protectedPathsService = protectedPathsService;
        
        ProtectedPaths = new ObservableCollection<string>(_protectedPathsService.GetProtectedPaths());
        
        AddPathCommand = new RelayCommand(async _ => await AddPathAsync());
        RemovePathCommand = new RelayCommand<string>(async path => await RemovePathAsync(path));
    }

    public ObservableCollection<string> ProtectedPaths { get; }

    public ICommand AddPathCommand { get; }
    public ICommand RemovePathCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private async Task AddPathAsync()
    {
        var folderDialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select a folder to protect from sorting",
            ShowNewFolderButton = false
        };

        if (folderDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            var path = folderDialog.SelectedPath;
            
            // Check if already protected
            if (ProtectedPaths.Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                System.Windows.MessageBox.Show("This path is already protected.", "File Sorter", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            _protectedPathsService.AddProtectedPath(path);
            ProtectedPaths.Add(path);
            await _protectedPathsService.SaveAsync();
        }
    }

    private async Task RemovePathAsync(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return;

        // Check if it's a system default path
        var systemPaths = new[]
        {
            @"C:\Windows",
            @"C:\Program Files",
            @"C:\Program Files (x86)",
            @"C:\ProgramData",
            @"C:\System Volume Information",
            @"C:\$Recycle.Bin",
            @"C:\Recovery",
            @"C:\Boot",
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        };

        if (systemPaths.Any(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)))
        {
            System.Windows.MessageBox.Show("System paths cannot be removed from protection.", "File Sorter", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var result = System.Windows.MessageBox.Show($"Remove protection from:\n{path}", "File Sorter", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes)
            return;

        _protectedPathsService.RemoveProtectedPath(path);
        ProtectedPaths.Remove(path);
        await _protectedPathsService.SaveAsync();
    }
}