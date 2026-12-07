namespace FileSorter.Models;

public class SchedulerConfig
{
    public string Name { get; set; } = string.Empty;
    public string ProfileName { get; set; } = string.Empty;
    public string ScheduleType { get; set; } = "Daily"; // Daily, Weekly, Monthly, Once, OnIdle, OnLogon
    public string ScheduleExpression { get; set; } = string.Empty; // Cron expression or time string
    public bool Enabled { get; set; } = false;
    public DateTime? LastRun { get; set; }
    public DateTime? NextRun { get; set; }
    public int MaxRunTimeMinutes { get; set; } = 60;
    public bool RunOnlyIfNetworkAvailable { get; set; } = true;
    public bool StartWhenAvailable { get; set; } = true;
}