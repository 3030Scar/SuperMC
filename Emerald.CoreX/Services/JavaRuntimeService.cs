using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using CmlLib.Core;
using CmlLib.Core.Java;
using Microsoft.Extensions.Logging;

namespace Emerald.CoreX.Services;

public interface IJavaRuntimeService
{
    Task<string?> EnsureJavaForVersionAsync(string minecraftVersion, MinecraftPath gamePath);
    Task<List<string>> DetectInstalledJavaAsync();
    bool IsJavaInstalled(string javaPath);
}

public class JavaRuntimeService : IJavaRuntimeService
{
    private readonly ILogger<JavaRuntimeService> _logger;
    private readonly HttpClient _httpClient;

    public JavaRuntimeService(ILogger<JavaRuntimeService> logger)
    {
        _logger = logger;
        _httpClient = new HttpClient();
    }

    /// <summary>
    /// Ensures Java is available for the specified Minecraft version. Downloads if needed.
    /// </summary>
    /// <param name="minecraftVersion">The Minecraft version (e.g., "1.7.10", "1.20.1")</param>
    /// <param name="gamePath">The MinecraftPath for the game</param>
    /// <returns>The path to the Java executable, or null if failed</returns>
    public async Task<string?> EnsureJavaForVersionAsync(string minecraftVersion, MinecraftPath gamePath)
    {
        try
        {
            _logger.LogInformation("Ensuring Java for Minecraft version: {Version}", minecraftVersion);

            // Determine required Java version based on Minecraft version
            var requiredJavaVersion = GetRequiredJavaVersion(minecraftVersion);
            _logger.LogInformation("Minecraft {Version} requires Java {JavaVersion}", minecraftVersion, requiredJavaVersion);

            // Check if suitable Java is already installed
            var installedJavas = await DetectInstalledJavaAsync();
            var suitableJava = FindSuitableJava(installedJavas, requiredJavaVersion);

            if (suitableJava != null && IsJavaInstalled(suitableJava))
            {
                _logger.LogInformation("Found suitable Java installation: {Path}", suitableJava);
                return suitableJava;
            }

            // Check runtime folder (CmlLib auto-downloads Java here)
            var runtimePath = GetRuntimeJavaPath(gamePath, requiredJavaVersion);
            if (runtimePath != null && IsJavaInstalled(runtimePath))
            {
                _logger.LogInformation("Found Java in runtime folder: {Path}", runtimePath);
                return runtimePath;
            }

            // Download Java using CmlLib's runtime downloader
            _logger.LogInformation("No suitable Java found, downloading...");
            var downloadedJava = await DownloadJavaRuntimeAsync(gamePath, requiredJavaVersion);

            if (downloadedJava != null && IsJavaInstalled(downloadedJava))
            {
                _logger.LogInformation("Successfully downloaded Java: {Path}", downloadedJava);
                return downloadedJava;
            }

            _logger.LogError("Failed to ensure Java for Minecraft {Version}", minecraftVersion);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error ensuring Java for Minecraft {Version}", minecraftVersion);
            return null;
        }
    }

    /// <summary>
    /// Detects installed Java versions on the system
    /// </summary>
    public async Task<List<string>> DetectInstalledJavaAsync()
    {
        var javas = new HashSet<string>(); // Use HashSet to avoid duplicates

        try
        {
            _logger.LogInformation("Detecting installed Java versions...");

            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                // 1. Check JAVA_HOME environment variable
                var javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
                if (!string.IsNullOrEmpty(javaHome))
                {
                    _logger.LogDebug("Checking JAVA_HOME: {Path}", javaHome);
                    var javaExe = Path.Combine(javaHome, "bin", "java.exe");
                    if (File.Exists(javaExe))
                    {
                        javas.Add(javaExe);
                        _logger.LogInformation("Found Java from JAVA_HOME: {Path}", javaExe);
                    }
                }

                // 2. Check common installation directories - with detailed logging
                var commonBasePaths = new[]
                {
                    @"C:\Program Files\Java",
                    @"C:\Program Files (x86)\Java",
                    @"C:\Program Files\Eclipse Adoptium",
                    @"C:\Program Files\Eclipse Foundation",
                    @"C:\Program Files\AdoptOpenJDK",
                    @"C:\Program Files\Microsoft",
                    @"C:\Program Files\Zulu",
                    @"C:\Program Files\BellSoft",
                    @"C:\Program Files\Amazon Corretto",
                    @"C:\Program Files\Temurin",
                    @"C:\Program Files\Azul",
                    @"C:\Program Files\Semeru",
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Java"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Java"),
                    Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "", "Programs", "Eclipse Adoptium"),
                    Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "", "Microsoft", "OpenJDK"),
                    Path.Combine(Environment.GetEnvironmentVariable("ProgramData") ?? "", "Oracle", "Java")
                };

                foreach (var basePath in commonBasePaths)
                {
                    if (string.IsNullOrEmpty(basePath))
                        continue;

                    _logger.LogDebug("Checking directory: {Path}", basePath);
                    
                    if (!Directory.Exists(basePath))
                    {
                        _logger.LogDebug("Directory does not exist: {Path}", basePath);
                        continue;
                    }

                    try
                    {
                        // Search for Java in subdirectories (e.g., jdk-17, jdk-17.0.9, jre1.8.0_391)
                        var subdirs = Directory.GetDirectories(basePath);
                        _logger.LogDebug("Found {Count} subdirectories in {Path}", subdirs.Length, basePath);
                        
                        foreach (var dir in subdirs)
                        {
                            var javaExe = Path.Combine(dir, "bin", "java.exe");
                            _logger.LogDebug("Checking for java.exe at: {Path}", javaExe);
                            
                            if (File.Exists(javaExe))
                            {
                                javas.Add(javaExe);
                                _logger.LogInformation("Found Java in directory: {Path}", javaExe);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error scanning directory: {Path}", basePath);
                    }
                }

                // 3. Check Windows Registry for installed Java versions
                await Task.Run(() =>
                {
                    try
                    {
                        _logger.LogDebug("Checking Windows Registry for Java installations...");
                        
                        var registryPaths = new[]
                        {
                            @"SOFTWARE\JavaSoft\Java Runtime Environment",
                            @"SOFTWARE\JavaSoft\Java Development Kit",
                            @"SOFTWARE\JavaSoft\JRE",
                            @"SOFTWARE\JavaSoft\JDK",
                            @"SOFTWARE\Eclipse Adoptium\JRE",
                            @"SOFTWARE\Eclipse Adoptium\JDK",
                            @"SOFTWARE\Eclipse Foundation\JDK",
                            @"SOFTWARE\AdoptOpenJDK\JRE",
                            @"SOFTWARE\AdoptOpenJDK\JDK",
                            @"SOFTWARE\Azul Systems\Zulu",
                            @"SOFTWARE\BellSoft\Liberica"
                        };

                        foreach (var regPath in registryPaths)
                        {
                            // Check both 64-bit and 32-bit registry
                            foreach (var view in new[] { Microsoft.Win32.RegistryView.Registry64, Microsoft.Win32.RegistryView.Registry32 })
                            {
                                try
                                {
                                    using var baseKey = Microsoft.Win32.RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, view);
                                    using var key = baseKey.OpenSubKey(regPath);
                                    
                                    if (key != null)
                                    {
                                        _logger.LogDebug("Found registry key: {Path} ({View})", regPath, view);
                                        
                                        foreach (var versionKey in key.GetSubKeyNames())
                                        {
                                            using var verKey = key.OpenSubKey(versionKey);
                                            var javaHomeReg = verKey?.GetValue("JavaHome") as string;
                                            
                                            if (!string.IsNullOrEmpty(javaHomeReg))
                                            {
                                                var javaExe = Path.Combine(javaHomeReg, "bin", "java.exe");
                                                if (File.Exists(javaExe))
                                                {
                                                    javas.Add(javaExe);
                                                    _logger.LogInformation("Found Java from registry ({View}): {Path}", view, javaExe);
                                                }
                                            }
                                        }
                                    }
                                }
                                catch (Exception ex)
                                {
                                    _logger.LogDebug(ex, "Failed to read registry path: {Path} ({View})", regPath, view);
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error reading Java from registry");
                    }
                });

                // 4. Check PATH environment variable
                var pathEnv = Environment.GetEnvironmentVariable("PATH");
                if (!string.IsNullOrEmpty(pathEnv))
                {
                    _logger.LogDebug("Checking PATH environment variable...");
                    var paths = pathEnv.Split(';');
                    foreach (var path in paths)
                    {
                        if (string.IsNullOrWhiteSpace(path))
                            continue;

                        var trimmedPath = path.Trim();
                        var javaExe = Path.Combine(trimmedPath, "java.exe");
                        
                        if (File.Exists(javaExe))
                        {
                            javas.Add(javaExe);
                            _logger.LogInformation("Found Java in PATH: {Path}", javaExe);
                        }
                    }
                }

                // 5. Additional check - scan all drives for Java installations (optional, can be slow)
                // This is a fallback if nothing else works
                if (javas.Count == 0)
                {
                    _logger.LogWarning("No Java found in common locations, checking all drives...");
                    
                    var drives = DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType == DriveType.Fixed);
                    foreach (var drive in drives)
                    {
                        var programFilesPath = Path.Combine(drive.RootDirectory.FullName, "Program Files", "Java");
                        if (Directory.Exists(programFilesPath))
                        {
                            _logger.LogDebug("Checking {Path}", programFilesPath);
                            try
                            {
                                foreach (var dir in Directory.GetDirectories(programFilesPath))
                                {
                                    var javaExe = Path.Combine(dir, "bin", "java.exe");
                                    if (File.Exists(javaExe))
                                    {
                                        javas.Add(javaExe);
                                        _logger.LogInformation("Found Java on drive scan: {Path}", javaExe);
                                    }
                                }
                            }
                            catch (Exception ex)
                            {
                                _logger.LogDebug(ex, "Error scanning drive path: {Path}", programFilesPath);
                            }
                        }
                    }
                }
            }

            _logger.LogInformation("Java detection completed. Found {Count} unique Java installations", javas.Count);
            
            if (javas.Count > 0)
            {
                _logger.LogInformation("Detected Java paths:");
                foreach (var java in javas)
                {
                    _logger.LogInformation("  - {Path}", java);
                }
            }
            else
            {
                _logger.LogWarning("No Java installations detected on this system!");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error detecting installed Java");
        }

        return javas.ToList();
    }

    /// <summary>
    /// Checks if Java exists at the specified path
    /// </summary>
    public bool IsJavaInstalled(string javaPath)
    {
        if (string.IsNullOrWhiteSpace(javaPath))
            return false;

        // Check for java.exe or javaw.exe
        if (File.Exists(javaPath))
            return true;

        // If path is a directory, check for bin/java.exe
        if (Directory.Exists(javaPath))
        {
            var javaExe = Path.Combine(javaPath, "bin", "java.exe");
            var javawExe = Path.Combine(javaPath, "bin", "javaw.exe");
            return File.Exists(javaExe) || File.Exists(javawExe);
        }

        return false;
    }

    private int GetRequiredJavaVersion(string minecraftVersion)
    {
        // Parse version number
        if (!Version.TryParse(minecraftVersion.Split('-')[0], out var version))
        {
            _logger.LogWarning("Could not parse Minecraft version: {Version}, defaulting to Java 8", minecraftVersion);
            return 8;
        }

        // Minecraft 1.18+ requires Java 17
        if (version >= new Version("1.18"))
            return 17;

        // Minecraft 1.17 requires Java 16
        if (version >= new Version("1.17"))
            return 16;

        // Minecraft 1.12+ requires Java 8
        // Legacy versions (1.7.10, 1.8.9, etc.) also work with Java 8
        return 8;
    }

    private string? FindSuitableJava(List<string> installedJavas, int requiredVersion)
    {
        foreach (var javaPath in installedJavas)
        {
            try
            {
                var version = GetJavaVersion(javaPath);
                if (version >= requiredVersion)
                {
                    _logger.LogDebug("Java at {Path} has version {Version} (required: {Required})",
                        javaPath, version, requiredVersion);
                    return javaPath;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to check Java version for {Path}", javaPath);
            }
        }

        return null;
    }

    private int GetJavaVersion(string javaPath)
    {
        try
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = javaPath,
                    Arguments = "-version",
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            process.Start();
            var output = process.StandardError.ReadToEnd();
            process.WaitForExit();

            // Parse version from output (e.g., "java version "1.8.0_391"" or "openjdk version "17.0.9"")
            var lines = output.Split('\n');
            if (lines.Length > 0)
            {
                var versionLine = lines[0];
                if (versionLine.Contains("version"))
                {
                    var start = versionLine.IndexOf('"') + 1;
                    var end = versionLine.IndexOf('"', start);
                    var versionString = versionLine.Substring(start, end - start);

                    // Handle "1.8.0" format (legacy)
                    if (versionString.StartsWith("1."))
                    {
                        var parts = versionString.Split('.');
                        if (parts.Length >= 2 && int.TryParse(parts[1], out var majorVersion))
                            return majorVersion;
                    }
                    // Handle "17.0.9" format (modern)
                    else
                    {
                        var parts = versionString.Split('.');
                        if (parts.Length >= 1 && int.TryParse(parts[0], out var majorVersion))
                            return majorVersion;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get Java version from {Path}", javaPath);
        }

        return 0;
    }

    private string? GetRuntimeJavaPath(MinecraftPath gamePath, int javaVersion)
    {
        try
        {
            var runtimeFolder = Path.Combine(gamePath.BasePath, "runtime");
            if (!Directory.Exists(runtimeFolder))
                return null;

            // Look for Java in runtime folder structure
            // CmlLib downloads to: runtime/<os>-<arch>/<runtime-name>/bin/java.exe
            var arch = Environment.Is64BitOperatingSystem ? "x64" : "x86";
            var os = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "windows" : "linux";

            // Map Java version to runtime name (prioritize matching the required version)
            var runtimeNames = javaVersion switch
            {
                17 => new[] { "java-runtime-gamma", "java-runtime-beta" }, // Java 17
                16 => new[] { "java-runtime-alpha" }, // Java 16
                8 => new[] { "jre-legacy" }, // Java 8
                _ => new[] { "jre-legacy", "java-runtime-gamma", "java-runtime-beta", "java-runtime-alpha" }
            };

            // Check for the specific Java version required first
            foreach (var runtimeName in runtimeNames)
            {
                var javaExe = Path.Combine(runtimeFolder, os + "-" + arch, runtimeName, "bin", "java.exe");
                if (File.Exists(javaExe))
                {
                    _logger.LogDebug("Found runtime Java: {Path}", javaExe);
                    
                    // Verify the Java version matches
                    var actualVersion = GetJavaVersion(javaExe);
                    if (actualVersion >= javaVersion)
                    {
                        _logger.LogInformation("Runtime Java at {Path} has version {Version} (required: {Required})", 
                            javaExe, actualVersion, javaVersion);
                        return javaExe;
                    }
                    else
                    {
                        _logger.LogWarning("Runtime Java at {Path} has version {Version} but requires {Required}", 
                            javaExe, actualVersion, javaVersion);
                    }
                }
            }
            
            // Fallback: check all possible runtime paths if we didn't find a suitable one
            var allPossiblePaths = new[]
            {
                Path.Combine(runtimeFolder, os + "-" + arch, "java-runtime-gamma", "bin", "java.exe"), // Java 17
                Path.Combine(runtimeFolder, os + "-" + arch, "java-runtime-beta", "bin", "java.exe"), // Java 17
                Path.Combine(runtimeFolder, os + "-" + arch, "java-runtime-alpha", "bin", "java.exe"), // Java 16
                Path.Combine(runtimeFolder, os + "-" + arch, "jre-legacy", "bin", "java.exe") // Java 8
            };

            foreach (var path in allPossiblePaths)
            {
                if (File.Exists(path))
                {
                    var actualVersion = GetJavaVersion(path);
                    if (actualVersion >= javaVersion)
                    {
                        _logger.LogInformation("Found suitable Java (fallback): {Path} with version {Version}", path, actualVersion);
                        return path;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error checking runtime Java path");
        }

        return null;
    }

    private async Task<string?> DownloadJavaRuntimeAsync(MinecraftPath gamePath, int javaVersion)
    {
        try
        {
            _logger.LogInformation("Downloading Java {Version} runtime...", javaVersion);

            // CmlLib will automatically download the required Java when BuildProcessAsync is called
            // We just need to trigger it by setting up the launcher correctly
            
            // The runtime will be downloaded to: gamePath/runtime/<os>-<arch>/jre-legacy/bin/java.exe
            // We return the expected path - CmlLib will download it during the first launch
            
            var arch = Environment.Is64BitOperatingSystem ? "x64" : "x86";
            var os = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "windows" : "linux";
            
            var runtimeName = javaVersion switch
            {
                8 => "jre-legacy",
                16 => "java-runtime-alpha",
                17 => "java-runtime-gamma",
                _ => "jre-legacy"
            };
            
            var expectedPath = Path.Combine(gamePath.BasePath, "runtime", os + "-" + arch, runtimeName, "bin", "java.exe");
            
            _logger.LogInformation("Java runtime will be automatically downloaded to: {Path}", expectedPath);
            _logger.LogInformation("Note: CmlLib will download Java automatically on first launch");
            
            // Return the expected path - CmlLib handles the actual download
            return expectedPath;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error setting up Java runtime download");
            return null;
        }
    }
}
