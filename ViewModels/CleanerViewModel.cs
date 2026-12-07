using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using FileSorter.Models;
using FileSorter.Services;
using FileSorter.Views;

namespace FileSorter.ViewModels;

public class CleanerViewModel : INotifyPropertyChanged
{
    private readonly ICleanerService _cleanerService;
    private readonly ProtectedPathsService _protectedPathsService;
    private readonly IFileLogger _fileLogger;
    private CancellationTokenSource? _cts;
    private bool _isCleaning;

    public CleanerViewModel(ICleanerService cleanerService, ProtectedPathsService protectedPathsService, IFileLogger fileLogger)
    {
        _cleanerService = cleanerService;
        _protectedPathsService = protectedPathsService;
        _fileLogger = fileLogger;

        Cleaners = new ObservableCollection<CleanerItem>();
        LoadCleaners();

        RunSelectedCommand = new RelayCommand(async _ => await RunSelectedAsync(), _ => !IsCleaning && Cleaners.Any(c => c.IsSelected));
        RunAllCommand = new RelayCommand(async _ => await RunAllAsync(), _ => !IsCleaning);
        SelectAllCommand = new RelayCommand(_ => SelectAll(true));
        DeselectAllCommand = new RelayCommand(_ => SelectAll(false));
        CancelCommand = new RelayCommand(_ => Cancel(), _ => IsCleaning);
        AnalyzeCommand = new RelayCommand(async _ => await AnalyzeAsync(), _ => !IsCleaning);
        ToggleCategoryCommand = new RelayCommand<string>(cat => ToggleCategory(cat));
        OpenProtectedPathsCommand = new RelayCommand(_ => OpenProtectedPaths());
    }

    public ObservableCollection<CleanerItem> Cleaners { get; } = new();

    public bool IsCleaning
    {
        get => _isCleaning;
        private set { _isCleaning = value; OnPropertyChanged(nameof(IsCleaning)); OnPropertyChanged(nameof(CanRun)); }
    }

    public bool CanRun => !IsCleaning && Cleaners.Any(c => c.IsSelected);

    public string ProgressText { get; private set; } = "Ready";
    public double ProgressValue { get; private set; }
    public long TotalBytesFreed { get; private set; }
    public int TotalFilesDeleted { get; private set; }

    public ICommand RunSelectedCommand { get; }
    public ICommand RunAllCommand { get; }
    public ICommand SelectAllCommand { get; }
    public ICommand DeselectAllCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand AnalyzeCommand { get; }
    public ICommand ToggleCategoryCommand { get; }
    public ICommand OpenProtectedPathsCommand { get; }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private void LoadCleaners()
    {
        var definitions = _cleanerService.GetAvailableCleaners();
        
        foreach (var def in definitions.OrderBy(c => c.Category).ThenBy(c => c.Name))
        {
            Cleaners.Add(new CleanerItem
            {
                Definition = def,
                IsSelected = def.Category == "System" || def.Category == "Browsers", // Default select system and browsers
                IsEnabled = def.IsEnabled
            });
        }

        UpdateCategories();
    }

    private void UpdateCategories()
    {
        OnPropertyChanged(nameof(Categories));
    }

    public IEnumerable<string> Categories => Cleaners.Select(c => c.Definition.Category).Distinct().OrderBy(c => c);

    public IEnumerable<CleanerItem> GetCleanersForCategory(string category)
    {
        return Cleaners.Where(c => c.Definition.Category == category);
    }

    private void SelectAll(bool select)
    {
        foreach (var cleaner in Cleaners)
        {
            if (cleaner.IsEnabled)
                cleaner.IsSelected = select;
        }
    }

    private void ToggleCategory(string? category)
    {
        if (string.IsNullOrEmpty(category)) return;

        var items = Cleaners.Where(c => c.Definition.Category == category && c.IsEnabled).ToList();
        bool anyUnselected = items.Any(c => !c.IsSelected);

        foreach (var item in items)
        {
            item.IsSelected = anyUnselected;
        }
    }

    private async Task AnalyzeAsync()
    {
        var selected = Cleaners.Where(c => c.IsSelected && c.IsEnabled).Select(c => c.Definition).ToList();
        if (!selected.Any()) return;

        IsCleaning = true;
        ProgressText = "Analyzing...";
        ProgressValue = 0;
        TotalBytesFreed = 0;
        TotalFilesDeleted = 0;

        try
        {
            _cts = new CancellationTokenSource();
            
            for (int i = 0; i < selected.Count; i++)
            {
                _cts.Token.ThrowIfCancellationRequested();
                
                var cleaner = selected[i];
                ProgressText = $"Analyzing {cleaner.Name}...";
                ProgressValue = (double)i / selected.Count * 100;

                var size = await _cleanerService.GetCleanerSizeAsync(cleaner, _cts.Token);
                var item = Cleaners.First(c => c.Definition.Id == cleaner.Id);
                item.EstimatedSize = size;
                item.EstimatedSizeFormatted = FormatBytes(size);
            }

            ProgressText = $"Analysis complete. Estimated: {FormatBytes(Cleaners.Where(c => c.IsSelected).Sum(c => c.EstimatedSize))}";
            ProgressValue = 100;
        }
        catch (OperationCanceledException)
        {
            ProgressText = "Analysis cancelled";
        }
        catch (Exception ex)
        {
            ProgressText = $"Analysis failed: {ex.Message}";
        }
        finally
        {
            IsCleaning = false;
            _cts = null;
        }
    }

    private async Task RunSelectedAsync()
    {
        var selected = Cleaners.Where(c => c.IsSelected && c.IsEnabled).Select(c => c.Definition).ToList();
        if (!selected.Any()) return;

        await RunCleanersAsync(selected);
    }

    private async Task RunAllAsync()
    {
        var all = Cleaners.Where(c => c.IsEnabled).Select(c => c.Definition).ToList();
        if (!all.Any()) return;

        await RunCleanersAsync(all);
    }

    private async Task RunCleanersAsync(List<CleanerDefinition> cleaners)
    {
        IsCleaning = true;
        ProgressText = "Starting...";
        ProgressValue = 0;
        TotalBytesFreed = 0;
        TotalFilesDeleted = 0;

        try
        {
            _cts = new CancellationTokenSource();
            var progress = new Progress<CleanerProgress>(p =>
            {
                ProgressText = $"{p.CurrentCleaner} - {p.CurrentAction}";
                ProgressValue = (double)(p.CurrentCleanerIndex) / p.TotalCleaners * 100;
            });

            var results = await _cleanerService.RunCleanersAsync(cleaners, _cts.Token, progress);

            TotalBytesFreed = results.Sum(r => r.BytesFreed);
            TotalFilesDeleted = results.Sum(r => r.FilesDeleted);

            foreach (var result in results)
            {
                var item = Cleaners.FirstOrDefault(c => c.Definition.Id == result.CleanerId);
                if (item != null)
                {
                    item.LastResult = result;
                    item.LastRun = DateTime.Now;
                }
            }

            ProgressText = $"Complete! Freed {FormatBytes(TotalBytesFreed)}, {TotalFilesDeleted} items cleaned";
            ProgressValue = 100;

            await _fileLogger?.LogSortStartAsync("Cleaner", string.Empty, FileSorter.Services.SortMode.ByType, TotalFilesDeleted);
            System.Windows.MessageBox.Show(
                $"Cleaning complete!\n\nFreed: {FormatBytes(TotalBytesFreed)}\nItems cleaned: {TotalFilesDeleted}\nErrors: {results.Sum(r => r.Errors)}",
                "File Sorter - Cleaner", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (OperationCanceledException)
        {
            ProgressText = "Cleaning cancelled";
        }
        catch (Exception ex)
        {
            ProgressText = $"Cleaning failed: {ex.Message}";
            System.Windows.MessageBox.Show($"Cleaning failed:\n{ex.Message}", "File Sorter - Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsCleaning = false;
            _cts = null;
        }
    }

    private void Cancel()
    {
        _cts?.Cancel();
    }

    private void OpenProtectedPaths()
    {
        var window = new ProtectedPathsWindow(_protectedPathsService);
        window.Owner = System.Windows.Application.Current.MainWindow;
        window.ShowDialog();
    }

    private static string FormatBytes(long bytes)
    {
        string[] suffixes = { "B", "KB", "MB", "GB", "TB" };
        int i = 0;
        double size = bytes;
        while (size >= 1024 && i < suffixes.Length - 1)
        {
            size /= 1024;
            i++;
        }
        return $"{size:0.##} {suffixes[i]}";
    }
}

public class CleanerItem : INotifyPropertyChanged
{
    public CleanerDefinition Definition { get; set; } = new();
    public bool IsSelected { get; set; }
    public bool IsEnabled { get; set; } = true;
    public long EstimatedSize { get; set; }
    public string EstimatedSizeFormatted { get; set; } = "Unknown";
    public CleanerResult? LastResult { get; set; }
    public DateTime? LastRun { get; set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}