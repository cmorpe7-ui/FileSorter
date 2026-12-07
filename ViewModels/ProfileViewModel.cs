using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Forms;
using FileSorter.Models;
using FileSorter.Services;
using FileSorter.Views;

namespace FileSorter.ViewModels;

public class ProfileViewModel : INotifyPropertyChanged
{
    private readonly ProfileService _profileService;
    private readonly IRuleEngine _ruleEngine;
    private readonly string _appDataFolder;
    private SortProfile _selectedProfile;

    public ProfileViewModel(ProfileService profileService, IRuleEngine ruleEngine, string appDataFolder)
    {
        _profileService = profileService;
        _ruleEngine = ruleEngine;
        _appDataFolder = appDataFolder;

        Profiles = new ObservableCollection<SortProfile>(_profileService.Profiles);
        
        NewProfileCommand = new RelayCommand(_ => CreateNewProfile());
        SaveProfileCommand = new RelayCommand(async _ => await SaveCurrentProfileAsync(), _ => SelectedProfile != null);
        DeleteProfileCommand = new RelayCommand(async _ => await DeleteSelectedProfileAsync(), _ => SelectedProfile != null);
        LoadProfileCommand = new RelayCommand(async _ => await LoadSelectedProfileAsync(), _ => SelectedProfile != null);
        CloseCommand = new RelayCommand(_ => CloseAction?.Invoke());
    }

    public ObservableCollection<SortProfile> Profiles { get; }
    public SortProfile SelectedProfile
    {
        get => _selectedProfile;
        set { _selectedProfile = value; OnPropertyChanged(nameof(SelectedProfile)); }
    }

    public ICommand NewProfileCommand { get; }
    public ICommand SaveProfileCommand { get; }
    public ICommand DeleteProfileCommand { get; }
    public ICommand LoadProfileCommand { get; }
    public ICommand CloseCommand { get; }

    public Action? CloseAction { get; set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private void CreateNewProfile()
    {
        var newProfile = new SortProfile
        {
            Name = $"Profile {Profiles.Count + 1}",
            SourceFolder = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            SortMode = SortMode.ByType,
            Recursive = true,
            DryRun = true,
            SkipLocked = true,
            CleanEmptyFolders = false,
            ConflictPolicy = ConflictPolicy.Rename,
            Filters = new FilterOptions(),
            CustomRules = new(),
            SortInPlace = false
        };
        Profiles.Add(newProfile);
        SelectedProfile = newProfile;
    }

    private async Task SaveCurrentProfileAsync()
    {
        if (SelectedProfile == null) return;

        if (string.IsNullOrWhiteSpace(SelectedProfile.Name))
        {
            System.Windows.MessageBox.Show("Profile name cannot be empty.", "File Sorter", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (!SelectedProfile.IsValid)
        {
            System.Windows.MessageBox.Show("Invalid profile: source folder must exist, and destination folder must exist (unless Sort In Place).", "File Sorter", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        await _profileService.AddProfileAsync(SelectedProfile);
        System.Windows.MessageBox.Show($"Profile '{SelectedProfile.Name}' saved.", "File Sorter", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async Task DeleteSelectedProfileAsync()
    {
        if (SelectedProfile == null) return;

        var result = System.Windows.MessageBox.Show($"Delete profile '{SelectedProfile.Name}'?", "File Sorter", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes) return;

        await _profileService.DeleteProfileAsync(SelectedProfile.Name);
        Profiles.Remove(SelectedProfile);
        SelectedProfile = Profiles.FirstOrDefault();
    }

    private async Task LoadSelectedProfileAsync()
    {
        if (SelectedProfile == null) return;

        await _profileService.RecordProfileUseAsync(SelectedProfile.Name);
        CloseAction?.Invoke();
    }
}