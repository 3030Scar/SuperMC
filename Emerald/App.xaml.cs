using CommonServiceLocator;
using Serilog;
using Serilog.Sinks.File;
using Uno.Resizetizer;
using Microsoft.Extensions.DependencyInjection;
using Emerald.CoreX.Store.Modrinth;
using System.Diagnostics;
using System;
using Emerald.Helpers;
using CommunityToolkit.Mvvm.DependencyInjection;
using Emerald.CoreX.Helpers;
using System.Runtime.InteropServices;

namespace Emerald;

public partial class App : Application
{
    private Services.SettingsService SS;
    
    #region Win32 API for AUMID
    [DllImport("shell32.dll", SetLastError = true)]
    private static extern void SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string AppID);
    #endregion
    
    /// <summary>
    /// Initializes the singleton application object. This is the first line of authored code
    /// executed, and as such is the logical equivalent of main() or WinMain().
    /// </summary>
    public App()
    {
        // CRITICAL: Set AUMID BEFORE any window creation
        // This must be done in the constructor, before InitializeComponent()
        // Using a unique ID with timestamp to ensure Windows treats this as a new app
        try
        {
            SetCurrentProcessExplicitAppUserModelID("Riverside.Emerald.Launcher.2025");
            Debug.WriteLine("✓ AUMID set in App constructor: Riverside.Emerald.Launcher.2025");
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"✗ Failed to set AUMID in App constructor: {ex.Message}");
        }
        
        this.InitializeComponent();

        this.UnhandledException += App_UnhandledException;
        AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;
    }


    public Window? MainWindow { get; private set; }
    protected IHost? Host { get; private set; }
    private void ConfigureServices(IServiceCollection services)
    {
        //Stores
        services.AddTransient(provider => new ModStore(typeof(ModStore).Log()));
        services.AddTransient(provider => new PluginStore(typeof(PluginStore).Log()));
        services.AddTransient(provider => new ResourcePackStore(typeof(ResourcePackStore).Log()));
        services.AddTransient(provider => new ResourcePackStore(typeof(ShaderStore).Log()));
        services.AddTransient(provider => new ModpackStore(typeof(ModpackStore).Log()));

        //Settings
        services.AddSingleton<Services.SettingsService>();
        services.AddSingleton<Services.IBaseSettingsService, Services.BaseSettingsService>();
        
        //Update Service
        services.AddSingleton<Services.UpdateService>();
        
        //Server Status
        services.AddSingleton<Services.ServerStatusService>();
        
        //Server Game Service (Download & Sync)
        services.AddSingleton<CoreX.Services.ServerGame.ServerGameService>();
        
        //Notifications
        services.AddSingleton<CoreX.Notifications.INotificationService, CoreX.Notifications.NotificationService>();

        //Mod Loaders
        services.AddTransient<CoreX.Installers.IModLoaderInstaller, CoreX.Installers.Fabric>();
        services.AddTransient<CoreX.Installers.IModLoaderInstaller, CoreX.Installers.Forge>();
        services.AddTransient<CoreX.Installers.IModLoaderInstaller, CoreX.Installers.LiteLoader>();
        services.AddTransient<CoreX.Installers.IModLoaderInstaller, CoreX.Installers.Quilt>();
        services.AddTransient<CoreX.Installers.IModLoaderInstaller, CoreX.Installers.Optifine>();

        services.AddTransient<CoreX.Installers.ModLoaderRouter>();

        //Core
        services.AddSingleton<CoreX.Core>();
        //Accounts
        services.AddSingleton<CoreX.Services.IAccountService, CoreX.Services.AccountService>();
        //Java Runtime
        services.AddSingleton<CoreX.Services.IJavaRuntimeService, CoreX.Services.JavaRuntimeService>();


        //Notifications
        services.AddTransient<ViewModels.NotificationListViewModel>();

        //ViewModels
        services.AddSingleton<ViewModels.GamesPageViewModel>();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var logPath = Path.Combine(
            DirectResoucres.LocalDataPath,
            "logs",
            "app_.log");

        var builder = this.CreateBuilder(args)
            .Configure(host => host
#if DEBUG
                // Switch to Development environment when running in DEBUG
                .UseEnvironment(Environments.Development)
#endif

                //Enable Logging
                .UseSerilog(true, configureLogger: x=> x
                            .MinimumLevel.Debug()
                            .WriteTo.File(logPath,
                                            rollingInterval: RollingInterval.Day,
                                            retainedFileCountLimit: 7,
                                            outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level}] ({SourceContext}) {Message}{NewLine}{Exception}"))

                .ConfigureServices((context, services) =>
                {
                    ConfigureServices(services);
                })
            );

        MainWindow = builder.Window;
#if DEBUG
        MainWindow.UseStudio();
#endif
        MainWindow.SetWindowIcon("Assets/Icon.ico");

        Host = builder.Build();

        Ioc.Default.ConfigureServices(Host.Services);

        SS = Ioc.Default.GetService<Services.SettingsService>();
        this.Log().LogInformation("New Instance was created. Logs are being saved at: {logPath}",logPath);
        
        //load settings,
        SS.LoadData();
        
        // Initialize AccountService - ALWAYS initialize to support offline accounts
        var accountService = Ioc.Default.GetService<CoreX.Services.IAccountService>();
        var clientIdPath = Path.Combine(AppContext.BaseDirectory, "MsalClientID.txt");
        
        string clientId = null;
        if (File.Exists(clientIdPath))
        {
            clientId = File.ReadAllText(clientIdPath).Trim();
            this.Log().LogInformation("Found MsalClientID.txt, Microsoft login will be available");
        }
        else
        {
            this.Log().LogWarning("MsalClientID.txt not found, Microsoft login will not be available. Offline accounts will still work.");
            clientId = "651da8de-4bad-4ae1-99ea-f0653c2107e0"; // Use dummy ID for offline-only mode
        }
        
        // Initialize AccountService synchronously
        Task.Run(async () =>
        {
            try
            {
                await accountService.InitializeAsync(clientId);
                this.Log().LogInformation("AccountService initialized successfully");
                
                // Load all accounts
                await accountService.LoadAllAccountsAsync();
                this.Log().LogInformation("Loaded {Count} accounts", accountService.Accounts.Count);
                
                // Only auto-authenticate if AutoLogin is enabled in settings
                if (SS.Settings.App.AutoLogin)
                {
                    this.Log().LogInformation("AutoLogin is enabled, attempting to authenticate last used account");
                    
                    var mostRecentAccount = accountService.GetMostRecentlyUsedAccount();
                    if (mostRecentAccount != null)
                    {
                        this.Log().LogInformation("Found most recent account: {Name}, attempting to authenticate", mostRecentAccount.Name);
                        try
                        {
                            var session = await accountService.AuthenticateAccountAsync(mostRecentAccount);
                            this.Log().LogInformation("Auto-authenticated last used account: {Username}", session.Username);
                        }
                        catch (Exception authEx)
                        {
                            this.Log().LogWarning(authEx, "Failed to auto-authenticate last used account, user will need to manually login");
                        }
                    }
                    else
                    {
                        this.Log().LogInformation("No accounts available for auto-authentication");
                    }
                }
                else
                {
                    this.Log().LogInformation("AutoLogin is disabled in settings, skipping auto-authentication");
                }
            }
            catch (Exception ex)
            {
                this.Log().LogError(ex, "Failed to initialize AccountService, but offline accounts should still work");
            }
        }).Wait();
        
        this.Log().LogInformation("AccountService initialization completed");

        // Initialize UpdateService and check for updates at startup
        InitializeUpdateService();

        // Do not repeat app initialization when the Window already has content,
        // just ensure that the window is active
        if (MainWindow.Content is not Frame rootFrame)
        {
            // Create a Frame to act as the navigation context and navigate to the first page
            rootFrame = new Frame();

            // Place the frame in the current Window
            MainWindow.Content = rootFrame;
        }

        if (rootFrame.Content == null)
        {
            // When the navigation stack isn't restored navigate to the first page,
            // configuring the new page by passing required information as a navigation
            // parameter
            rootFrame.Navigate(typeof(MainPage), args.Arguments);
        }
        // Ensure the current window is active
        MainWindow.Activate();

        MainWindow.Closed += MainWindow_Closed;
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        //save settings,
        SS.SaveData();
    }

    private async void InitializeUpdateService()
    {
        try
        {
            var updateService = Ioc.Default.GetService<Services.UpdateService>();
            if (updateService == null)
            {
                this.Log().LogWarning("UpdateService not available");
                return;
            }

            updateService.Initialize();
            this.Log().LogInformation("UpdateService initialized");

            // Check for updates at startup if enabled
            if (SS.Settings.App.Updates.CheckAtStartup)
            {
                this.Log().LogInformation("Checking for updates at startup");
                var result = await updateService.CheckForUpdatesAsync(SS.Settings.App.Updates.IncludePreReleases);

                if (result.UpdateAvailable && !string.IsNullOrEmpty(result.NewVersion))
                {
                    this.Log().LogInformation("Update available: {NewVersion}", result.NewVersion);
                    
                    // Show update notification to user
                    MainWindow.DispatcherQueue.TryEnqueue(async () =>
                    {
                        var dialogResult = await MessageBox.Show(
                            "UpdateAvailable".Localize(),
                            string.Format("NewVersionAvailable".Localize(), result.NewVersion),
                            Helpers.Enums.MessageBoxButtons.YesNo);

                        if (dialogResult == Helpers.Enums.MessageBoxResults.Yes)
                        {
                            // Download and apply update
                            var downloadSuccess = await updateService.DownloadUpdateAsync();
                            if (downloadSuccess)
                            {
                                var restartResult = await MessageBox.Show(
                                    "UpdateReady".Localize(),
                                    "RestartToApplyUpdate".Localize(),
                                    Helpers.Enums.MessageBoxButtons.YesNo);

                                if (restartResult == Helpers.Enums.MessageBoxResults.Yes)
                                {
                                    updateService.ApplyUpdateAndRestart();
                                }
                            }
                        }
                    });
                }
                else if (result.HasError)
                {
                    this.Log().LogWarning("Update check failed: {Error}", result.ErrorMessage);
                }
                else
                {
                    this.Log().LogInformation("Application is up to date");
                }
            }
        }
        catch (Exception ex)
        {
            this.Log().LogError(ex, "Failed to initialize UpdateService");
        }
    }

    /// <summary>
    /// Gets the current <see cref="App"/> instance in use
    /// </summary>
    public new static App Current => (App)Application.Current;

    #region UnhandledExceptions
    private void App_UnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        LogUnhandledException(e.Exception, "UI UnhandledException");
        ShowPlatformErrorDialog($"An unexpected error occurred. The application needs to be closed.\nSee crash details at {DirectResoucres.LocalDataPath} for more details");
    }

    private void CurrentDomain_UnhandledException(object sender, System.UnhandledExceptionEventArgs e)
    {
        LogUnhandledException((Exception)e.ExceptionObject, "AppDomain UnhandledException");
        ShowPlatformErrorDialog($"A critical error occurred. The application needs to be closed.\nSee crash details at {DirectResoucres.LocalDataPath} for more details");
    }

    private void TaskScheduler_UnobservedTaskException(object sender, UnobservedTaskExceptionEventArgs e)
    {
        e.SetObserved();
        LogUnhandledException(e.Exception, "Task UnobservedException");
        ShowPlatformErrorDialog($"A unobserved error occurred. The application needs to be closed.\nSee crash details at {DirectResoucres.LocalDataPath} for more details");
    }

    private void LogUnhandledException(Exception exception, string source)
    {
        try
        {
            this.Log().LogCritical(exception,
                "Unhandled exception ({Source}). Platform: {Platform}",
                source,
                DirectResoucres.Platform
            );

            // Save to crash file (platform-specific path)
            var crashPath = Path.Combine(
                DirectResoucres.LocalDataPath,
                "crashes",
                $"crash_{DateTime.Now:yyyyMMdd_HHmmss}.txt"
            );

            Directory.CreateDirectory(Path.GetDirectoryName(crashPath));
            File.WriteAllText(crashPath, $"""
                Exception Details:
                Time: {DateTime.Now}
                Platform: {DirectResoucres.Platform}
                Type: {exception.GetType().FullName}
                Message: {exception.Message}
                Stack Trace: {exception.StackTrace}
                """);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to log unhandled exception: {ex.Message}");
        }
    }

    private async void ShowPlatformErrorDialog(string message)
    {
        try
        {
            await MessageBox.Show("AppCrash".Localize(), message, Helpers.Enums.MessageBoxButtons.Ok);
            Application.Current.Exit();

        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Error: {message}");
        }
        Process.GetCurrentProcess().Kill();
    }
    #endregion
}
