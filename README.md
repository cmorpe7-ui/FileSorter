# FileSorter

A modern Windows WPF application for organizing files by type, date, size, or custom rules. Features live preview, progress tracking, one-click undo, and a visual rules editor.

## Features

| Feature | Description |
|---------|-------------|
| **Sort by Type** | Images, Documents, Videos, Audio, Archives, Executables, Other |
| **Sort by Date** | Groups files into `YYYY-MM` folders by creation date |
| **Sort by Size** | Under 1MB, 1-10MB, 10-100MB, Over 100MB |
| **Custom Rules** | Priority-ordered keyword/regex rules with custom destinations |
| **Live Preview** | See exactly what will move before committing |
| **Progress Bar** | Real-time progress during sort operations |
| **Undo** | One-click revert of the last sort operation |
| **Rules Editor** | Visual drag-to-reorder editor with validation |
| **Clean Empty Folders** | Optional cleanup of empty source subfolders |
| **Cross-Volume Moves** | Automatic copy+delete fallback for different drives |
| **Safety** | Dry-run mode, locked file skip, system file protection, duplicate auto-rename |

## Screenshots

*Add screenshots here*

## Requirements

- Windows 10/11
- .NET 8 Runtime (included in self-contained build) or [.NET 8 SDK](https://dotnet.microsoft.com/download) for development

## Installation

### Option 1: Download Release (Recommended)
1. Go to [Releases](https://github.com/YOUR_USERNAME/FileSorter/releases)
2. Download `FileSorter.exe` from the latest release
3. Run it — no installation needed

### Option 2: Build from Source
```powershell
# Prerequisites: .NET 8 SDK
git clone https://github.com/YOUR_USERNAME/FileSorter.git
cd FileSorter
dotnet publish -c Release -r win-x64 --self-contained false /p:PublishSingleFile=true
# Output: bin\Release\net8.0-windows\win-x64\publish\FileSorter.exe
```

## Usage

1. **Select Source Folder** — folder containing files to organize (e.g., `Downloads`)
2. **Select Destination Folder** — where organized folders will be created
3. **Choose Sort Mode** — Type, Date, Size, or Custom Rules
4. **Configure Options**:
   - **Recursive** — include subfolders
   - **Dry-run** — preview only, no files moved
   - **Skip locked** — gracefully skip files open in other apps
   - **Clean empty folders** — remove empty source subfolders after sort
5. **Click Preview** — review the proposed moves
6. **Click Sort Files** — execute the organization
7. **Undo Last** — revert if needed

## Custom Rules

The **Custom Rules** mode lets you define priority-ordered rules:

| Field | Description |
|-------|-------------|
| **Enabled** | Toggle rule on/off |
| **Name** | Descriptive name |
| **Description** | Shown in rules list |
| **Match** | File name, extension, extension list, or regex |
| **Pattern / Extensions** | Keyword, regex, or comma-separated extensions |
| **Destination** | Relative folder path (e.g., `Finance\Invoices`) |

**First match wins** — rules are evaluated top-to-bottom.

Example rules included:
- `invoice` → `Finance\Invoices`
- `resume` → `Career\Resumes`
- `contract` → `Legal\Contracts`
- Image extensions (`.jpg`, `.png`, etc.) → `Photos`

## Settings & Data

All data stored in `%APPDATA%\FileSorter\`:
- `settings.json` — folder paths, preferences
- `rules.json` — custom rules
- `undo_history.json` — last 50 sort operations for undo

## Keyboard Shortcuts

| Shortcut | Action |
|----------|--------|
| `Ctrl+P` | Preview |
| `Ctrl+S` | Sort Files |
| `Ctrl+Z` | Undo Last |
| `Ctrl+E` | Export Log |
| `Ctrl+R` | Open Rules Editor |

## Development

### Project Structure
```
FileSorter/
├── Services/           # Core logic (separated by responsibility)
│   ├── FileEnumerator.cs       # Async file enumeration
│   ├── DestinationResolver.cs  # Sort mode resolution
│   ├── FileMover.cs            # Move with cross-volume support
│   ├── SortEngine.cs           # Orchestration + progress
│   ├── RuleEngine.cs           # Rule persistence
│   ├── UndoService.cs          # History management
│   └── SettingsService.cs      # Settings persistence
├── ViewModels/         # MVVM view models
├── Views/              # Custom windows (Rules Editor)
├── Models/             # Data models
├── Converters/         # XAML value converters
└── Resources/          # Styles, themes
```

### Build Commands
```powershell
dotnet build -c Release          # Debug build
dotnet publish -c Release -r win-x64 --self-contained false /p:PublishSingleFile=true  # Release exe
```

## License

MIT License — feel free to use, modify, and distribute.

## Contributing

1. Fork the repo
2. Create a feature branch
3. Make your changes
4. Submit a PR

## Acknowledgments

- Built with .NET 8, WPF, CommunityToolkit.Mvvm
- Icons from Segoe MDL2 Assets (system font)
- Inspired by the need to tame chaotic Downloads folders
