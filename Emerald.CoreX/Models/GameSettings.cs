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
using Windows.System.Diagnostics;

namespace Emerald.CoreX.Models;
public partial class GameSettings : ObservableObject
{
    [JsonIgnore]
    public double MaxRAMinGB => Math.Round((EffectiveMaximumRamMb / 1024.00), 2);

    /// <summary>
    /// Gets the effective maximum RAM in MB, considering auto memory allocation
    /// </summary>
    [JsonIgnore]
    public int EffectiveMaximumRamMb => _useAutoMemory ? CalculateAutoMemoryMb() : _maximumRamMb;

    /// <summary>
    /// Whether to use automatic memory allocation based on available system RAM
    /// </summary>
    [NotifyPropertyChangedFor(nameof(MaxRAMinGB))]
    [NotifyPropertyChangedFor(nameof(EffectiveMaximumRamMb))]
    [ObservableProperty]
    private bool _useAutoMemory = true;

    [NotifyPropertyChangedFor(nameof(MaxRAMinGB))]
    [NotifyPropertyChangedFor(nameof(EffectiveMaximumRamMb))]
    [ObservableProperty]
    private int _maximumRamMb = 2048;

    [ObservableProperty]
    private int _minimumRamMb;

    /// <summary>
    /// Calculates the optimal memory allocation based on available system RAM (like PCL)
    /// </summary>
    /// <returns>Recommended memory in MB</returns>
    public static int CalculateAutoMemoryMb()
    {
        try
        {
            // Use PerformanceInformation to get accurate memory info
            var memInfo = new MEMORYSTATUSEX();
            memInfo.dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            
            if (!GlobalMemoryStatusEx(ref memInfo))
            {
                // Fallback to SystemDiagnosticInfo if native call fails
                return CalculateAutoMemoryMbFallback();
            }

            // Get total and available physical memory in MB
            var totalMb = (int)(memInfo.ullTotalPhys / (1024 * 1024));
            var availableMb = (int)(memInfo.ullAvailPhys / (1024 * 1024));

            // PCL-like algorithm: allocate based on available memory
            // The goal is to use as much memory as possible while leaving enough for the system
            int recommended;

            if (availableMb <= 2048)
            {
                // Very low available memory: be conservative
                recommended = Math.Max(1024, availableMb - 1024);
            }
            else if (availableMb <= 4096)
            {
                // Low available memory: leave 1.5GB for system
                recommended = availableMb - 1536;
            }
            else if (availableMb <= 8192)
            {
                // Medium available memory: leave 2GB for system
                recommended = availableMb - 2048;
            }
            else if (availableMb <= 16384)
            {
                // Good available memory: leave 2.5GB for system, cap at 12GB
                recommended = Math.Min(availableMb - 2560, 12288);
            }
            else
            {
                // High available memory: leave 3GB for system, cap at 16GB
                recommended = Math.Min(availableMb - 3072, 16384);
            }

            // Ensure we don't exceed 80% of total system RAM
            var maxAllowed = (int)(totalMb * 0.80);
            recommended = Math.Min(recommended, maxAllowed);

            // Ensure minimum of 2GB and round to 512MB increments for cleaner values
            recommended = Math.Max(2048, recommended);
            recommended = (recommended / 512) * 512;

            return recommended;
        }
        catch
        {
            // Fallback to safe default if memory detection fails
            return 4096;
        }
    }

    /// <summary>
    /// Fallback method using SystemDiagnosticInfo
    /// </summary>
    private static int CalculateAutoMemoryMbFallback()
    {
        try
        {
            var report = SystemDiagnosticInfo.GetForCurrentSystem()?.MemoryUsage?.GetReport();
            if (report == null) return 4096;

            var totalPhysical = (long)report.TotalPhysicalSizeInBytes;
            var totalMb = (int)(totalPhysical / (1024 * 1024));

            // Since we can't get accurate available memory, use percentage of total
            // Assume 50% of total RAM is available on average
            int recommended;
            
            if (totalMb <= 8192)
            {
                recommended = totalMb / 2; // 50% of total
            }
            else if (totalMb <= 16384)
            {
                recommended = Math.Min((int)(totalMb * 0.5), 8192);
            }
            else
            {
                recommended = Math.Min((int)(totalMb * 0.5), 12288);
            }

            recommended = Math.Max(2048, recommended);
            recommended = (recommended / 512) * 512;

            return recommended;
        }
        catch
        {
            return 4096;
        }
    }

    // Native Windows API for accurate memory information
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    /// <summary>
    /// Gets current available memory in MB for display purposes
    /// </summary>
    [JsonIgnore]
    public static int CurrentAvailableMemoryMb
    {
        get
        {
            try
            {
                var memInfo = new MEMORYSTATUSEX();
                memInfo.dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                
                if (GlobalMemoryStatusEx(ref memInfo))
                {
                    return (int)(memInfo.ullAvailPhys / (1024 * 1024));
                }
                return 0;
            }
            catch
            {
                return 0;
            }
        }
    }

    /// <summary>
    /// Gets total system memory in MB
    /// </summary>
    [JsonIgnore]
    public static int TotalSystemMemoryMb
    {
        get
        {
            try
            {
                var memInfo = new MEMORYSTATUSEX();
                memInfo.dwLength = (uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                
                if (GlobalMemoryStatusEx(ref memInfo))
                {
                    return (int)(memInfo.ullTotalPhys / (1024 * 1024));
                }
                return 0;
            }
            catch
            {
                return 0;
            }
        }
    }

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
        // Use effective RAM which considers auto memory allocation
        var effectiveMaxRam = _useAutoMemory ? CalculateAutoMemoryMb() : _maximumRamMb;
        
        var opt = new MLaunchOption
        {
            MaximumRamMb = effectiveMaxRam,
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
        var game = new GameSettings();
        game._useAutoMemory = true; // Default to auto memory for new instances
        game._maximumRamMb = option.MaximumRamMb > 0 ? option.MaximumRamMb : 2048;
        game._minimumRamMb = option.MinimumRamMb;
        game._dockName = option.DockName;
        game._isDemo = option.IsDemo;
        game._screenWidth = option.ScreenWidth;
        game._screenHeight = option.ScreenHeight;
        game._fullScreen = option.FullScreen;
        game._quickPlayPath = option.QuickPlayPath;
        game._quickPlaySingleplayer = option.QuickPlaySingleplayer;
        game._quickPlayRealms = option.QuickPlayRealms;
        game._serverIp = option.ServerIp;
        game._serverPort = option.ServerPort;

        game.JVMArgs.Clear();
        foreach (var arg in option.ExtraJvmArguments)
        {
            game.JVMArgs.Add(arg.ToString());
        }

        return game;
    }
}
