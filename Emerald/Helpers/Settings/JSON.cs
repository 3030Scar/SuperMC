using CmlLib.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using System.Text.Json;
using System.Text.Json.Serialization;
using System;
using System.Collections.Generic;
using Windows.UI;
using CmlLib.Core.ProcessBuilder;
using Emerald.CoreX.Models;
using Emerald.CoreX.Store.Modrinth;
using Emerald.CoreX.Helpers;
namespace Emerald.Helpers.Settings.JSON;

public class JSON : Models.Model
{
    public string Serialize()
        => JsonSerializer.Serialize(this);
}

public class SettingsBackup : JSON
{
    public string Backup { get; set; }
    public string Name { get; set; }
    public DateTime Time { get; set; }
    // ik there is Time.ToString() lol
    public string DateString => $"{Time.ToLongDateString()} {Time.ToShortTimeString()}";
}

public class Backups : JSON
{
    public SettingsBackup[] AllBackups { get; set; } = Array.Empty<SettingsBackup>();
    public string APIVersion { get; private set; } = "1.0";
}

public partial class Settings : JSON
{
    public static Settings CreateNew() => new()
    {
        App = new()
        {
            Discord = new(),
            Appearance = new()
            {
                MicaTintColor = (int)Enums.MicaTintColor.NoColor,
                Theme = (int)ElementTheme.Default
            }
        },
        Minecraft = new()
        {
            Path = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".minecraft"),
           // RAM = DirectResoucres.MaxRAM / 2,
            MCVerionsConfiguration = new(),
            JVM = new(),
            Downloader = new()
            {
                AssetsCheck = true,
                HashCheck = true
            }
        }
    };

    public string APIVersion { get; set; } = DirectResoucres.SettingsAPIVersion;
    public DateTime LastSaved { get; set; } = DateTime.Now;
    public Minecraft Minecraft { get; set; } = new();

    [ObservableProperty]
    private CoreX.Models.GameSettings _GameSettings  = GameSettings.FromMLaunchOption(new MLaunchOption());
    public App App { get; set; } = new();
}

public partial class Minecraft : JSON
{
    public Minecraft()
    {
        JVM.PropertyChanged += (_, _)
            => InvokePropertyChanged();
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != null)
                InvokePropertyChanged();
        };
    }

    [JsonIgnore]
    public double RAMinGB => Math.Round((RAM / 1024.00), 2);

    

    [ObservableProperty]
    private string _Path;

    [ObservableProperty]
    private int _RAM;

    [ObservableProperty]
    private bool _IsAdmin;

    public Downloader Downloader { get; set; } = new();

    public MCVerionsConfiguration MCVerionsConfiguration { get; set; }

    public JVM JVM { get; set; } = new();
    
    public JavaSettings Java { get; set; } = new();

    public bool ReadLogs()
        => JVM.GameLogs && !IsAdmin;
}

public class Account : JSON
{
    public string Type { get; set; }
    public string Username { get; set; }
    public string AccessToken { get; set; }
    public string ClientToken { get; set; }
    public string UUID { get; set; }
    public bool LastAccessed { get; set; }
}

public partial class Downloader : JSON
{
    [ObservableProperty]
    private bool _HashCheck;

    [ObservableProperty]
    private bool _AssetsCheck;
}

public partial class JVM : JSON
{
    public JVM()
    {
        this.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != null)
                this.InvokePropertyChanged();
        };
    }

    [ObservableProperty]
    private string[] _Arguments;

    [ObservableProperty]
    private double _ScreenWidth;

    [ObservableProperty]
    private double _ScreenHeight;

    [ObservableProperty]
    private bool _FullScreen;

    [ObservableProperty]
    private bool _GameLogs;

    [JsonIgnore]
    public string ScreenSizeStatus =>
             FullScreen ? "FullScreen".Localize() : ((ScreenWidth > 0 && ScreenHeight > 0) ? $"{ScreenWidth} × {ScreenHeight}" : "Default".Localize());

    [JsonIgnore]
    public bool SetSize => !(ScreenSizeStatus == "FullScreen".Localize() || ScreenSizeStatus == "Default".Localize());
}

public class App : JSON
{
    public Appearance Appearance { get; set; } = new();
    public bool AutoLogin { get; set; } = true;
    public Discord Discord { get; set; } = new();
    public Updates Updates { get; set; } = new();
    public bool AutoClose { get; set; }
    public bool HideOnLaunch { get; set; }
    public bool WindowsHello { get; set; }
}
public class Updates : JSON
{
    public bool CheckAtStartup { get; set; } = true;
    public bool AutoDownload { get; set; }
    public bool IncludePreReleases { get; set; }
}
public class Discord : JSON
{
}
public partial class MCVerionsConfiguration : JSON
{
    [ObservableProperty]
    private bool _Release = true;

    [ObservableProperty]
    private bool _Custom = false;

    [ObservableProperty]
    private bool _OldBeta = false;

    [ObservableProperty]
    private bool _OldAlpha = false;

    [ObservableProperty]
    private bool _Snapshot = false;
}

public partial class Appearance : JSON
{
    [ObservableProperty]
    private int _NavIconType = 1;

    public bool ShowFontIcons => NavIconType == 0;

    [ObservableProperty]
    private int _Theme;

    [ObservableProperty]
    private int _MicaTintColor;

    [ObservableProperty]
    private int _MicaType = 0;

    [ObservableProperty]
    private Color? _CustomMicaTintColor;


    [ObservableProperty]
    private int _TintOpacity = 10;

    public Appearance()
    {
        this.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != null)
                this.InvokePropertyChanged();
        };
    }
}

/// <summary>
/// Represents a detected Java installation
/// </summary>
public class JavaInstallation : JSON
{
    public string Path { get; set; } = string.Empty;
    public string Version { get; set; } = string.Empty;
    public string Architecture { get; set; } = string.Empty;
    public bool Is64Bit { get; set; }
    public string DisplayName => $"Java {Version} ({Architecture})";
}

/// <summary>
/// Settings for Java runtime management
/// </summary>
public partial class JavaSettings : JSON
{
    public JavaSettings()
    {
        this.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != null)
                this.InvokePropertyChanged();
        };
    }

    /// <summary>
    /// Whether to use the bundled runtime that CmlLib downloads
    /// </summary>
    [ObservableProperty]
    private bool _useAutoDetect = true;

    /// <summary>
    /// Custom Java executable path (when UseAutoDetect is false)
    /// </summary>
    [ObservableProperty]
    private string _customJavaPath = string.Empty;

    /// <summary>
    /// List of detected Java installations
    /// </summary>
    public List<JavaInstallation> DetectedInstallations { get; set; } = new();

    /// <summary>
    /// Minimum required Java version for legacy versions (1.7.10 etc)
    /// </summary>
    [ObservableProperty]
    private string _legacyJavaPath = string.Empty;

    /// <summary>
    /// Java path for modern versions (1.17+)
    /// </summary>
    [ObservableProperty]
    private string _modernJavaPath = string.Empty;
}
