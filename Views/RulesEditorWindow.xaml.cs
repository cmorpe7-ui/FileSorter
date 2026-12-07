using System.Windows;

namespace FileSorter.Views;

public partial class RulesEditorWindow : Window
{
    public RulesEditorWindow(List<FileSorter.Models.SortRule> existingRules,
        FileSorter.Services.IRuleEngine ruleEngine, string appDataFolder)
    {
        InitializeComponent();
        DataContext = new FileSorter.ViewModels.RuleEditorViewModel(existingRules, ruleEngine, appDataFolder);
        StateChanged += RulesEditorWindow_StateChanged;
    }

    private void RulesEditorWindow_StateChanged(object? sender, System.EventArgs e)
    {
        if (MaximizeButton != null)
        {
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
