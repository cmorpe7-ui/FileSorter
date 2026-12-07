using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using FileSorter.Services;
using FileSorter.ViewModels;

namespace FileSorter;

public class Program
{
    [STAThread]
    public static async Task<int> Main(string[] args)
    {
        // Check if running in CLI mode (has arguments and not just GUI launch)
        if (args.Length > 0)
        {
            // Check if it's a CLI-specific argument (not just WPF launch args)
            bool isCliMode = args.Any(a => a.StartsWith("--") || a.StartsWith("-") || a.Equals("help", StringComparison.OrdinalIgnoreCase));
            
            if (isCliMode)
            {
                return await RunCliAsync(args);
            }
        }

        // Run GUI mode
        return RunGui();
    }

    private static async Task<int> RunCliAsync(string[] args)
    {
        var fileLogger = new FileLogger();
        var profileService = new ProfileService(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FileSorter"));
        var sortEngine = new SortEngine(fileLogger: fileLogger);
        var cliService = new CliService(sortEngine, fileLogger, profileService);

        return await cliService.RunAsync(args);
    }

    private static int RunGui()
    {
        var app = new App();
        app.InitializeComponent();
        return app.Run();
    }
}