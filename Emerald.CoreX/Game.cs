using Microsoft.Extensions.Logging;
using CmlLib.Core;
using CmlLib.Core.VersionMetadata;
using CmlLib.Core.Installers;
using Windows.System;
using CmlLib.Core.VersionLoader;
using CommunityToolkit.Mvvm.DependencyInjection;
using CmlLib.Core.ProcessBuilder;
using System.Diagnostics;
namespace Emerald.CoreX;

public class Game
{
    public static Game FromTuple((string Path, Versions.Version version, Models.GameSettings Options) t)
        => new(new MinecraftPath(t.Path), t.Options, t.version);

    private readonly ILogger _logger;

    private readonly Notifications.INotificationService _notify;

    private MinecraftLauncher Launcher { get; set; }

    public Versions.Version Version { get; set; } = new();
    public MinecraftPath Path { get; set; }

    public Models.GameSettings Options { get; set; }

    /// <summary>
    /// Represents a Game instance, responsible for managing the installation, configuration,
    /// and launching of Minecraft versions.
    /// </summary>
    public Game(MinecraftPath path, Models.GameSettings options, Versions.Version version)
    {
        _notify = Ioc.Default.GetService<Notifications.INotificationService>();
        _logger = this.Log();
        Path = path;
        Options = options;
        Version = version;
        
        // Initialize launcher with the correct MinecraftPath
        var param = MinecraftLauncherParameters.CreateDefault(path);
        Launcher = new MinecraftLauncher(param);
        
        _logger.LogInformation("Game instance created with path: {Path} and options: {Options}", path, options);
    }

    /// <summary>
    /// Installs the specified Minecraft version, including downloading necessary files
    /// and handling both online and offline modes.
    /// </summary>
    /// <param name="isOffline">Indicates whether the installation is performed in offline mode, bypassing online resources.</param>
    /// <param name="showFileProgress">Determines whether detailed file progress information is displayed during the installation process.</param>
    /// <returns>A task that represents the asynchronous installation operation.</returns>
    public async Task InstallVersion(bool isOffline = false, bool showFileProgress = false)
    {
        _logger.LogInformation("Starting InstallVersion with isOffline: {IsOffline}, showFileProgress: {ShowFileProgress}", isOffline, showFileProgress);
        var param = MinecraftLauncherParameters.CreateDefault(Path);

        if (isOffline)
        {
            param.VersionLoader = new LocalJsonVersionLoader(Path);
            _logger.LogInformation("Offline mode enabled. Using LocalJsonVersionLoader.");
        }

        Launcher = new MinecraftLauncher(param);

        var not = _notify.Create(
            "Initializing Version",
            $"Initializing {Version.Type} version {Version.DisplayName}",
            0,
            false,
            true
        );

        _notify.Update(
            not.Id,
            message: $"Initializing {Version.Type} version {Version.DisplayName}",
            isIndeterminate: true);

        _logger.LogInformation("=== Installation Starting ===");
        _logger.LogInformation("Version Type: {Type}, Display Name: {DisplayName}, Based On: {BasedOn}", 
            Version.Type, Version.DisplayName, Version.BasedOn);
        _logger.LogInformation("Show File Progress: {ShowFileProgress}", showFileProgress);
        _logger.LogInformation("Notification ID: {NotificationId}", not.Id);

        try
        {
            string? ver = await Ioc.Default.GetService<Installers.ModLoaderRouter>().RouteAndInitializeAsync(Path, Version);
            _logger.LogInformation("Version initialization completed. Resolved Version: {Version}", ver);

            if (ver == null)
            {
                _logger.LogWarning("Version {VersionType} {ModVersion} {BasedOn} not found.", Version.Type, Version.ModVersion, Version.BasedOn);

                _notify.Complete(
                    not.Id,
                    message: $"Version {Version.Type} {Version.ModVersion} {Version.BasedOn} not found. Check your internet connection.",
                    success: false
                );

                return;
            }
            if (isOffline) //checking if verison actually exists
            {
                var vers = await Launcher.GetAllVersionsAsync();
                var mver = vers.Where(x => x.Name == ver).First();
                if (mver == null)
                {
                    _logger.LogWarning("Version {Version} not found in offline mode. Can't proceed installation.", ver);
                    throw new NullReferenceException($"Version {ver} not found in offline mode. Can't proceed installation.");
                }
            }

            (string Files, string bytes, double fileProgress, double byteProgress) prog = (string.Empty, string.Empty, 0, 0);
            var lastLogTime = DateTime.MinValue;
            var logInterval = TimeSpan.FromSeconds(1); // Log every 1 second

            await Launcher.InstallAsync(
                ver,
                showFileProgress ?
                new Progress<InstallerProgressChangedEventArgs>(e =>
                {
                    prog.Files = $"{e.Name} ({e.ProgressedTasks}/{e.TotalTasks})";
                    prog.fileProgress = (double)e.ProgressedTasks / e.TotalTasks * 100;

                    var now = DateTime.Now;
                    if (now - lastLogTime >= logInterval)
                    {
                        _logger.LogInformation("File Progress: {FileProgress:F2}% - {Files}", prog.fileProgress, prog.Files);
                        lastLogTime = now;
                    }

                    // When showing file progress, use byte progress for the overall progress bar
                    // because file progress updates too infrequently
                    var displayProgress = prog.byteProgress > 0 ? prog.byteProgress : prog.fileProgress;
                    
                    _notify.Update(
                        not.Id,
                        message: $"{prog.Files}\n{prog.bytes}",
                        progress: displayProgress / 100.0,
                        isIndeterminate: false
                    );
                }) : null,
                new Progress<ByteProgress>(e =>
                {
                    prog.bytes = $"{e.ProgressedBytes / 1048576.0:F2} MB / {e.TotalBytes / 1048576.0:F2} MB";
                    
                    // ALWAYS calculate byte progress regardless of showFileProgress
                    if (e.TotalBytes > 0)
                    {
                        prog.byteProgress = (double)e.ProgressedBytes / e.TotalBytes * 100;
                    }

                    var now = DateTime.Now;
                    if (now - lastLogTime >= logInterval)
                    {
                        _logger.LogInformation("Byte Progress: {ByteProgress:F2}% - {Bytes} - File: {Files}", 
                            prog.byteProgress, prog.bytes, prog.Files);
                        lastLogTime = now;
                    }

                    // Use byte progress as the primary progress indicator
                    _notify.Update(
                        not.Id,
                        message: showFileProgress ? $"{prog.Files}\n{prog.bytes}" : prog.bytes,
                        progress: prog.byteProgress / 100.0,
                        isIndeterminate: false
                    );
                }),
                not.CancellationToken.Value);

            _logger.LogInformation("Version {VersionType} {VersionDisplayName} installation completed successfully.", Version.Type, Version.DisplayName);
            _notify.Complete(not.Id, true, $"Finished downloading/verifying {Version.Type} version {Version.DisplayName}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "An error occurred during version installation.");
            _notify.Complete(not.Id, false, "Installation Failed", ex);
        }
    }

    /// <summary>
    /// Builds a process for launching a Minecraft instance using the specified game version.
    /// </summary>
    /// <param name="version">The version of the game to be launched.</param>
    /// <returns>A Task that represents the process used to launch the Minecraft instance.</returns>
    public async Task<Process> BuildProcess(string version, CmlLib.Core.Auth.MSession session)
    {
        _logger.LogInformation("Building process for version: {Version}", version);
        _logger.LogInformation("Session Username: {Username}, UUID: {UUID}", session.Username, session.UUID);
        _logger.LogInformation("Game Path: {Path}", Path.BasePath);
        
        var launchOpt = Options.ToMLaunchOption();
        launchOpt.Session = session;
        
        _logger.LogInformation("Launch options - MinRAM: {MinRAM}MB, MaxRAM: {MaxRAM}MB", 
            launchOpt.MinimumRamMb, launchOpt.MaximumRamMb);
        _logger.LogInformation("Launch options - ScreenSize: {Width}x{Height}, FullScreen: {FullScreen}", 
            launchOpt.ScreenWidth, launchOpt.ScreenHeight, launchOpt.FullScreen);
        
        try
        {
            var process = await Launcher.BuildProcessAsync(version, launchOpt);
            _logger.LogInformation("Process built successfully");
            return process;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to build process for version {Version}", version);
            throw;
        }
    }
}
