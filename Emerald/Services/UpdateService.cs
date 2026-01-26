using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;
using Velopack;
using Velopack.Sources;

namespace Emerald.Services;

/// <summary>
/// Service for managing application updates using Velopack
/// </summary>
public class UpdateService
{
    private readonly ILogger<UpdateService> _logger;
    private UpdateManager? _updateManager;
    private UpdateInfo? _latestUpdate;

    /// <summary>
    /// GitHub repository URL for updates
    /// 修改此 URL 为你的 GitHub 仓库地址
    /// </summary>
    private const string GitHubRepoUrl = "https://github.com/3030Scar/SuperMC";

    /// <summary>
    /// Event raised when update check is completed
    /// </summary>
    public event EventHandler<UpdateCheckResult>? UpdateCheckCompleted;

    /// <summary>
    /// Event raised when download progress changes
    /// </summary>
    public event EventHandler<int>? DownloadProgressChanged;

    /// <summary>
    /// Event raised when update is ready to install
    /// </summary>
    public event EventHandler? UpdateReadyToInstall;

    public UpdateService(ILogger<UpdateService> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Initialize the update manager
    /// </summary>
    public void Initialize()
    {
        try
        {
            var source = new GithubSource(GitHubRepoUrl, null, false);
            _updateManager = new UpdateManager(source);
            _logger.LogInformation("UpdateService initialized with GitHub source: {Url}", GitHubRepoUrl);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize UpdateService");
        }
    }

    /// <summary>
    /// Check for available updates
    /// </summary>
    /// <param name="includePrerelease">Whether to include prerelease versions</param>
    /// <returns>Update check result</returns>
    public async Task<UpdateCheckResult> CheckForUpdatesAsync(bool includePrerelease = false)
    {
        var result = new UpdateCheckResult();

        try
        {
            if (_updateManager == null)
            {
                Initialize();
            }

            if (_updateManager == null)
            {
                result.ErrorMessage = "UpdateManager not initialized";
                _logger.LogWarning("UpdateManager is not initialized");
                UpdateCheckCompleted?.Invoke(this, result);
                return result;
            }

            _logger.LogInformation("Checking for updates (includePrerelease: {IncludePrerelease})", includePrerelease);

            _latestUpdate = await _updateManager.CheckForUpdatesAsync();

            if (_latestUpdate == null)
            {
                result.IsUpToDate = true;
                _logger.LogInformation("Application is up to date");
            }
            else
            {
                result.UpdateAvailable = true;
                result.NewVersion = _latestUpdate.TargetFullRelease.Version.ToString();
                result.CurrentVersion = DirectResoucres.AppVersion;
                _logger.LogInformation("Update available: {CurrentVersion} -> {NewVersion}", 
                    result.CurrentVersion, result.NewVersion);
            }
        }
        catch (Exception ex)
        {
            result.ErrorMessage = ex.Message;
            _logger.LogError(ex, "Error checking for updates");
        }

        UpdateCheckCompleted?.Invoke(this, result);
        return result;
    }

    /// <summary>
    /// Download the available update
    /// </summary>
    /// <returns>True if download was successful</returns>
    public async Task<bool> DownloadUpdateAsync()
    {
        try
        {
            if (_updateManager == null || _latestUpdate == null)
            {
                _logger.LogWarning("Cannot download update: no update available");
                return false;
            }

            _logger.LogInformation("Starting update download");

            await _updateManager.DownloadUpdatesAsync(
                _latestUpdate,
                progress => 
                {
                    DownloadProgressChanged?.Invoke(this, progress);
                    _logger.LogDebug("Download progress: {Progress}%", progress);
                });

            _logger.LogInformation("Update download completed");
            UpdateReadyToInstall?.Invoke(this, EventArgs.Empty);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading update");
            return false;
        }
    }

    /// <summary>
    /// Apply the downloaded update and restart the application
    /// </summary>
    public void ApplyUpdateAndRestart()
    {
        try
        {
            if (_updateManager == null || _latestUpdate == null)
            {
                _logger.LogWarning("Cannot apply update: no update downloaded");
                return;
            }

            _logger.LogInformation("Applying update and restarting application");
            _updateManager.ApplyUpdatesAndRestart(_latestUpdate);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error applying update");
        }
    }

    /// <summary>
    /// Apply the downloaded update without restarting (will apply on next launch)
    /// </summary>
    public void ApplyUpdateOnExit()
    {
        try
        {
            if (_updateManager == null || _latestUpdate == null)
            {
                _logger.LogWarning("Cannot apply update: no update downloaded");
                return;
            }

            _logger.LogInformation("Update will be applied on next launch");
            _updateManager.ApplyUpdatesAndExit(_latestUpdate);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error scheduling update");
        }
    }

    /// <summary>
    /// Check if the application was installed via Velopack
    /// </summary>
    public bool IsInstalledViaVelopack => _updateManager?.IsInstalled ?? false;
}

/// <summary>
/// Result of an update check
/// </summary>
public class UpdateCheckResult
{
    /// <summary>
    /// Whether an update is available
    /// </summary>
    public bool UpdateAvailable { get; set; }

    /// <summary>
    /// Whether the application is up to date
    /// </summary>
    public bool IsUpToDate { get; set; }

    /// <summary>
    /// The new version available
    /// </summary>
    public string? NewVersion { get; set; }

    /// <summary>
    /// The current version
    /// </summary>
    public string? CurrentVersion { get; set; }

    /// <summary>
    /// Error message if check failed
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Whether there was an error during the check
    /// </summary>
    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
}
