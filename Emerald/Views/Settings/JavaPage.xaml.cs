using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using Emerald.CoreX.Helpers;
using Emerald.CoreX.Services;
using Emerald.Helpers;
using Emerald.Helpers.Settings.JSON;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;

namespace Emerald.Views.Settings;

public sealed partial class JavaPage : Page
{
    private readonly Services.SettingsService SS;
    private readonly IJavaRuntimeService _javaRuntimeService;
    
    public JavaSettings JavaSettings => SS.Settings.Minecraft.Java;
    
    public string JavaInstallationsDescription => 
        JavaSettings.DetectedInstallations.Count > 0 
            ? $"{JavaSettings.DetectedInstallations.Count} {"JavaInstallationsFound".Localize()}"
            : "NoJavaFound".Localize();

    public JavaPage()
    {
        SS = Ioc.Default.GetService<Services.SettingsService>();
        _javaRuntimeService = Ioc.Default.GetService<IJavaRuntimeService>();
        
        this.InitializeComponent();
        
        // Auto-detect on first load if no installations detected
        if (JavaSettings.DetectedInstallations.Count == 0)
        {
            _ = DetectJavaInstallationsAsync();
        }
        
        UpdateNoJavaVisibility();
    }

    private void UpdateNoJavaVisibility()
    {
        NoJavaCard.Visibility = JavaSettings.DetectedInstallations.Count == 0 
            ? Visibility.Visible 
            : Visibility.Collapsed;
    }

    private async void BrowseJava_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".exe");
            picker.FileTypeFilter.Add("*");
            picker.SuggestedStartLocation = PickerLocationId.ComputerFolder;

            // Get the window handle
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(App.Current.MainWindow);
            WinRT.Interop.InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSingleFileAsync();
            if (file != null)
            {
                JavaSettings.CustomJavaPath = file.Path;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error browsing for Java: {ex.Message}");
        }
    }

    private async void RefreshJava_Click(object sender, RoutedEventArgs e)
    {
        await DetectJavaInstallationsAsync();
        UpdateNoJavaVisibility();
    }

    private void CopyJavaPath_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string path)
        {
            var dataPackage = new DataPackage();
            dataPackage.SetText(path);
            Clipboard.SetContent(dataPackage);
        }
    }

    private async Task DetectJavaInstallationsAsync()
    {
        try
        {
            Debug.WriteLine("Starting Java detection using JavaRuntimeService...");
            
            // Use the service for comprehensive detection
            var detectedPaths = await _javaRuntimeService.DetectInstalledJavaAsync();
            
            Debug.WriteLine($"JavaRuntimeService detected {detectedPaths.Count} Java installations");
            
            JavaSettings.DetectedInstallations.Clear();
            
            foreach (var javaPath in detectedPaths)
            {
                Debug.WriteLine($"Processing detected Java: {javaPath}");
                
                var installation = GetJavaInfo(javaPath);
                if (installation != null)
                {
                    JavaSettings.DetectedInstallations.Add(installation);
                    Debug.WriteLine($"Added Java {installation.Version} from {javaPath}");
                }
            }

            // Sort by version (newest first)
            var sorted = JavaSettings.DetectedInstallations
                .OrderByDescending(j => j.Version)
                .ThenByDescending(j => j.Is64Bit)
                .ToList();
            
            JavaSettings.DetectedInstallations.Clear();
            foreach (var java in sorted)
            {
                JavaSettings.DetectedInstallations.Add(java);
            }
            
            Debug.WriteLine($"Final count: {JavaSettings.DetectedInstallations.Count} Java installations");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error in DetectJavaInstallationsAsync: {ex}");
        }
    }

    private JavaInstallation? GetJavaInfo(string javaPath)
    {
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = javaPath,
                Arguments = "-version",
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var process = Process.Start(startInfo);
            if (process == null) return null;

            // Java outputs version info to stderr
            var output = process.StandardError.ReadToEnd();
            process.WaitForExit(5000);

            if (string.IsNullOrEmpty(output))
            {
                output = process.StandardOutput.ReadToEnd();
            }

            var version = ParseJavaVersion(output);
            var is64Bit = output.Contains("64-Bit") || output.Contains("64-bit");

            return new JavaInstallation
            {
                Path = javaPath,
                Version = version ?? "Unknown",
                Architecture = is64Bit ? "x64" : "x86",
                Is64Bit = is64Bit
            };
        }
        catch
        {
            // If we can't get version info, still record the path
            return new JavaInstallation
            {
                Path = javaPath,
                Version = "Unknown",
                Architecture = "Unknown",
                Is64Bit = false
            };
        }
    }

    private string? ParseJavaVersion(string output)
    {
        // Parse version from output like:
        // java version "1.8.0_xxx"
        // openjdk version "17.0.x" 
        // java version "21.0.x"

        var lines = output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        foreach (var line in lines)
        {
            if (line.Contains("version"))
            {
                var start = line.IndexOf('"');
                var end = line.LastIndexOf('"');
                if (start >= 0 && end > start)
                {
                    return line.Substring(start + 1, end - start - 1);
                }
            }
        }
        return null;
    }
}
