using System;
using System.ComponentModel;
using CommunityToolkit.Mvvm.DependencyInjection;
using Emerald.CoreX;
using Emerald.ViewModels;
using Emerald.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage;
using Windows.System;
using Path = System.IO.Path;
using System.IO;
using Emerald.UserControls;
using Emerald.Helpers;
using Emerald.CoreX.Helpers;

namespace Emerald.Views;

public sealed partial class GamesPage : Page
{
    public GamesPageViewModel ViewModel { get; }
    private ContentDialog? _addGameDialog;

    public GamesPage()
    {
        ViewModel = Ioc.Default.GetService<GamesPageViewModel>();
        DataContext = ViewModel;
        this.InitializeComponent();
        
        // Set up navigation callback - this is called from ViewModel when user needs to go to Accounts
        ViewModel.NavigateToAccountsAction = NavigateToAccountsPage;
        
        this.Log().LogInformation("GamesPage constructor called, navigation callback set");
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        
        // Ensure navigation callback is set (in case page was recreated)
        ViewModel.NavigateToAccountsAction = NavigateToAccountsPage;
        this.Log().LogInformation("OnNavigatedTo: Navigation callback set");
        
        await ViewModel.InitializeCommand.ExecuteAsync(null);
    }
    
    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        this.Log().LogInformation("OnNavigatedFrom called");
    }

    private async void AddGame_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.StartAddGameCommand.Execute(null);

        var wizardControl = new AddGameWizardControl();
        // The DataContext is inherited from the Page, so the wizard will use our ViewModel
        wizardControl.DataContext = ViewModel;

        _addGameDialog = wizardControl.ToContentDialog(null,defaultButton: ContentDialogButton.Primary);

        // We manage the dialog state manually here
        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        _addGameDialog.PrimaryButtonClick += OnDialogPrimaryButtonClick;
        _addGameDialog.SecondaryButtonClick += OnDialogSecondaryButtonClick;

        UpdateAddGameDialogButtons(); // Set initial button state
        await _addGameDialog.ShowAsync();

        // Clean up handlers to prevent memory leaks
        ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _addGameDialog.PrimaryButtonClick -= OnDialogPrimaryButtonClick;
        _addGameDialog.SecondaryButtonClick -= OnDialogSecondaryButtonClick;
        _addGameDialog = null;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // When a property that affects the button's state changes, we update it
        if (e.PropertyName is nameof(ViewModel.AddGameWizardStep) or nameof(ViewModel.IsPrimaryButtonEnabled))
        {
            UpdateAddGameDialogButtons();
        }
    }

    private void UpdateAddGameDialogButtons()
    {
        if (_addGameDialog is null) return;

        switch (ViewModel.AddGameWizardStep)
        {
            case 0: // Version Selection
                _addGameDialog.Title = "AddNewGameStep1".Localize();
                _addGameDialog.PrimaryButtonText = "Next".Localize();
                _addGameDialog.SecondaryButtonText = "Cancel".Localize();
                break;
            case 1: // Customize & Name
                _addGameDialog.Title = "AddNewGameStep2".Localize();
                _addGameDialog.PrimaryButtonText = "Create".Localize();
                _addGameDialog.SecondaryButtonText = "Back".Localize();
                break;
        }
        _addGameDialog.IsPrimaryButtonEnabled = ViewModel.IsPrimaryButtonEnabled;
    }

    private void OnDialogPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        // "Next" or "Create"
        if (ViewModel.AddGameWizardStep < 1) // If not on the last step
        {
            args.Cancel = true; // Keep dialog open
            ViewModel.GoToNextStepCommand.Execute(null);
        }
        else
        {
            // Last step, create game and let dialog close
            ViewModel.CreateGameCommand.Execute(null);
        }
    }

    private void OnDialogSecondaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        // "Back" or "Cancel"
        if (ViewModel.AddGameWizardStep > 0)
        {
            args.Cancel = true; // Keep dialog open
            ViewModel.GoToPreviousStepCommand.Execute(null);
        }
        // On step 0, do nothing, which lets the dialog close as "Cancel"
    }

    // Unchanged methods below...
    private async void ManageSettings_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutItem item && item.Tag is Game game)
        {
            var GameSettingsControl = new MinecraftSettingsUC()
            {
                ShowMainSettings = false
            };
            GameSettingsControl.GameSettings = game.Options;
            var SettingsDialog = GameSettingsControl.ToContentDialog($"{"GameSettings".Localize()} - {game.Version.DisplayName}", "Close".Localize());

            var result = await SettingsDialog.ShowAsync();

                var core = Ioc.Default.GetService<Core>();
                core.SaveGames();
        }
    }


    private async void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutItem item && item.Tag is Game game)
        {
            try
            {
                var folderPath = game.Path.BasePath;
                if (Directory.Exists(folderPath))
                {
                    await Launcher.LaunchFolderAsync(await StorageFolder.GetFolderFromPathAsync(folderPath));
                }
                else
                {
                    var notification = Ioc.Default.GetService<CoreX.Notifications.INotificationService>();
                    notification.Warning("FolderNotFound", "Game folder does not exist".Localize());
                }
            }
            catch (Exception ex)
            {
                this.Log().LogError(ex, "Failed to open game folder");
            }
        }
    }

    private void InstallGame_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is Game game)
        {
            _ = ViewModel.InstallGameCommand.ExecuteAsync(game);
        }
    }

    private void LaunchGame_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is Game game)
        {
            _ = ViewModel.LaunchGameCommand.ExecuteAsync(game);
        }
    }
    
    private void NavigateToAccountsPage()
    {
        try
        {
            this.Log().LogInformation("NavigateToAccountsPage called");
            
            // Get the root frame from window
            var rootFrame = App.Current.MainWindow.Content as Frame;
            if (rootFrame == null)
            {
                this.Log().LogError("Root frame not found in MainWindow.Content");
                return;
            }

            // Get MainPage from root frame
            var mainPage = rootFrame.Content as MainPage;
            if (mainPage == null)
            {
                this.Log().LogError("MainPage not found in rootFrame.Content");
                return;
            }

            // Get the content frame
            var frame = mainPage.FindName("frame") as Frame;
            if (frame == null)
            {
                this.Log().LogError("Frame not found in MainPage");
                return;
            }

            // Get NavView
            var navView = mainPage.FindName("NavView") as NavigationView;
            if (navView == null)
            {
                this.Log().LogError("NavView not found in MainPage");
                return;
            }

            // Find and select the Accounts menu item
            SquareNavigationViewItem accountsItem = null;
            foreach (var item in navView.MenuItems)
            {
                if (item is SquareNavigationViewItem navItem && navItem.Tag?.ToString() == "Accounts")
                {
                    accountsItem = navItem;
                    this.Log().LogInformation("Found Accounts item");
                    break;
                }
            }

            if (accountsItem == null)
            {
                this.Log().LogWarning("Accounts navigation item not found");
                return;
            }

            // Navigate to Accounts page
            this.Log().LogInformation("Navigating to Accounts page");
            frame.Navigate(typeof(AccountsPage), null, new Microsoft.UI.Xaml.Media.Animation.EntranceNavigationTransitionInfo());
            
            // Update NavView selection and header
            navView.SelectedItem = accountsItem;
            (navView.Header as NavViewHeader).HeaderText = accountsItem.Name;
            
            // Hide server status card
            var serverStatusCard = mainPage.FindName("ServerStatusCard") as UserControls.ServerStatusCard;
            if (serverStatusCard != null)
            {
                serverStatusCard.Visibility = Visibility.Collapsed;
                serverStatusCard.Opacity = 0;
            }
        }
        catch (Exception ex)
        {
            this.Log().LogError(ex, "Failed to navigate to Accounts page");
        }
    }

    private void RemoveGame_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutItem item && item.Tag is Game game)
        {
            ViewModel.RemoveGameCommand.Execute(game);
        }
    }

    private async void RemoveGameWithFiles_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuFlyoutItem item && item.Tag is Game game)
        {
            await ViewModel.RemoveGameWithFilesCommand.ExecuteAsync(game);
        }
    }
}
