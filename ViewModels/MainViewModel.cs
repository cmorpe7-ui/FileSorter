using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using FileSorter.Models;
using FileSorter.Services;
using FileSorter.Views;

namespace FileSorter.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private readonly ISortEngine _sortEngine;
    private readonly IRuleEngine _ruleEngine;
    private readonly IUndoService _undoService;
    private readonly ISettingsService _settingsService;
    private readonly IFileLogger _fileLogger;
    private readonly ProfileService _profileService;
    private readonly ProtectedPathsService _protectedPathsService;
    private readonly CleanerService _cleanerService;
    private readonly string _appDataFolder;

    private CancellationTokenSource? _cts;
    private bool _isSorting;
    private string _statusMessage = "Ready";
    private double _progressValue;
    private string _sourceFolder = string.Empty;
    private string _destinationFolder = string.Empty;
    private SortMode _sortMode = SortMode.ByType;
    private bool _recursive = true;
    private bool _dryRun = true;
    private bool _skipLocked = true;
    private bool _cleanEmptyFolders = false;
    private bool _darkMode = true;
    private int _filesFound;
    private int _filesMoved;
    private int _filesSkipped;
    private List<SortRule> _customRules = new();
    private ConflictPolicy _conflictPolicy = ConflictPolicy.Rename;
    private FilterOptions _filters = new();
    private bool _sortInPlace = false;
    private WipeMethod _wipeMethod = WipeMethod.None;
    private RecycleBinMode _recycleBinMode = RecycleBinMode.PermanentDelete;
    private bool _useProtectedPaths = true;

    public ObservableCollection<SortPreviewItem> PreviewItems { get; } = new();

    public MainViewModel()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        _appDataFolder = Path.Combine(appData, "FileSorter");
        Directory.CreateDirectory(_appDataFolder);

        _fileLogger = new FileLogger();
        _profileService = new ProfileService(_appDataFolder);
        _protectedPathsService = new ProtectedPathsService(_appDataFolder);
        _cleanerService = new CleanerService(_protectedPathsService, _fileLogger);
        _sortEngine = new SortEngine(fileLogger: _fileLogger);
        _ruleEngine = new RuleEngine();
        _undoService = new UndoService(Path.Combine(_appDataFolder, "undo_history.json"));
        _settingsService = new SettingsService(Path.Combine(_appDataFolder, "settings.json"));

        _customRules = _ruleEngine.LoadRules(Path.Combine(_appDataFolder, "rules.json"));

        LoadSettings();

        BrowseSourceCommand = new RelayCommand(_ => BrowseSource());
        BrowseDestinationCommand = new RelayCommand(_ => BrowseDestination());
        PreviewCommand = new RelayCommand(async _ => await PreviewAsync(), _ => !IsSorting);
        SortCommand = new RelayCommand(async _ => await SortAsync(), _ => !IsSorting && CanSort);
        UndoCommand = new RelayCommand(_ => UndoLast(), _ => !IsSorting && CanUndo);
        ExportLogCommand = new RelayCommand(_ => ExportLog(), _ => !IsSorting);
        ClearPreviewCommand = new RelayCommand(_ => PreviewItems.Clear(), _ => PreviewItems.Count > 0);
        OpenRulesEditorCommand = new RelayCommand(_ => OpenRulesEditor(), _ => !IsSorting);
        OpenProfilesCommand = new RelayCommand(_ => OpenProfilesWindow(), _ => !IsSorting);
        ManageProtectedPathsCommand = new RelayCommand(_ => ManageProtectedPaths(), _ => !IsSorting);
        OpenCleanerCommand = new RelayCommand(_ => OpenCleanerWindow(), _ => !IsSorting);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    // Commands
    public ICommand BrowseSourceCommand { get; }
    public ICommand BrowseDestinationCommand { get; }
    public ICommand PreviewCommand { get; }
    public ICommand SortCommand { get; }
    public ICommand UndoCommand { get; }
    public ICommand ExportLogCommand { get; }
    public ICommand ClearPreviewCommand { get; }
    public ICommand OpenRulesEditorCommand { get; }
    public ICommand OpenProfilesCommand { get; }
    public ICommand ManageProtectedPathsCommand { get; }
    public ICommand OpenCleanerCommand { get; }

    // Bindable properties
    public string SourceFolder
    {
        get => _sourceFolder;
        set { _sourceFolder = value; OnPropertyChanged(nameof(SourceFolder)); OnPropertyChanged(nameof(CanSort)); }
    }

    public string DestinationFolder
    {
        get => _destinationFolder;
        set { _destinationFolder = value; OnPropertyChanged(nameof(DestinationFolder)); OnPropertyChanged(nameof(CanSort)); }
    }

    public SortMode SortMode
    {
        get => _sortMode;
        set { _sortMode = value; OnPropertyChanged(nameof(SortMode)); }
    }

    public bool Recursive
    {
        get => _recursive;
        set { _recursive = value; OnPropertyChanged(nameof(Recursive)); }
    }

    public bool DryRun
    {
        get => _dryRun;
        set { _dryRun = value; OnPropertyChanged(nameof(DryRun)); OnPropertyChanged(nameof(CanSort)); }
    }

    public bool SkipLocked
    {
        get => _skipLocked;
        set { _skipLocked = value; OnPropertyChanged(nameof(SkipLocked)); }
    }

    public bool CleanEmptyFolders
    {
        get => _cleanEmptyFolders;
        set { _cleanEmptyFolders = value; OnPropertyChanged(nameof(CleanEmptyFolders)); }
    }

    public bool DarkMode
    {
        get => _darkMode;
        set { _darkMode = value; OnPropertyChanged(nameof(DarkMode)); }
    }

    public bool IsSorting
    {
        get => _isSorting;
        set
        {
            _isSorting = value;
            OnPropertyChanged(nameof(IsSorting));
            OnPropertyChanged(nameof(CanSort));
            ((RelayCommand)PreviewCommand).RaiseCanExecuteChanged();
            ((RelayCommand)SortCommand).RaiseCanExecuteChanged();
            ((RelayCommand)UndoCommand).RaiseCanExecuteChanged();
            ((RelayCommand)ExportLogCommand).RaiseCanExecuteChanged();
            ((RelayCommand)OpenRulesEditorCommand).RaiseCanExecuteChanged();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set { _statusMessage = value; OnPropertyChanged(nameof(StatusMessage)); }
    }

    public double ProgressValue
    {
        get => _progressValue;
        set { _progressValue = value; OnPropertyChanged(nameof(ProgressValue)); }
    }

    public int FilesFound
    {
        get => _filesFound;
        set { _filesFound = value; OnPropertyChanged(nameof(FilesFound)); }
    }

    public int FilesMoved
    {
        get => _filesMoved;
        set { _filesMoved = value; OnPropertyChanged(nameof(FilesMoved)); }
    }

    public int FilesSkipped
    {
        get => _filesSkipped;
        set { _filesSkipped = value; OnPropertyChanged(nameof(FilesSkipped)); }
    }

    public bool CanUndo => _undoService.GetLast() != null;

    public bool CanSort => !string.IsNullOrWhiteSpace(SourceFolder) && Directory.Exists(SourceFolder) &&
                           (!DryRun && (!string.IsNullOrWhiteSpace(DestinationFolder) || SortInPlace) || DryRun);

    public IEnumerable<SortMode> SortModes => Enum.GetValues<SortMode>();

    public string[] SortModeLabels => new[]
    {
        "By Type (Extension)",
        "By Date",
        "By Size",
        "By Custom Rules",
        "Sort In Place"
    };

    public IEnumerable<ConflictPolicy> ConflictPolicies => Enum.GetValues<ConflictPolicy>();

    public ConflictPolicy ConflictPolicy
    {
        get => _conflictPolicy;
        set { _conflictPolicy = value; OnPropertyChanged(nameof(ConflictPolicy)); }
    }

    public FilterOptions Filters
    {
        get => _filters;
        set { _filters = value; OnPropertyChanged(nameof(Filters)); }
    }

    public bool SortInPlace
    {
        get => _sortInPlace;
        set { _sortInPlace = value; OnPropertyChanged(nameof(SortInPlace)); OnPropertyChanged(nameof(CanSort)); }
    }

    public WipeMethod WipeMethod
    {
        get => _wipeMethod;
        set { _wipeMethod = value; OnPropertyChanged(nameof(WipeMethod)); }
    }

    public RecycleBinMode RecycleBinMode
    {
        get => _recycleBinMode;
        set { _recycleBinMode = value; OnPropertyChanged(nameof(RecycleBinMode)); }
    }

    public bool UseProtectedPaths
    {
        get => _useProtectedPaths;
        set { _useProtectedPaths = value; OnPropertyChanged(nameof(UseProtectedPaths)); }
    }

    public IEnumerable<WipeMethod> WipeMethods => Enum.GetValues<WipeMethod>();

    public IEnumerable<RecycleBinMode> RecycleBinModes => Enum.GetValues<RecycleBinMode>();

    private void LoadSettings()
    {
        var settings = _settingsService.Load();
        SourceFolder = settings.LastSourceFolder;
        DestinationFolder = settings.LastDestinationFolder;
        SortMode = settings.SortMode;
        Recursive = settings.Recursive;
        DryRun = settings.DryRunDefault;
        SkipLocked = settings.SkipLocked;
        CleanEmptyFolders = settings.CleanEmptyFolders;
        DarkMode = settings.DarkMode;
        ConflictPolicy = settings.ConflictPolicy;
        Filters = settings.Filters ?? new FilterOptions();
        SortInPlace = settings.SortInPlace;
        WipeMethod = settings.WipeMethod;
        RecycleBinMode = settings.RecycleBinMode;
        UseProtectedPaths = settings.UseProtectedPaths;
    }

    private void SaveSettings()
    {
        var settings = new AppSettings
        {
            LastSourceFolder = SourceFolder,
            LastDestinationFolder = DestinationFolder,
            SortMode = SortMode,
            Recursive = Recursive,
            DryRunDefault = DryRun,
            SkipLocked = SkipLocked,
            CleanEmptyFolders = CleanEmptyFolders,
            DarkMode = DarkMode,
            ConflictPolicy = ConflictPolicy,
            Filters = Filters,
            SortInPlace = SortInPlace,
            WipeMethod = WipeMethod,
            RecycleBinMode = RecycleBinMode,
            UseProtectedPaths = UseProtectedPaths
        };
        _settingsService.Save(settings);
    }

    private void BrowseSource()
    {
        var folderDialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select the folder containing files to sort",
            SelectedPath = string.IsNullOrEmpty(SourceFolder) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : SourceFolder
        };

        if (folderDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            SourceFolder = folderDialog.SelectedPath;
        }
    }

    private void BrowseDestination()
    {
        var folderDialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select the destination folder",
            SelectedPath = string.IsNullOrEmpty(DestinationFolder) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : DestinationFolder
        };

        if (folderDialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
        {
            DestinationFolder = folderDialog.SelectedPath;
        }
    }

    private async Task PreviewAsync()
    {
        if (string.IsNullOrWhiteSpace(SourceFolder) || !Directory.Exists(SourceFolder))
        {
            System.Windows.MessageBox.Show("Please select a valid source folder.", "File Sorter",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        IsSorting = true;
        PreviewItems.Clear();
        StatusMessage = "Scanning files...";
        FilesFound = 0;
        ProgressValue = 0;

        try
        {
            _cts = new CancellationTokenSource();
            var progress = new Progress<int>(p => ProgressValue = p);

            var results = await _sortEngine.PreviewAsync(SourceFolder, SortMode, Recursive, _customRules, ConflictPolicy, Filters, SortInPlace, 
                UseProtectedPaths ? _protectedPathsService : null, progress, _cts.Token);

            FilesFound = results.Count;
            StatusMessage = $"Found {results.Count} files";

            foreach (var result in results)
            {
                var info = new System.IO.FileInfo(result.SourcePath);
                string fullDestPath = SortInPlace 
                    ? Path.Combine(SourceFolder, result.DestinationPath)
                    : Path.Combine(DestinationFolder, result.DestinationPath);
                
                var item = new SortPreviewItem
                {
                    SourcePath = result.SourcePath,
                    SourceFileName = info.Name,
                    DestinationPath = result.DestinationPath,
                    DestinationFileName = Path.GetFileName(result.DestinationPath),
                    FullDestinationPath = fullDestPath,
                    SizeBytes = result.SizeBytes,
                    SizeFormatted = SortPreviewItem.FormatSize(result.SizeBytes),
                    Status = result.Skipped ? "Skipped" : "Pending",
                    IsDuplicate = result.IsDuplicate,
                    DuplicateGroupId = result.DuplicateGroupId,
                    WillBeSkipped = result.Skipped,
                    SkipReason = result.SkipReason
                };
                PreviewItems.Add(item);
            }

            FilesMoved = results.Count(r => r.Success || !r.Skipped);
            FilesSkipped = results.Count(r => r.Skipped);
            ProgressValue = 100;
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Preview cancelled.";
            ProgressValue = 0;
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Preview failed:\n{ex.Message}", "File Sorter - Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
            ProgressValue = 0;
        }
        finally
        {
            IsSorting = false;
            _cts = null;
        }
    }

    private async Task SortAsync()
    {
        if (!CanSort)
        {
            System.Windows.MessageBox.Show(DryRun
                ? "Please select a valid source folder."
                : "Please select both source and destination folders.",
                "File Sorter", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        // Prevent sorting into source folder or subfolder
        if (!DryRun)
        {
            string sourceFull = Path.GetFullPath(SourceFolder).TrimEnd('\\', '/');
            string destFull = Path.GetFullPath(DestinationFolder).TrimEnd('\\', '/');
            if (destFull.StartsWith(sourceFull, StringComparison.OrdinalIgnoreCase))
            {
                System.Windows.MessageBox.Show("Destination folder cannot be inside the source folder.", "File Sorter",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
        }

        var confirmMsg = DryRun
            ? "This is a dry-run (preview only). No files will be moved. Continue?"
            : $"This will move files from:\n{SourceFolder}\n\nto:\n{DestinationFolder}\n\nAre you sure?";

        var result = System.Windows.MessageBox.Show(confirmMsg, "File Sorter - Confirm",
            MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
            return;

        IsSorting = true;
        PreviewItems.Clear();
        FilesMoved = 0;
        FilesSkipped = 0;
        ProgressValue = 0;
        StatusMessage = "Sorting files...";

        try
        {
            _cts = new CancellationTokenSource();
            var progress = new Progress<int>(p => ProgressValue = p);

            var emptyFoldersToClean = new List<string>();
            var (sortResults, history) = await _sortEngine.SortAsync(
                SourceFolder, DestinationFolder, SortMode, Recursive, DryRun, SkipLocked, CleanEmptyFolders, _customRules,
                ConflictPolicy, Filters, SortInPlace, 
                UseProtectedPaths ? _protectedPathsService : null,
                emptyFoldersToClean, progress, _cts.Token);

            foreach (var r in sortResults)
            {
                var info = new System.IO.FileInfo(r.SourcePath);
                string fullDestPath = SortInPlace
                    ? Path.Combine(SourceFolder, r.DestinationPath)
                    : Path.Combine(DestinationFolder, r.DestinationPath);
                
                var item = new SortPreviewItem
                {
                    SourcePath = r.SourcePath,
                    SourceFileName = info.Name,
                    DestinationPath = r.DestinationPath,
                    DestinationFileName = Path.GetFileName(r.DestinationPath),
                    FullDestinationPath = fullDestPath,
                    SizeBytes = r.SizeBytes,
                    SizeFormatted = SortPreviewItem.FormatSize(r.SizeBytes),
                    Status = r.Success ? "Moved" : (r.Skipped ? "Skipped" : "Error"),
                    IsDuplicate = r.IsDuplicate,
                    DuplicateGroupId = r.DuplicateGroupId,
                    WillBeSkipped = r.Skipped,
                    SkipReason = r.SkipReason ?? r.Error
                };
                PreviewItems.Add(item);

                if (r.Success) FilesMoved++;
                if (r.Skipped) FilesSkipped++;
            }

            if (!DryRun && history != null)
            {
                _undoService.SaveHistory(history);
                OnPropertyChanged(nameof(CanUndo));
                ((RelayCommand)UndoCommand).RaiseCanExecuteChanged();
            }

            SaveSettings();

            StatusMessage = DryRun
                ? $"Preview complete: {FilesMoved} files would be moved, {FilesSkipped} skipped."
                : $"Sort complete: {FilesMoved} files moved, {FilesSkipped} skipped.";

            System.Windows.MessageBox.Show(StatusMessage, "File Sorter", MessageBoxButton.OK,
                DryRun ? MessageBoxImage.Information : MessageBoxImage.Information);
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Sort cancelled.";
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Sort failed:\n{ex.Message}", "File Sorter - Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsSorting = false;
            _cts = null;
        }
    }

    private void UndoLast()
    {
        var entry = _undoService.GetLast();
        if (entry == null)
            return;

        var result = System.Windows.MessageBox.Show(
            $"Undo the last sort operation from:\n{entry.SourceRoot}\n\nThis will move {entry.Moves.Count} files back. Continue?",
            "File Sorter - Undo", MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (result != MessageBoxResult.Yes)
            return;

        try
        {
            _undoService.UndoLast(Path.Combine(_appDataFolder, "undo_history.json"));
            OnPropertyChanged(nameof(CanUndo));
            ((RelayCommand)UndoCommand).RaiseCanExecuteChanged();
            StatusMessage = "Undo complete. Files restored.";
            
            // Log undo
            _ = _fileLogger.LogUndoAsync(entry.Id, entry.Moves.Count);
            
            System.Windows.MessageBox.Show("Undo complete.", "File Sorter", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Undo failed:\n{ex.Message}", "File Sorter - Error",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExportLog()
    {
        if (PreviewItems.Count == 0)
        {
            System.Windows.MessageBox.Show("No items to export.", "File Sorter", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var saveDialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export sort log",
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            FileName = $"FileSorter_Log_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
        };

        if (saveDialog.ShowDialog() == true)
        {
            try
            {
                using var writer = new StreamWriter(saveDialog.FileName);
                writer.WriteLine("Source File,Destination,Size,Status,Reason");
                foreach (var item in PreviewItems)
                {
                    writer.WriteLine($"\"{item.SourceFileName}\",\"{item.DestinationPath}\",{item.SizeFormatted},\"{item.Status}\",\"{item.SkipReason ?? string.Empty}\"");
                }

                StatusMessage = $"Log exported to {saveDialog.FileName}";
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Export failed:\n{ex.Message}", "File Sorter - Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void OpenRulesEditor()
    {
        var editor = new RulesEditorWindow(_customRules, _ruleEngine, _appDataFolder);
        editor.Owner = System.Windows.Application.Current.MainWindow;
        var result = editor.ShowDialog();

        if (result == true && editor.DataContext is RuleEditorViewModel vm)
        {
            _customRules = vm.RuleList;
            _ruleEngine.SaveRules(Path.Combine(_appDataFolder, "rules.json"), _customRules);
            StatusMessage = "Rules updated.";
        }
    }

    private void OpenProfilesWindow()
    {
        var profileVm = new ProfileViewModel(_profileService, _ruleEngine, _appDataFolder);
        var window = new ProfileWindow { DataContext = profileVm };
        window.Owner = System.Windows.Application.Current.MainWindow;
        var result = window.ShowDialog();

        if (result == true && window.DataContext is ProfileViewModel vm)
        {
            var loadedProfile = vm.SelectedProfile;
            if (loadedProfile != null)
            {
                ApplyProfile(loadedProfile);
                _ = _fileLogger.LogProfileActionAsync("Load", loadedProfile.Name);
            }
        }
    }

    private void ApplyProfile(SortProfile profile)
    {
        SourceFolder = profile.SourceFolder;
        DestinationFolder = profile.DestinationFolder;
        SortMode = profile.SortMode;
        Recursive = profile.Recursive;
        DryRun = profile.DryRun;
        SkipLocked = profile.SkipLocked;
        CleanEmptyFolders = profile.CleanEmptyFolders;
        ConflictPolicy = profile.ConflictPolicy;
        Filters = profile.Filters;
        SortInPlace = profile.SortInPlace;
        
        _customRules = new List<SortRule>(profile.CustomRules);
        _ruleEngine.SaveRules(Path.Combine(_appDataFolder, "rules.json"), _customRules);
        
        StatusMessage = $"Profile '{profile.Name}' loaded.";
    }

    public void Cancel()
    {
        _cts?.Cancel();
    }

    private void ManageProtectedPaths()
    {
        var window = new ProtectedPathsWindow(_protectedPathsService);
        window.Owner = System.Windows.Application.Current.MainWindow;
        window.ShowDialog();
    }

    private void OpenCleanerWindow()
    {
        var cleanerVm = new CleanerViewModel(_cleanerService, _protectedPathsService, _fileLogger);
        var window = new CleanerWindow(cleanerVm);
        window.Owner = System.Windows.Application.Current.MainWindow;
        window.ShowDialog();
    }
}
