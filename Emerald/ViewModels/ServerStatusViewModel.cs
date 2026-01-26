using CmlLib.Core;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.Mvvm.Input;
using Emerald.CoreX;
using Emerald.CoreX.Helpers;
using Emerald.CoreX.Notifications;
using Emerald.CoreX.Services;
using Emerald.CoreX.Services.ServerGame;
using Emerald.Services;
using Microsoft.Extensions.Logging;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Emerald.ViewModels;

public partial class ServerStatusViewModel : ObservableObject
{
    private readonly ServerStatusService _statusService;
    private readonly ServerGameService _serverGameService;
    private readonly Core _core;
    private readonly INotificationService _notificationService;
    private readonly IAccountService _accountService;
    private readonly SettingsService _settingsService;
    private readonly ILogger _logger;

    /// <summary>
    /// Event raised when the game needs to navigate to accounts page
    /// </summary>
    public event EventHandler? AccountRequired;
    
    /// <summary>
    /// Callback action for navigating to accounts page
    /// </summary>
    public Action? NavigateToAccountsAction { get; set; }

    private bool _isOnline;
    public bool IsOnline
    {
        get => _isOnline;
        set => SetProperty(ref _isOnline, value);
    }

    private bool _isLoading = true;
    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    private string _statusText = "检查中...";
    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    private SolidColorBrush _statusColor = new SolidColorBrush(Colors.Gray);
    public SolidColorBrush StatusColor
    {
        get => _statusColor;
        set => SetProperty(ref _statusColor, value);
    }

    private string _playersInfo = "-/-";
    public string PlayersInfo
    {
        get => _playersInfo;
        set => SetProperty(ref _playersInfo, value);
    }

    private string _latencyInfo = "-";
    public string LatencyInfo
    {
        get => _latencyInfo;
        set => SetProperty(ref _latencyInfo, value);
    }

    private string _versionInfo = "-";
    public string VersionInfo
    {
        get => _versionInfo;
        set => SetProperty(ref _versionInfo, value);
    }

    private string _motd = "";
    public string Motd
    {
        get => _motd;
        set => SetProperty(ref _motd, value);
    }

    private bool _canPlay = true;
    public bool CanPlay
    {
        get => _canPlay && !_isOperationInProgress;
        set 
        {
            if (SetProperty(ref _canPlay, value))
            {
                OnPropertyChanged(nameof(CanPlay));
            }
        }
    }

    private bool _isOperationInProgress;
    public bool IsOperationInProgress
    {
        get => _isOperationInProgress;
        set 
        {
            if (SetProperty(ref _isOperationInProgress, value))
            {
                OnPropertyChanged(nameof(CanPlay));
            }
        }
    }

    private string _operationStatus = "";
    public string OperationStatus
    {
        get => _operationStatus;
        set => SetProperty(ref _operationStatus, value);
    }

    public ServerStatusViewModel()
    {
        _logger = typeof(ServerStatusViewModel).Log();
        _statusService = Ioc.Default.GetService<ServerStatusService>()!;
        _serverGameService = Ioc.Default.GetService<ServerGameService>()!;
        _core = Ioc.Default.GetService<Core>()!;
        _notificationService = Ioc.Default.GetService<INotificationService>()!;
        _accountService = Ioc.Default.GetService<IAccountService>()!;
        _settingsService = Ioc.Default.GetService<SettingsService>()!;
        
        _logger.LogInformation("ServerStatusViewModel initialized");
        
        // Subscribe to status updates
        _statusService.StatusUpdated += OnStatusUpdated;
        
        // Start monitoring
        _statusService.StartMonitoring();
    }

    private void OnStatusUpdated(object? sender, ServerStatus status)
    {
        IsLoading = false;
        IsOnline = status.IsOnline;
        
        if (status.IsOnline)
        {
            StatusText = "在线";
            StatusColor = new SolidColorBrush(Colors.LimeGreen);
            PlayersInfo = $"{status.CurrentPlayers}/{status.MaxPlayers}";
            LatencyInfo = $"{status.Latency}ms";
            VersionInfo = status.Version ?? "-";
            Motd = status.Motd ?? "";
        }
        else
        {
            StatusText = "离线";
            StatusColor = new SolidColorBrush(Colors.Red);
            PlayersInfo = "-/-";
            LatencyInfo = "-";
            VersionInfo = "-";
            Motd = "";
        }
    }

    /// <summary>
    /// Main PLAY button command - handles download/sync logic and launches game
    /// </summary>
    [RelayCommand]
    private async Task PlayAsync()
    {
        _logger.LogInformation("=== PlayAsync Started ===");
        
        if (IsOperationInProgress)
        {
            _logger.LogWarning("Operation already in progress, ignoring play request");
            return;
        }

        try
        {
            IsOperationInProgress = true;
            OperationStatus = "正在获取服务器信息...";
            
            // Step 1: Fetch game info from server
            _logger.LogInformation("Step 1: Fetching game info from server");
            var gameInfo = await _serverGameService.GetServerGameInfoAsync();
            
            if (gameInfo == null || gameInfo.Games == null || gameInfo.Games.Length == 0)
            {
                _logger.LogError("Failed to get game info from server");
                _notificationService.Error("获取游戏信息失败", "无法从服务器获取游戏配置信息，请检查网络连接");
                return;
            }

            var serverGame = gameInfo.Games[0];
            var gameName = serverGame.Version.DisplayName;
            _logger.LogInformation("Got game info: {GameName}, BasedOn: {BasedOn}, Type: {Type}",
                gameName, serverGame.Version.BasedOn, serverGame.Version.Type);

            // Step 2: Ensure Core is initialized
            _logger.LogInformation("Step 2: Ensuring Core is initialized");
            if (!_core.Initialized)
            {
                OperationStatus = "正在初始化启动器...";
                var path = _settingsService.Settings.Minecraft.Path;
                var mcPath = path != null ? new MinecraftPath(path) : new MinecraftPath();
                await _core.InitializeAndRefresh(mcPath);
                _logger.LogInformation("Core initialized with path: {Path}", mcPath.BasePath);
            }

            // Step 3: Determine game path and check if download is needed
            var gamesFolderPath = Path.Combine(_core.BasePath!.BasePath, Core.GamesFolderName);
            var localGamePath = Path.Combine(gamesFolderPath, gameName);
            _logger.LogInformation("Local game path: {Path}", localGamePath);

            bool needsDownload = _serverGameService.NeedsDownload(localGamePath);
            _logger.LogInformation("Needs download: {NeedsDownload}", needsDownload);

            Game? game = null;

            if (needsDownload)
            {
                // Branch A: Download game
                _logger.LogInformation("=== Branch A: Download Game ===");
                
                // Step A1: Download game zip
                OperationStatus = "正在下载游戏...";
                _logger.LogInformation("Step A1: Downloading game zip");
                
                var downloadProgress = new Progress<ServerGameProgress>(p =>
                {
                    OperationStatus = $"{p.CurrentOperation}\n{p.OverallProgress:F0}%";
                });
                
                var downloadSuccess = await _serverGameService.DownloadGameAsync(gameName, localGamePath, downloadProgress);
                
                if (!downloadSuccess)
                {
                    _logger.LogError("Failed to download game");
                    _notificationService.Error("下载失败", "游戏下载失败，请检查网络连接后重试");
                    return;
                }
                _logger.LogInformation("Game download completed");

                // Step A2: Add game to Core if not exists
                _logger.LogInformation("Step A2: Adding game to Core");
                game = _core.Games.FirstOrDefault(g => g.Version.DisplayName == gameName);
                
                if (game == null)
                {
                    var version = serverGame.Version.ToCoreVersion();
                    var gameSettings = serverGame.GameOptions.ToCoreGameSettings();
                    
                    _logger.LogInformation("Creating new game instance: {Name}", version.DisplayName);
                    game = new Game(new MinecraftPath(localGamePath), gameSettings, version);
                    _core.Games.Add(game);
                    _core.SaveGames();
                    _logger.LogInformation("Game added to Core and saved");
                }

                // Step A3: Install game assets and Java
                OperationStatus = "正在下载游戏资源...";
                _logger.LogInformation("Step A3: Installing game assets and Java");
                
                await _core.InstallGame(game, showFileprog: true);
                _logger.LogInformation("Game assets installation completed");
            }
            else
            {
                // Branch B: Sync game folders
                _logger.LogInformation("=== Branch B: Sync Game Folders ===");
                
                // Ensure game exists in Core
                game = _core.Games.FirstOrDefault(g => g.Version.DisplayName == gameName);
                
                if (game == null)
                {
                    _logger.LogInformation("Game not in Core, adding it");
                    var version = serverGame.Version.ToCoreVersion();
                    var gameSettings = serverGame.GameOptions.ToCoreGameSettings();
                    
                    game = new Game(new MinecraftPath(localGamePath), gameSettings, version);
                    _core.Games.Add(game);
                    _core.SaveGames();
                }

                // Sync folders
                OperationStatus = "正在同步游戏文件...";
                _logger.LogInformation("Syncing game folders");
                
                var syncProgress = new Progress<ServerGameProgress>(p =>
                {
                    OperationStatus = $"{p.CurrentOperation}\n{p.CurrentFile}";
                });
                
                var syncResult = await _serverGameService.SyncGameFoldersAsync(gameName, localGamePath, syncProgress);
                
                _logger.LogInformation("Sync completed: Downloaded={Downloaded}, Deleted={Deleted}, Success={Success}",
                    syncResult.FilesDownloaded, syncResult.FilesDeleted, syncResult.Success);
                
                if (!syncResult.Success)
                {
                    _logger.LogWarning("Sync completed with errors: {Errors}", string.Join(", ", syncResult.Errors));
                    // Continue anyway, sync errors are not critical
                }
            }

            // Step 4: Check account
            _logger.LogInformation("Step 4: Checking account");
            var account = _accountService.GetMostRecentlyUsedAccount();
            
            if (account == null)
            {
                _logger.LogWarning("No account available");
                _notificationService.Warning("需要登录账户", "请先添加一个游戏账户才能启动游戏");
                
                // Navigate to accounts page
                var result = await Helpers.MessageBox.Show(
                    "需要登录",
                    "请先添加一个游戏账户才能启动游戏。是否现在前往账户页面？",
                    Helpers.Enums.MessageBoxButtons.Custom,
                    "前往账户",
                    "取消");

                if (result == Helpers.Enums.MessageBoxResults.CustomResult1)
                {
                    _logger.LogInformation("User chose to navigate to accounts page");
                    NavigateToAccountsAction?.Invoke();
                    AccountRequired?.Invoke(this, EventArgs.Empty);
                }
                return;
            }

            _logger.LogInformation("Using account: {Name} ({Type})", account.Name, account.Type);

            // Step 5: Authenticate
            OperationStatus = "正在验证账户...";
            _logger.LogInformation("Step 5: Authenticating account");
            
            var session = await _accountService.AuthenticateAccountAsync(account);
            if (session == null)
            {
                _logger.LogError("Failed to authenticate account");
                _notificationService.Error("验证失败", $"账户 {account.Name} 验证失败，请重新登录");
                return;
            }
            _logger.LogInformation("Account authenticated: {Username}", session.Username);

            // Step 6: Resolve mod loader version if needed
            OperationStatus = "正在准备启动...";
            _logger.LogInformation("Step 6: Resolving version to launch");
            
            string versionToLaunch;
            if (game!.Version.Type == CoreX.Versions.Type.Vanilla)
            {
                versionToLaunch = game.Version.BasedOn;
            }
            else
            {
                var modLoaderRouter = Ioc.Default.GetService<CoreX.Installers.ModLoaderRouter>()!;
                versionToLaunch = await modLoaderRouter.RouteAndInitializeAsync(game.Path, game.Version);
                
                if (string.IsNullOrEmpty(versionToLaunch))
                {
                    _logger.LogError("Failed to resolve mod loader version");
                    _notificationService.Error("版本解析失败", $"无法解析 {game.Version.Type} 版本，请尝试重新安装游戏");
                    return;
                }
            }
            _logger.LogInformation("Version to launch: {Version}", versionToLaunch);

            // Step 7: Check Java
            _logger.LogInformation("Step 7: Checking Java");
            var javaService = Ioc.Default.GetService<IJavaRuntimeService>()!;
            var javaPath = await javaService.EnsureJavaForVersionAsync(game.Version.BasedOn, game.Path);
            
            if (string.IsNullOrEmpty(javaPath))
            {
                _logger.LogError("Java not available");
                _notificationService.Error("Java未找到", "未找到Java运行时，请确保游戏资源已完整下载");
                return;
            }
            _logger.LogInformation("Java path: {Path}", javaPath);

            if (!string.IsNullOrEmpty(javaPath) && File.Exists(javaPath))
            {
                game.Options.CustomJavaPath = javaPath;
            }

            // Step 8: Launch game
            OperationStatus = "正在启动游戏...";
            _logger.LogInformation("Step 8: Launching game");
            
            var process = await game.BuildProcess(versionToLaunch, session);
            if (process == null)
            {
                _logger.LogError("Failed to build game process");
                _notificationService.Error("启动失败", "无法创建游戏进程");
                return;
            }

            _logger.LogInformation("Starting game process");
            _logger.LogDebug("Process FileName: {FileName}", process.StartInfo.FileName);
            _logger.LogDebug("Process Arguments: {Arguments}", process.StartInfo.Arguments);
            
            process.Start();
            
            _logger.LogInformation("Game launched successfully with PID: {ProcessId}", process.Id);
            _notificationService.Info("游戏已启动", $"已启动 {game.Version.DisplayName}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in PlayAsync: {Message}", ex.Message);
            _notificationService.Error("启动失败", $"启动游戏时发生错误: {ex.Message}", ex: ex);
        }
        finally
        {
            IsOperationInProgress = false;
            OperationStatus = "";
            _logger.LogInformation("=== PlayAsync Completed ===");
        }
    }

    ~ServerStatusViewModel()
    {
        _statusService.StatusUpdated -= OnStatusUpdated;
    }
}
