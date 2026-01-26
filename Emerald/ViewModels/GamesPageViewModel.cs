using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CmlLib.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Input;
using Emerald.CoreX;
using Emerald.CoreX.Helpers;
using Emerald.CoreX.Installers;
using Emerald.CoreX.Notifications;
using Emerald.CoreX.Services;
using Emerald.CoreX.Versions;
using Emerald.Services;
using Microsoft.Extensions.Logging;

namespace Emerald.ViewModels;

public partial class GamesPageViewModel : ObservableObject
{
    private readonly Core _core;
    private readonly ILogger<GamesPageViewModel> _logger;
    private readonly INotificationService _notificationService;
    private readonly IAccountService _accountService;
    private readonly SettingsService _settingsService;
    private readonly ModLoaderRouter _modLoaderRouter;
    private readonly CoreX.Services.IJavaRuntimeService _javaRuntimeService;

    public event EventHandler? AccountRequired;
    
    // Navigation callback that can be set by the page
    public Action? NavigateToAccountsAction { get; set; }

    [ObservableProperty]
    private ObservableCollection<Game> _games;

    [ObservableProperty]
    private Game? _selectedGame;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private ObservableCollection<Game> _filteredGames;

    // For Add Game Dialog Wizard
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPrimaryButtonEnabled))]
    private int _addGameWizardStep = 0;

    [ObservableProperty]
    private ObservableCollection<CoreX.Versions.Version> _availableVersions;

    [ObservableProperty]
    private ObservableCollection<CoreX.Versions.Version> _filteredAvailableVersions;

    [ObservableProperty]
    private string _versionSearchQuery = string.Empty;

    [ObservableProperty]
    private ObservableCollection<string> _releaseTypes = new();

    [ObservableProperty]
    private string _selectedReleaseTypeFilter = "All";

    [ObservableProperty]
    private ObservableCollection<LoaderInfo> _availableModLoaders;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPrimaryButtonEnabled))]
    private CoreX.Versions.Version? _selectedVersion;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPrimaryButtonEnabled))]
    private LoaderInfo? _selectedModLoader;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPrimaryButtonEnabled))]
    private CoreX.Versions.Type _selectedModLoaderType = CoreX.Versions.Type.Vanilla;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPrimaryButtonEnabled))]
    private string _newGameName = string.Empty;

    // This single property now controls the primary button's state across all steps
    public bool IsPrimaryButtonEnabled
    {
        get
        {
            return AddGameWizardStep switch
            {
                0 => SelectedVersion != null,
                1 => !string.IsNullOrWhiteSpace(NewGameName) && (SelectedModLoaderType == CoreX.Versions.Type.Vanilla || SelectedModLoader != null),
                _ => false,
            };
        }
    }

    public GamesPageViewModel(Core core, ILogger<GamesPageViewModel> logger, INotificationService notificationService, IAccountService accountService, ModLoaderRouter modLoaderRouter, SettingsService settingsService, CoreX.Services.IJavaRuntimeService javaRuntimeService)
    {
        _core = core;
        _logger = logger;
        _notificationService = notificationService;
        _accountService = accountService;
        _modLoaderRouter = modLoaderRouter;
        _settingsService = settingsService;
        _javaRuntimeService = javaRuntimeService;
        Games = _core.Games;
        FilteredGames = new ObservableCollection<Game>(Games);
        AvailableVersions = new ObservableCollection<CoreX.Versions.Version>();
        FilteredAvailableVersions = new ObservableCollection<CoreX.Versions.Version>();
        AvailableModLoaders = new ObservableCollection<LoaderInfo>();

        Games.CollectionChanged += (s, e) => UpdateFilteredGames();
    }

    // New, simplified navigation commands
    [RelayCommand]
    private void GoToNextStep() => AddGameWizardStep++;

    [RelayCommand]
    private void GoToPreviousStep() => AddGameWizardStep--;

    [RelayCommand]
    private void StartAddGame()
    {
        // Reset all wizard properties to their default state
        AddGameWizardStep = 0;
        NewGameName = string.Empty;
        SelectedVersion = null;
        SelectedModLoader = null;
        SelectedModLoaderType = CoreX.Versions.Type.Vanilla;
        VersionSearchQuery = string.Empty;
        SelectedReleaseTypeFilter = "All";
        AvailableModLoaders.Clear();
    }

    partial void OnSearchQueryChanged(string value) => UpdateFilteredGames();
    partial void OnVersionSearchQueryChanged(string value) => UpdateFilteredAvailableVersions();
    partial void OnSelectedReleaseTypeFilterChanged(string value) => UpdateFilteredAvailableVersions();

    private void UpdateFilteredGames()
    {
        var filtered = string.IsNullOrWhiteSpace(SearchQuery)
            ? Games
            : Games.Where(g =>
                g.Version.DisplayName.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase) ||
                g.Version.BasedOn.Contains(SearchQuery, StringComparison.OrdinalIgnoreCase));

        FilteredGames.Clear();
        foreach (var game in filtered)
        {
            FilteredGames.Add(game);
        }
    }

    private void UpdateFilteredAvailableVersions()
    {
        var filtered = AvailableVersions.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(VersionSearchQuery))
        {
            filtered = filtered.Where(v => v.BasedOn.Contains(VersionSearchQuery, StringComparison.OrdinalIgnoreCase));
        }

        if (SelectedReleaseTypeFilter != "All")
        {
            filtered = filtered.Where(v => v.ReleaseType.Equals(SelectedReleaseTypeFilter, StringComparison.OrdinalIgnoreCase));
        }

        FilteredAvailableVersions.Clear();
        foreach (var version in filtered.OrderByDescending(v => v.Metadata?.ReleaseTime ?? DateTime.MinValue))
        {
            FilteredAvailableVersions.Add(version);
        }
    }

    [RelayCommand]
    private async Task InitializeAsync()
    {
        try
        {
            IsLoading = true;
            _logger.LogInformation("Initializing GamesPage");

            if (!_core.Initialized)
            {
                var path = _settingsService.Settings.Minecraft.Path;
                var mcPath = path != null ? new MinecraftPath(path) : new();
                await _core.InitializeAndRefresh(mcPath);
            }

            AvailableVersions.Clear();
            foreach (var version in _core.VanillaVersions)
            {
                AvailableVersions.Add(version);
            }

            // Populate release types for filtering
            ReleaseTypes.Clear();
            ReleaseTypes.Add("All");
            var distinctTypes = AvailableVersions.Select(v => v.ReleaseType).Distinct().OrderBy(t => t);
            foreach (var type in distinctTypes)
            {
                if (!string.IsNullOrWhiteSpace(type))
                {
                    ReleaseTypes.Add(type);
                }
            }

            UpdateFilteredAvailableVersions();
            UpdateFilteredGames();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize GamesPage");
            _notificationService.Error("InitializationError", "Failed to initialize games page", ex: ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task RefreshGamesAsync()
    {
        try
        {
            IsRefreshing = true;
            await _core.InitializeAndRefresh();
            UpdateFilteredGames();
            _notificationService.Info("RefreshComplete", "Games list has been refreshed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to refresh games");
            _notificationService.Error("RefreshError", "Failed to refresh games", ex: ex);
        }
        finally
        {
            IsRefreshing = false;
        }
    }


    [RelayCommand]
    private async Task LoadModLoadersAsync()
    {
        if (SelectedVersion == null || SelectedModLoaderType == CoreX.Versions.Type.Vanilla)
        {
            AvailableModLoaders.Clear();
            return;
        }

        try
        {
            IsLoading = true;
            _logger.LogInformation("Loading mod loaders for {Version} - Type: {Type}", SelectedVersion.BasedOn, SelectedModLoaderType);

            var installer = GetModLoaderInstaller(SelectedModLoaderType);
            if (installer != null)
            {
                var loaders = await installer.GetVersionsAsync(SelectedVersion.BasedOn);
                AvailableModLoaders.Clear();
                AvailableModLoaders.Add(new LoaderInfo { Tag = "Latest", Version = "Latest Available", Stable = true });
                foreach (var loader in loaders)
                {
                    AvailableModLoaders.Add(loader);
                }
                SelectedModLoader = null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load mod loaders");
            _notificationService.Error("ModLoaderError", "Failed to load mod loaders", ex: ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task CreateGameAsync()
    {
        if (SelectedVersion == null || string.IsNullOrWhiteSpace(NewGameName))
        {
            _notificationService.Warning("InvalidInput", "Please select a version and enter a name");
            return;
        }

        try
        {
            IsLoading = true;
            _logger.LogInformation("Creating new game: {Name}", NewGameName);

            var modVer = SelectedModLoader?.Tag == "latest" ? null : SelectedModLoader?.Version;

            var version = new CoreX.Versions.Version
            {
                DisplayName = NewGameName,
                BasedOn = SelectedVersion.BasedOn,
                Type = SelectedModLoaderType,
                ReleaseType = SelectedVersion.ReleaseType,
                // Note: Metadata is intentionally not set as it's runtime-only data
                // marked with [JsonIgnore] and will be loaded when needed
                ModVersion = modVer
            };

            _core.AddGame(version);

            _notificationService.Info("GameCreated", $"Successfully created {NewGameName}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create game");
            _notificationService.Error("CreateGameError", "Failed to create game", ex: ex);
        }
        finally
        {
            IsLoading = false;
        }
    }

    // Unchanged methods below...
    [RelayCommand]
    private async Task InstallGameAsync(Game? game)
    {
        if (game == null) return;
        try
        {
            _logger.LogInformation("Installing game: {Name}", game.Version.DisplayName);
            await _core.InstallGame(game, showFileprog: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to install game");
            _notificationService.Error("InstallError", $"Failed to install {game.Version.DisplayName}", ex: ex);
        }
    }

    [RelayCommand]
    private async Task LaunchGameAsync(Game? game)
    {
        if (game == null)
        {
            _logger.LogWarning("LaunchGameAsync called with null game");
            return;
        }

        try
        {
            _logger.LogInformation("Launching game: {Name}, Version: {Version}, Type: {Type}", 
                game.Version.DisplayName, game.Version.BasedOn, game.Version.Type);

            // Check and ensure Java is available
            _logger.LogInformation("Checking Java availability for Minecraft {Version}", game.Version.BasedOn);
            var javaPath = await _javaRuntimeService.EnsureJavaForVersionAsync(game.Version.BasedOn, game.Path);
            
            if (string.IsNullOrEmpty(javaPath))
            {
                _logger.LogError("Java is not available for Minecraft {Version}", game.Version.BasedOn);
                _notificationService.Error("JavaNotAvailable", 
                    $"Java is required to run Minecraft {game.Version.BasedOn}. " +
                    "Please install Java or let the launcher download it automatically during installation.");
                return;
            }
            
            _logger.LogInformation("Java found at: {JavaPath}", javaPath);

            // Check account
            var account = _accountService.GetMostRecentlyUsedAccount();
            if (account == null)
            {
                _logger.LogWarning("No account available, showing dialog");
                _notificationService.Warning("NoAccount".Localize(), "NoAccountDescription".Localize());
                
                // Show dialog and handle navigation
                var result = await Helpers.MessageBox.Show(
                    "NoAccount".Localize(),
                    "NoAccountDescription".Localize(),
                    Helpers.Enums.MessageBoxButtons.Custom,
                    "GoToAccounts".Localize(),
                    "Cancel".Localize());

                if (result == Helpers.Enums.MessageBoxResults.CustomResult1)
                {
                    _logger.LogInformation("User clicked 'Go to Accounts', invoking navigation action");
                    NavigateToAccountsAction?.Invoke();
                }
                
                // Still trigger event for any other listeners
                AccountRequired?.Invoke(this, EventArgs.Empty);
                return;
            }

            _logger.LogInformation("Using account: {Name} ({Type})", account.Name, account.Type);

            // Authenticate account
            var session = await _accountService.AuthenticateAccountAsync(account);
            if (session == null)
            {
                _logger.LogError("Failed to authenticate account: {Name}", account.Name);
                _notificationService.Error("AuthError", $"Failed to authenticate account {account.Name}");
                return;
            }

            _logger.LogInformation("Account authenticated, resolving full version name for type: {Type}", game.Version.Type);

            // For mod loaders (Forge, Fabric, etc.), we need to get the full version name
            // e.g., "1.20.1-forge-47.4.16" instead of just "1.20.1"
            string versionToLaunch;
            if (game.Version.Type == CoreX.Versions.Type.Vanilla)
            {
                versionToLaunch = game.Version.BasedOn;
                _logger.LogInformation("Using vanilla version: {Version}", versionToLaunch);
            }
            else
            {
                // Use ModLoaderRouter to get/install the correct mod loader version
                versionToLaunch = await _modLoaderRouter.RouteAndInitializeAsync(game.Path, game.Version);
                
                if (string.IsNullOrEmpty(versionToLaunch))
                {
                    _logger.LogError("Failed to resolve mod loader version for {Type} {BasedOn}", game.Version.Type, game.Version.BasedOn);
                    _notificationService.Error("VersionResolutionError", 
                        $"Failed to resolve {game.Version.Type} version. Please try installing the game first.");
                    return;
                }
                
                _logger.LogInformation("Resolved {Type} version to: {Version}", game.Version.Type, versionToLaunch);
            }

            // Set the Java path in game options if we found a specific one
            if (!string.IsNullOrEmpty(javaPath) && File.Exists(javaPath))
            {
                game.Options.CustomJavaPath = javaPath;
                _logger.LogInformation("Set custom Java path: {Path}", javaPath);
            }

            // Build and start process with the correct version name
            _logger.LogInformation("Building process for resolved version: {Version}", versionToLaunch);
            var process = await game.BuildProcess(versionToLaunch, session);
            if (process == null)
            {
                _logger.LogError("Failed to build process - process is null");
                _notificationService.Error("LaunchError", "Failed to create game process");
                return;
            }

            _logger.LogInformation("Process built successfully, starting game...");
            _logger.LogInformation("Process FileName: {FileName}", process.StartInfo.FileName);
            _logger.LogInformation("Process Arguments: {Arguments}", process.StartInfo.Arguments);
            _logger.LogInformation("Process WorkingDirectory: {WorkingDir}", process.StartInfo.WorkingDirectory);

            process.Start();
            
            _logger.LogInformation("Game process started successfully with PID: {ProcessId}", process.Id);
            _logger.LogDebug("UUID used for launch: {UUID}", session.UUID);
            _logger.LogDebug("Username used for launch: {Username}", session.Username);
            _logger.LogDebug("Java executable: {JavaPath}", process.StartInfo.FileName);
            _notificationService.Info("GameLaunched", $"Launched {game.Version.DisplayName}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to launch game: {Name}", game?.Version?.DisplayName ?? "Unknown");
            _notificationService.Error("LaunchError", $"Failed to launch {game?.Version?.DisplayName ?? "game"}", ex: ex);
        }
    }

    [RelayCommand]
    private void RemoveGame(Game? game)
    {
        if (game == null) return;
        try
        {
            _logger.LogInformation("Removing game: {Name}", game.Version.DisplayName);
            _core.RemoveGame(game, deleteFolder: false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remove game");
            _notificationService.Error("RemoveError", $"Failed to remove {game.Version.DisplayName}", ex: ex);
        }
    }

    [RelayCommand]
    private async Task RemoveGameWithFilesAsync(Game? game)
    {
        if (game == null) return;
        try
        {
            _logger.LogInformation("Removing game with files: {Name}", game.Version.DisplayName);
            
            // Get the folder path before removing from collection
            var folderPath = game.Path.BasePath;
            
            // Remove from collection on UI thread (this also shows notification)
            _core.RemoveGame(game, deleteFolder: false);
            
            // Delete files on background thread
            if (Directory.Exists(folderPath))
            {
                await Task.Run(() => Directory.Delete(folderPath, true));
                _logger.LogInformation("Deleted game folder: {Path}", folderPath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remove game with files");
            _notificationService.Error("RemoveError", $"Failed to remove {game.Version.DisplayName}", ex: ex);
        }
    }

    private IModLoaderInstaller? GetModLoaderInstaller(CoreX.Versions.Type type)
    {
        var Installers = Ioc.Default.GetServices<IModLoaderInstaller>();
        return Installers.FirstOrDefault(x => x.Type == type);
    }
}
