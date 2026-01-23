using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.DependencyInjection;
using Emerald.CoreX.Helpers;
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
    
    public JavaSettings JavaSettings => SS.Settings.Minecraft.Java;
    
    public string JavaInstallationsDescription => 
        JavaSettings.DetectedInstallations.Count > 0 
            ? $"{JavaSettings.DetectedInstallations.Count} {"JavaInstallationsFound".Localize()}"
            : "NoJavaFound".Localize();

    public JavaPage()
    {
        SS = Ioc.Default.GetService<Services.SettingsService>();
        this.InitializeComponent();
        
        // Auto-detect on first load if no installations detected
        if (JavaSettings.DetectedInstallations.Count == 0)
        {
            DetectJavaInstallations();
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

    private void RefreshJava_Click(object sender, RoutedEventArgs e)
    {
        DetectJavaInstallations();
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

    private void DetectJavaInstallations()
    {
        JavaSettings.DetectedInstallations.Clear();

        var searchPaths = new List<string>();

        // Common Java installation locations on Windows
        if (OperatingSystem.IsWindows())
        {
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            
            searchPaths.AddRange(new[]
            {
                Path.Combine(programFiles, "Java"),
                Path.Combine(programFiles, "Eclipse Adoptium"),
                Path.Combine(programFiles, "Eclipse Foundation"),
                Path.Combine(programFiles, "AdoptOpenJDK"),
                Path.Combine(programFiles, "Zulu"),
                Path.Combine(programFiles, "Microsoft"),
                Path.Combine(programFilesX86, "Java"),
                Path.Combine(localAppData, "Programs", "Eclipse Adoptium"),
            });

            // Also check JAVA_HOME
            var javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
            if (!string.IsNullOrEmpty(javaHome) && Directory.Exists(javaHome))
            {
                searchPaths.Add(javaHome);
            }
        }

        foreach (var basePath in searchPaths.Where(Directory.Exists))
        {
            try
            {
                SearchForJava(basePath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Error searching {basePath}: {ex.Message}");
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
    }

    private void SearchForJava(string basePath)
    {
        // Look for java.exe or javaw.exe in bin directories
        var javaPaths = new[] { "bin\\java.exe", "bin\\javaw.exe" };

        // Search immediate subdirectories (like jdk-17, jre1.8.0_xxx, etc.)
        foreach (var dir in Directory.GetDirectories(basePath))
        {
            foreach (var javaRelPath in javaPaths)
            {
                var fullPath = Path.Combine(dir, javaRelPath);
                if (File.Exists(fullPath))
                {
                    var installation = GetJavaInfo(fullPath);
                    if (installation != null && !JavaSettings.DetectedInstallations.Any(j => j.Path == installation.Path))
                    {
                        JavaSettings.DetectedInstallations.Add(installation);
                    }
                }
            }

            // Also check nested directories (like Eclipse Adoptium\jdk-17.0.x-hotspot\bin)
            try
            {
                foreach (var subDir in Directory.GetDirectories(dir))
                {
                    foreach (var javaRelPath in javaPaths)
                    {
                        var fullPath = Path.Combine(subDir, javaRelPath);
                        if (File.Exists(fullPath))
                        {
                            var installation = GetJavaInfo(fullPath);
                            if (installation != null && !JavaSettings.DetectedInstallations.Any(j => j.Path == installation.Path))
                            {
                                JavaSettings.DetectedInstallations.Add(installation);
                            }
                        }
                    }
                }
            }
            catch { /* Ignore permission errors */ }
        }

        // Also check the basePath itself if it has bin/java
        foreach (var javaRelPath in javaPaths)
        {
            var fullPath = Path.Combine(basePath, javaRelPath);
            if (File.Exists(fullPath))
            {
                var installation = GetJavaInfo(fullPath);
                if (installation != null && !JavaSettings.DetectedInstallations.Any(j => j.Path == installation.Path))
                {
                    JavaSettings.DetectedInstallations.Add(installation);
                }
            }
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
