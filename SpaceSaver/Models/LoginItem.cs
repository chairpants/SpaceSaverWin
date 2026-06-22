using SpaceSaver.Utilities;

namespace SpaceSaver.Models;

// A program that runs at startup. The macOS app reads LaunchAgents and
// SMAppService; on Windows the equivalents are the Run registry keys and the
// Startup folders. Disabling toggles the source entry.
public sealed class LoginItem : ObservableObject
{
    public Guid Id { get; } = Guid.NewGuid();
    public required string Name { get; init; }
    public string? Command { get; init; }          // executable / command line
    public required StartupKind Kind { get; init; }
    public required StartupSource Source { get; init; }

    // Where the entry lives, so we can toggle it:
    public string? RegistryKeyPath { get; init; }   // for registry sources
    public string? ValueName { get; init; }          // registry value name
    public string? FilePath { get; init; }           // for Startup-folder shortcuts

    private bool _isEnabled;
    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetProperty(ref _isEnabled, value);
    }

    public string KindLabel => Kind switch
    {
        StartupKind.CurrentUser => "Current user",
        StartupKind.AllUsers => "All users",
        _ => "Startup",
    };

    public string SourceLabel => Source switch
    {
        StartupSource.RegistryRun => "Registry (Run)",
        StartupSource.StartupFolder => "Startup folder",
        _ => "Startup",
    };

    public string Glyph => "";
}

public enum StartupKind { CurrentUser, AllUsers }

public enum StartupSource { RegistryRun, StartupFolder }
