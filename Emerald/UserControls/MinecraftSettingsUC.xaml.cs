using System;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using Emerald.CoreX.Helpers;
using Emerald.CoreX.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using Windows.System;

namespace Emerald.UserControls;
public sealed partial class MinecraftSettingsUC : UserControl
{
    public bool ShowMainSettings
    {
        get => (bool)GetValue(ShowMainSettingsProperty);
        set => SetValue(ShowMainSettingsProperty, value);
    }

    public static readonly DependencyProperty ShowMainSettingsProperty =
        DependencyProperty.Register(nameof(ShowMainSettings), typeof(bool), typeof(MinecraftSettingsUC), new PropertyMetadata(false));

    public GameSettings GameSettings
    {
        get => (GameSettings)GetValue(GameSettingsProperty);
        set => SetValue(GameSettingsProperty, value);
    }

    public static readonly DependencyProperty GameSettingsProperty =
        DependencyProperty.Register(nameof(GameSettings), typeof(GameSettings), typeof(MinecraftSettingsUC), new PropertyMetadata(null));

    // expose SS as a public property if you bind to it from x:Bind in XAML, otherwise x:Bind may not resolve.
    public Services.SettingsService SS { get; }

    public MinecraftSettingsUC()
    {
        InitializeComponent();
        SS = Ioc.Default.GetService<Services.SettingsService>();
    }

    // helper method so we can call from multiple handlers
    private async Task PickMinecraftFolderAsync()
    {
        this.Log().LogInformation("Choosing MC path");

        var fop = new FolderPicker { CommitButtonText = "Select".Localize() };
        fop.FileTypeFilter.Add("*");

        if (DirectResoucres.Platform == "Windows")
            WinRT.Interop.InitializeWithWindow.Initialize(fop, WinRT.Interop.WindowNative.GetWindowHandle(App.Current.MainWindow));

        var f = await fop.PickSingleFolderAsync();

        if (f == null)
        {
            this.Log().LogInformation("User did not select a MC path");
            return;
        }

        var path = f.Path;
        this.Log().LogInformation("New Minecraft path: {path}", path);
        SS.Settings.Minecraft.Path = path;

        await Ioc.Default.GetService<CoreX.Core>().InitializeAndRefresh(new(path));
    }

    private async void btnChangeMPath_Click(object sender, RoutedEventArgs e)
    {
        await PickMinecraftFolderAsync();
    }

    private async void ChangePath_OnClick(object sender, RoutedEventArgs e)
    {
        // call the same helper instead of calling the handler with nulls
        await PickMinecraftFolderAsync();
    }

    private async void OpenFolder_OnClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = ShowMainSettings ? SS.Settings.Minecraft.Path : Path.Combine(SS.Settings.Minecraft.Path, CoreX.Core.GamesFolderName);
            
            // Ensure directory exists
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
                this.Log().LogInformation("Created directory: {path}", path);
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

            this.Log().LogInformation("Opened folder: {path}", path);
        }
        catch (Exception ex)
        {
            this.Log().LogError(ex, "Failed to open folder");
        }
    }

    private void CopyPath_OnClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = ShowMainSettings ? SS.Settings.Minecraft.Path : Path.Combine(SS.Settings.Minecraft.Path, CoreX.Core.GamesFolderName);
            var dp = new DataPackage();
            dp.SetText(path);
            Clipboard.SetContent(dp);
        }
        catch (Exception ex)
        {
            this.Log().LogError(ex, "Failed to copy path");
        }
    }

    private void AdjustRam(int delta)
    {
        // When manually adjusting RAM, disable auto memory
        if (GameSettings.UseAutoMemory)
        {
            GameSettings.UseAutoMemory = false;
        }
        
        int newValue = GameSettings.MaximumRamMb + delta;

        GameSettings.MaximumRamMb = Math.Clamp(
            newValue,
            DirectResoucres.MinRAM,
            DirectResoucres.MaxRAM
        );
    }

    private void btnRamPlus_Click(object sender, RoutedEventArgs e) => AdjustRam(256);
    private void btnRamMinus_Click(object sender, RoutedEventArgs e) => AdjustRam(-256);

    private void btnAutoRAM_Click(object sender, RoutedEventArgs e)
    {
        int sysMax = DirectResoucres.MaxRAM;

        int recommended = sysMax switch
        {
            <= 4096 => DirectResoucres.MinRAM,
            <= 8192 => sysMax / 3,
            <= 16384 => sysMax / 2,
            _ => (int)(sysMax * 0.65)
        };

        GameSettings.MaximumRamMb = recommended;
    }
}
