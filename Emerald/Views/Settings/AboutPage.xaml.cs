using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using System.IO;
using Emerald.Helpers;
using Emerald.Helpers.Enums;
using Emerald.Services;
using Emerald.CoreX.Helpers;
using CommunityToolkit.Mvvm.DependencyInjection;
using System;
using System.Threading.Tasks;

namespace Emerald.Views.Settings;

public sealed partial class AboutPage : Page
{
    private readonly UpdateService? _updateService;
    private readonly SettingsService? _settingsService;
    private bool _updateDownloaded = false;

    public AboutPage()
    {
        this.InitializeComponent();
        _updateService = Ioc.Default.GetService<UpdateService>();
        _settingsService = Ioc.Default.GetService<SettingsService>();
        
        if (_updateService != null)
        {
            _updateService.DownloadProgressChanged += OnDownloadProgressChanged;
            _updateService.UpdateReadyToInstall += OnUpdateReadyToInstall;
        }
        
        LoadInfo();
    }

    private void LoadInfo()
    {
        txtVersion.Text = DirectResoucres.AppVersion;
        txtBuildType.Text = DirectResoucres.BuildType;
        txtPlatform.Text = $"{DirectResoucres.Platform} ({DirectResoucres.Architecture})";
    }

    private void Version_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dataPackage = new DataPackage();
            dataPackage.SetText($"Version: {DirectResoucres.AppVersion}\nBuild Type: {DirectResoucres.BuildType}\nPlatform: {DirectResoucres.Platform}\nArchitecture: {DirectResoucres.Architecture}");
            Clipboard.SetContent(dataPackage);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to copy version info: {ex.Message}");
        }
    }

    private async void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = DirectResoucres.LocalDataPath;
            
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }

#if WINDOWS
            var folder = await Windows.Storage.StorageFolder.GetFolderFromPathAsync(path);
            await Launcher.LaunchFolderAsync(folder);
#elif __MACOS__
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "open",
                Arguments = path,
                UseShellExecute = true
            });
#else
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "xdg-open",
                Arguments = path,
                UseShellExecute = true
            });
#endif
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to open data folder: {ex.Message}");
        }
    }

    private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_updateService == null)
        {
            ShowUpdateStatus("UpdateServiceNotAvailable".Localize());
            return;
        }

        btnCheckUpdate.IsEnabled = false;
        UpdateStatusPanel.Visibility = Visibility.Visible;
        btnDownloadUpdate.Visibility = Visibility.Collapsed;
        btnInstallUpdate.Visibility = Visibility.Collapsed;
        UpdateProgressBar.Visibility = Visibility.Collapsed;
        
        ShowUpdateStatus("CheckingForUpdates".Localize());

        try
        {
            var includePrerelease = _settingsService?.Settings.App.Updates.IncludePreReleases ?? false;
            var result = await _updateService.CheckForUpdatesAsync(includePrerelease);

            if (result.HasError)
            {
                ShowUpdateStatus($"{"UpdateCheckFailed".Localize()}: {result.ErrorMessage}");
            }
            else if (result.UpdateAvailable)
            {
                ShowUpdateStatus($"{"UpdateAvailable".Localize()}: {result.CurrentVersion} -> {result.NewVersion}");
                btnDownloadUpdate.Visibility = Visibility.Visible;
            }
            else if (result.IsUpToDate)
            {
                ShowUpdateStatus("AlreadyLatestVersion".Localize());
            }
        }
        catch (Exception ex)
        {
            ShowUpdateStatus($"{"UpdateCheckFailed".Localize()}: {ex.Message}");
        }
        finally
        {
            btnCheckUpdate.IsEnabled = true;
        }
    }

    private async void DownloadUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_updateService == null) return;

        btnDownloadUpdate.IsEnabled = false;
        UpdateProgressBar.Visibility = Visibility.Visible;
        UpdateProgressBar.Value = 0;
        
        ShowUpdateStatus("DownloadingUpdate".Localize());

        try
        {
            var success = await _updateService.DownloadUpdateAsync();
            
            if (!success)
            {
                ShowUpdateStatus("DownloadFailed".Localize());
                btnDownloadUpdate.IsEnabled = true;
            }
        }
        catch (Exception ex)
        {
            ShowUpdateStatus($"{"DownloadFailed".Localize()}: {ex.Message}");
            btnDownloadUpdate.IsEnabled = true;
            UpdateProgressBar.Visibility = Visibility.Collapsed;
        }
    }

    private void OnDownloadProgressChanged(object? sender, int progress)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            UpdateProgressBar.Value = progress;
        });
    }

    private void OnUpdateReadyToInstall(object? sender, EventArgs e)
    {
        _updateDownloaded = true;
        DispatcherQueue.TryEnqueue(() =>
        {
            UpdateProgressBar.Visibility = Visibility.Collapsed;
            btnDownloadUpdate.Visibility = Visibility.Collapsed;
            btnInstallUpdate.Visibility = Visibility.Visible;
            ShowUpdateStatus("UpdateReadyToInstall".Localize());
        });
    }

    private async void InstallUpdate_Click(object sender, RoutedEventArgs e)
    {
        if (_updateService == null || !_updateDownloaded) return;

        var result = await MessageBox.Show(
            "InstallUpdate".Localize(),
            "RestartToApplyUpdate".Localize(),
            MessageBoxButtons.YesNo);

        if (result == MessageBoxResults.Yes)
        {
            _updateService.ApplyUpdateAndRestart();
        }
    }

    private void ShowUpdateStatus(string message)
    {
        txtUpdateStatus.Text = message;
    }
}
