namespace FileSorter.Models;

public class WindowState
{
    public double Width { get; set; } = 1200;
    public double Height { get; set; } = 800;
    public double Left { get; set; } = -1; // -1 = center screen
    public double Top { get; set; } = -1;
    public bool IsMaximized { get; set; } = false;
}