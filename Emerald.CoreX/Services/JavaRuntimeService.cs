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
        var javas = new List<string>();

        try
        {
            _logger.LogInformation("Detecting installed Java versions...");

            // Check common installation paths on Windows
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                var commonPaths = new[]
                {
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Java"),
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Java"),
                    Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA") ?? "", "Programs", "Eclipse Adoptium"),
                    Path.Combine(Environment.GetEnvironmentVariable("ProgramData") ?? "", "Oracle", "Java"),
                    Path.Combine(Environment.GetEnvironmentVariable("JAVA_HOME") ?? "", "bin")
                };

                foreach (var basePath in commonPaths)
                {
                    if (string.IsNullOrEmpty(basePath) || !Directory.Exists(basePath))
                        continue;

                    // If it's a bin directory, check for java.exe directly
                    if (basePath.EndsWith("bin"))
                    {
                        var java = Path.Combine(basePath, "java.exe");
                        if (File.Exists(java) && !javas.Contains(java))
                        {
                            javas.Add(java);
                            _logger.LogDebug("Found Java: {Path}", java);
                        }
                        continue;
                    }

                    // Otherwise search subdirectories
                    foreach (var dir in Directory.GetDirectories(basePath))
                    {
                        var java = Path.Combine(dir, "bin", "java.exe");

                        if (File.Exists(java) && !javas.Contains(java))
                        {
                            javas.Add(java);
                            _logger.LogDebug("Found Java: {Path}", java);
                        }
                    }
                }
            }

            _logger.LogInformation("Detected {Count} Java installations", javas.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error detecting installed Java");
        }

        return javas;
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
            // CmlLib downloads to: runtime/java-runtime-<arch>/java-runtime-<version>/<os>/jre/bin/java.exe
            var arch = Environment.Is64BitOperatingSystem ? "x64" : "x86";
            var os = RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "windows" : "linux";

            var possiblePaths = new[]
            {
                Path.Combine(runtimeFolder, os + "-" + arch, $"jre-legacy", "bin", "java.exe"), // For Java 8
                Path.Combine(runtimeFolder, os + "-" + arch, $"java-runtime-gamma", "bin", "java.exe"), // For Java 17
                Path.Combine(runtimeFolder, os + "-" + arch, $"java-runtime-beta", "bin", "java.exe"), // For Java 17
                Path.Combine(runtimeFolder, os + "-" + arch, $"java-runtime-alpha", "bin", "java.exe") // For Java 16
            };

            foreach (var path in possiblePaths)
            {
                if (File.Exists(path))
                {
                    _logger.LogDebug("Found runtime Java: {Path}", path);
                    return path;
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
