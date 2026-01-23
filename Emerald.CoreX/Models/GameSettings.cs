using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using CmlLib.Core.FileExtractors;
using CmlLib.Core.ProcessBuilder;
using Emerald.CoreX.Helpers;
using CommunityToolkit.Mvvm.ComponentModel;
using System.Runtime.Serialization;

namespace Emerald.CoreX.Models;
public partial class GameSettings : ObservableObject
{
    [JsonIgnore]
    public double MaxRAMinGB => Math.Round((MaximumRamMb / 1024.00), 2);

    [NotifyPropertyChangedFor(nameof(MaxRAMinGB))]
    [ObservableProperty]
    private int _maximumRamMb;

    [ObservableProperty]
    private int _minimumRamMb;

    // Note: DockName generates -Xdock:name which is macOS-only
    // On Windows, this should be null to avoid JVM errors
    [ObservableProperty]
    private string? _dockName = null;

    [ObservableProperty]
    private bool _isDemo;

    [NotifyPropertyChangedFor(nameof(ScreenSizeStatus))]
    [ObservableProperty]
    private int _screenWidth;

    [NotifyPropertyChangedFor(nameof(ScreenSizeStatus))]
    [ObservableProperty]
    private int _screenHeight;

    [NotifyPropertyChangedFor(nameof(ScreenSizeStatus))]
    [ObservableProperty]
    private bool _fullScreen;

    [ObservableProperty]
    private string? _quickPlayPath;

    [ObservableProperty]
    private string? _quickPlaySingleplayer;

    [ObservableProperty]
    private string? _quickPlayRealms;

    [ObservableProperty]
    private string? _serverIp;

    [ObservableProperty]
    private int _serverPort = 25565;

    
    [ObservableProperty]
    private bool _HashCheck;

    [ObservableProperty]
    private bool _AssetsCheck;

    [ObservableProperty]
    private bool _IsAdmin;

    /// <summary>
    /// Custom Java executable path. If empty, the launcher will use auto-detected Java.
    /// </summary>
    [ObservableProperty]
    private string? _customJavaPath;
    
    public ObservableCollection<string> JVMArgs { get; set; } = new();

    
    [JsonIgnore]
    public string ScreenSizeStatus =>
        FullScreen ? "FullScreen".Localize() : ((ScreenWidth > 0 && ScreenHeight > 0) ? $"{ScreenWidth} × {ScreenHeight}" : "Default".Localize());


    public MLaunchOption ToMLaunchOption()
    {
        var opt = new MLaunchOption
        {
            MaximumRamMb = _maximumRamMb,
            MinimumRamMb = _minimumRamMb,
            // DockName (-Xdock:name) is macOS-only, don't set on Windows
            DockName = OperatingSystem.IsMacOS() ? _dockName : null,
            IsDemo = _isDemo,
            ScreenWidth = _screenWidth,
            ScreenHeight = _screenHeight,
            FullScreen = _fullScreen,
            QuickPlayPath = _quickPlayPath,
            QuickPlaySingleplayer = _quickPlaySingleplayer,
            QuickPlayRealms = _quickPlayRealms,
            ServerIp = _serverIp,
            ServerPort = _serverPort
        };
        
        // Set custom Java path if specified
        if (!string.IsNullOrWhiteSpace(_customJavaPath) && File.Exists(_customJavaPath))
        {
            // Prefer javaw.exe over java.exe for GUI applications (no console window)
            var javaPath = _customJavaPath;
            if (javaPath.EndsWith("java.exe", StringComparison.OrdinalIgnoreCase))
            {
                var javawPath = javaPath.Replace("java.exe", "javaw.exe");
                if (File.Exists(javawPath))
                {
                    javaPath = javawPath;
                }
            }
            opt.JavaPath = javaPath;
        }
        
        // Note: ExtraJvmArguments are handled by CmlLib internally
        // User-defined JVM arguments from JVMArgs collection can be added if needed
        // but we avoid adding custom MArgument objects as they may not serialize correctly
        
        return opt;
    }

    public static GameSettings FromMLaunchOption(MLaunchOption option)
    {
        var game = new GameSettings
        {
            MaximumRamMb = option.MaximumRamMb,
            MinimumRamMb = option.MinimumRamMb,
            DockName = option.DockName,
            IsDemo = option.IsDemo,
            ScreenWidth = option.ScreenWidth,
            ScreenHeight = option.ScreenHeight,
            FullScreen = option.FullScreen,
            QuickPlayPath = option.QuickPlayPath,
            QuickPlaySingleplayer = option.QuickPlaySingleplayer,
            QuickPlayRealms = option.QuickPlayRealms,
            ServerIp = option.ServerIp,
            ServerPort = option.ServerPort
        };

        game.JVMArgs.Clear();
        foreach (var arg in option.ExtraJvmArguments)
        {
            game.JVMArgs.Add(arg.ToString());
        }

        return game;
    }
}
