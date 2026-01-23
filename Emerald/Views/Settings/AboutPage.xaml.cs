using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using System.IO;
using Emerald.Helpers;
using System;

namespace Emerald.Views.Settings;

public sealed partial class AboutPage : Page
{
    public AboutPage()
    {
        this.InitializeComponent();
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
            
            // Show a simple notification (you can enhance this with a teaching tip if needed)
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
            
            // Ensure directory exists
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
            }

            // Open folder in file explorer
#if WINDOWS
            var folder = await Windows.Storage.StorageFolder.GetFolderFromPathAsync(path);
            await Launcher.LaunchFolderAsync(folder);
#elif __ANDROID__
            // Android implementation if needed
#elif __IOS__
            // iOS implementation if needed
#elif __MACOS__
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "open",
                Arguments = path,
                UseShellExecute = true
            });
#else
            // Linux/Other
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
}
