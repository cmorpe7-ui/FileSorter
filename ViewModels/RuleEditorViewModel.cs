using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using FileSorter.Models;
using FileSorter.Services;
using FileSorter.Views;

namespace FileSorter.ViewModels;

public class RuleEditorViewModel : INotifyPropertyChanged
{
    private readonly IRuleEngine _ruleEngine;
    private readonly string _appDataFolder;
    private bool _isDirty;

    public ObservableCollection<RuleViewModel> Rules { get; } = new();
    public ICommand AddRuleCommand { get; }
    public ICommand RemoveRuleCommand { get; }
    public ICommand MoveUpCommand { get; }
    public ICommand MoveDownCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand ResetToDefaultsCommand { get; }

    public RuleEditorViewModel(List<SortRule> existingRules, IRuleEngine ruleEngine, string appDataFolder)
    {
        _ruleEngine = ruleEngine;
        _appDataFolder = appDataFolder;

        foreach (var rule in existingRules)
        {
            Rules.Add(new RuleViewModel(rule));
        }

        AddRuleCommand = new RelayCommand(_ => AddRule());
        RemoveRuleCommand = new RelayCommand<RuleViewModel>(r => RemoveRule(r));
        MoveUpCommand = new RelayCommand<RuleViewModel>(r => MoveRule(r, -1));
        MoveDownCommand = new RelayCommand<RuleViewModel>(r => MoveRule(r, 1));
        SaveCommand = new RelayCommand(_ => Save());
        CancelCommand = new RelayCommand(_ => Cancel());
        ResetToDefaultsCommand = new RelayCommand(_ => ResetToDefaults());
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public List<SortRule> RuleList => Rules.Select(r => r.ToSortRule()).ToList();

    private void AddRule()
    {
        var newRule = new RuleViewModel(new SortRule
        {
            Name = "New Rule",
            Priority = Rules.Count + 1
        });
        Rules.Add(newRule);
        UpdatePriorities();
        _isDirty = true;
    }

    private void RemoveRule(RuleViewModel? rule)
    {
        if (rule == null) return;
        Rules.Remove(rule);
        UpdatePriorities();
        _isDirty = true;
    }

    private void MoveRule(RuleViewModel? rule, int direction)
    {
        if (rule == null) return;
        int index = Rules.IndexOf(rule);
        int newIndex = index + direction;
        if (newIndex < 0 || newIndex >= Rules.Count) return;

        Rules.Move(index, newIndex);
        UpdatePriorities();
        _isDirty = true;
    }

    private void UpdatePriorities()
    {
        for (int i = 0; i < Rules.Count; i++)
        {
            Rules[i].Priority = i + 1;
        }
    }

    private void Save()
    {
        // Validation
        for (int i = 0; i < Rules.Count; i++)
        {
            var rule = Rules[i];
            if (string.IsNullOrWhiteSpace(rule.Name))
            {
                System.Windows.MessageBox.Show($"Rule at position {i + 1} must have a name.", "Validation Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(rule.DestinationFolder))
            {
                System.Windows.MessageBox.Show($"Rule '{rule.Name}' must have a destination folder.", "Validation Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (!rule.MatchFileName && !rule.MatchExtension && (rule.Extensions == null || rule.Extensions.Length == 0))
            {
                System.Windows.MessageBox.Show($"Rule '{rule.Name}' must match either file name, extension, or have extensions specified.", "Validation Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
        }

        _isDirty = false;
        CloseWindow(true);
    }

    private void Cancel()
    {
        if (_isDirty)
        {
            var result = System.Windows.MessageBox.Show("Discard unsaved changes?", "Unsaved Changes",
                MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes)
                return;
        }
        CloseWindow(false);
    }

    private void ResetToDefaults()
    {
        var result = System.Windows.MessageBox.Show("Reset all rules to defaults? This cannot be undone.", "Confirm Reset",
            MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result != MessageBoxResult.Yes)
            return;

        Rules.Clear();
        var defaults = _ruleEngine.GetDefaultRulesWithExplanations();
        foreach (var rule in defaults)
        {
            Rules.Add(new RuleViewModel(rule));
        }
        UpdatePriorities();
        _isDirty = true;
    }

    private void CloseWindow(bool dialogResult)
    {
        if (System.Windows.Application.Current.Windows.OfType<RulesEditorWindow>().FirstOrDefault() is { } window)
        {
            window.DialogResult = dialogResult;
            window.Close();
        }
    }
}

public class RuleViewModel : INotifyPropertyChanged
{
    private readonly SortRule _rule;

    public RuleViewModel(SortRule rule)
    {
        _rule = rule;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged(string propertyName)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public string Id => _rule.Id;
    public string Name
    {
        get => _rule.Name;
        set { _rule.Name = value; OnPropertyChanged(nameof(Name)); OnPropertyChanged(nameof(MatchType)); OnPropertyChanged(nameof(PatternOrExtensions)); }
    }
    public string Description
    {
        get => _rule.Description;
        set { _rule.Description = value; OnPropertyChanged(nameof(Description)); }
    }
    public string Pattern
    {
        get => _rule.Pattern;
        set { _rule.Pattern = value; OnPropertyChanged(nameof(Pattern)); OnPropertyChanged(nameof(PatternOrExtensions)); }
    }
    public string DestinationFolder
    {
        get => _rule.DestinationFolder;
        set { _rule.DestinationFolder = value; OnPropertyChanged(nameof(DestinationFolder)); }
    }
    public bool IsRegex
    {
        get => _rule.IsRegex;
        set { _rule.IsRegex = value; OnPropertyChanged(nameof(IsRegex)); OnPropertyChanged(nameof(MatchType)); }
    }
    public bool IsEnabled
    {
        get => _rule.IsEnabled;
        set { _rule.IsEnabled = value; OnPropertyChanged(nameof(IsEnabled)); }
    }
    public int Priority
    {
        get => _rule.Priority;
        set { _rule.Priority = value; OnPropertyChanged(nameof(Priority)); }
    }
    public bool MatchFileName
    {
        get => _rule.MatchFileName;
        set { _rule.MatchFileName = value; OnPropertyChanged(nameof(MatchFileName)); OnPropertyChanged(nameof(MatchType)); OnPropertyChanged(nameof(PatternOrExtensions)); }
    }
    public bool MatchExtension
    {
        get => _rule.MatchExtension;
        set { _rule.MatchExtension = value; OnPropertyChanged(nameof(MatchExtension)); OnPropertyChanged(nameof(MatchType)); OnPropertyChanged(nameof(PatternOrExtensions)); }
    }
    public string[]? Extensions
    {
        get => _rule.Extensions;
        set { _rule.Extensions = value; OnPropertyChanged(nameof(Extensions)); OnPropertyChanged(nameof(PatternOrExtensions)); }
    }

    public string ExtensionsText
    {
        get => _rule.Extensions != null ? string.Join(", ", _rule.Extensions) : string.Empty;
        set
        {
            _rule.Extensions = string.IsNullOrWhiteSpace(value)
                ? Array.Empty<string>()
                : value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            OnPropertyChanged(nameof(ExtensionsText));
            OnPropertyChanged(nameof(PatternOrExtensions));
        }
    }

    public string MatchType
    {
        get
        {
            var parts = new List<string>();
            if (MatchFileName) parts.Add("Name");
            if (MatchExtension) parts.Add("Extension");
            if (Extensions?.Length > 0) parts.Add("Ext list");
            if (IsRegex) parts.Add("Regex");
            return parts.Count > 0 ? string.Join(" + ", parts) : "None";
        }
    }

    public string PatternOrExtensions
    {
        get
        {
            if (MatchExtension && Extensions?.Length > 0)
                return ExtensionsText;
            if (MatchFileName)
                return Pattern;
            if (Extensions?.Length > 0)
                return ExtensionsText;
            return string.Empty;
        }
        set
        {
            if (MatchExtension && Extensions?.Length > 0)
                ExtensionsText = value;
            else if (MatchFileName)
                Pattern = value;
            else if (Extensions?.Length > 0)
                ExtensionsText = value;
        }
    }

    public SortRule ToSortRule() => _rule;
}
