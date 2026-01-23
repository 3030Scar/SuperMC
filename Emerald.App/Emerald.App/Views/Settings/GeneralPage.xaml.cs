using CmlLib.Core;
using Emerald.WinUI.Enums;
using Emerald.WinUI.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.IO;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using Windows.System;
using SS = Emerald.WinUI.Helpers.Settings.SettingsSystem;

namespace Emerald.WinUI.Views.Settings
{
    /// <summary>
    /// An empty page that can be used on its own or navigated to within a Frame.
    /// </summary>
    public sealed partial class GeneralPage : Page
    {
        public GeneralPage()
        {
            InitializeComponent();
        }

        private void btnChangeMPath_Click(object sender, RoutedEventArgs e)
        {
            MinecraftPath mcP;
            string path = "";
            async void Start()
            {
                var fop = new FolderPicker
                {
                    CommitButtonText = "Select".Localize()
                };
                WinRT.Interop.InitializeWithWindow.Initialize(fop, WinRT.Interop.WindowNative.GetWindowHandle(App.Current.MainWindow));
                var f = await fop.PickSingleFolderAsync();

                if (f != null)
                    path = f.Path;
                else
                    return;

                Try();

                async void Try()
                {
                    try
                    {
                        mcP = new(path);
                        SS.Settings.Minecraft.Path = path;
                        App.Current.Launcher.InitializeLauncher(mcP);
                    }
                    catch
                    {
                        var r = await MessageBox.Show("Error".Localize(), "MCPathFailed".Localize().Replace("{Path}", path), MessageBoxButtons.Custom, "Yes".Localize(), "SetDifMCPath".Localize());
                        if (r == MessageBoxResults.Yes)
                            Try();
                        else
                            Start();
                    }
                }
            }
            Start();
        }

        private async void btnOpenFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var path = SS.Settings.Minecraft.Path;
                
                // Ensure directory exists
                if (!Directory.Exists(path))
                {
                    Directory.CreateDirectory(path);
                }

                // Open folder in file explorer
                var folder = await Windows.Storage.StorageFolder.GetFolderFromPathAsync(path);
                await Launcher.LaunchFolderAsync(folder);
            }
            catch (Exception ex)
            {
                await MessageBox.Show("Error".Localize(), $"Failed to open folder: {ex.Message}", MessageBoxButtons.Ok);
            }
        }

        private void btnCopyPath_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var path = SS.Settings.Minecraft.Path;
                var dataPackage = new DataPackage();
                dataPackage.SetText(path);
                Clipboard.SetContent(dataPackage);
            }
            catch (Exception ex)
            {
                // Log error silently
                System.Diagnostics.Debug.WriteLine($"Failed to copy path: {ex.Message}");
            }
        }

        private void btnRamPlus_Click(object sender, RoutedEventArgs e) =>
            SS.Settings.Minecraft.RAM = SS.Settings.Minecraft.RAM + (SS.Settings.Minecraft.RAM >= DirectResoucres.MaxRAM ? 0 : (DirectResoucres.MaxRAM - SS.Settings.Minecraft.RAM >= 50 ? 50 : DirectResoucres.MaxRAM - SS.Settings.Minecraft.RAM));


        private void btnRamMinus_Click(object sender, RoutedEventArgs e) =>
            SS.Settings.Minecraft.RAM = SS.Settings.Minecraft.RAM - (SS.Settings.Minecraft.RAM <= DirectResoucres.MinRAM ? 0 : 50);


        private void btnAutoRAM_Click(object sender, RoutedEventArgs e) =>
            SS.Settings.Minecraft.RAM = DirectResoucres.MaxRAM / 2;
    }
}
