using Emerald.Models;
using Emerald.ViewModels;
using Emerald.CoreX.Helpers;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Emerald.UserControls;

public sealed partial class ServerStatusCard : UserControl
{
    public ServerStatusViewModel ViewModel { get; }
    private readonly ILogger _logger;

    public ServerStatusCard()
    {
        ViewModel = new ServerStatusViewModel();
        _logger = this.Log();
        this.InitializeComponent();
        this.DataContext = ViewModel;
        
        _logger.LogInformation("ServerStatusCard initialized");
        
        // Set up navigation callback for when user needs to go to Accounts page
        ViewModel.NavigateToAccountsAction = NavigateToAccountsPage;
    }

    private async void PlayButton_Click(object sender, RoutedEventArgs e)
    {
        _logger.LogInformation("Play button clicked");
        await ViewModel.PlayCommand.ExecuteAsync(null);
    }

    private void NavigateToAccountsPage()
    {
        try
        {
            _logger.LogInformation("NavigateToAccountsPage called from ServerStatusCard");
            
            // Get the root frame from window
            var rootFrame = App.Current.MainWindow.Content as Frame;
            if (rootFrame == null)
            {
                _logger.LogError("Root frame not found in MainWindow.Content");
                return;
            }

            // Get MainPage from root frame
            var mainPage = rootFrame.Content as MainPage;
            if (mainPage == null)
            {
                _logger.LogError("MainPage not found in rootFrame.Content");
                return;
            }

            // Get the content frame
            var frame = mainPage.FindName("frame") as Frame;
            if (frame == null)
            {
                _logger.LogError("Frame not found in MainPage");
                return;
            }

            // Get NavView
            var navView = mainPage.FindName("NavView") as NavigationView;
            if (navView == null)
            {
                _logger.LogError("NavView not found in MainPage");
                return;
            }

            // Find and select the Accounts menu item
            SquareNavigationViewItem? accountsItem = null;
            foreach (var item in navView.MenuItems)
            {
                if (item is SquareNavigationViewItem navItem && navItem.Tag?.ToString() == "Accounts")
                {
                    accountsItem = navItem;
                    _logger.LogInformation("Found Accounts item");
                    break;
                }
            }

            if (accountsItem == null)
            {
                _logger.LogWarning("Accounts navigation item not found");
                return;
            }

            // Navigate to Accounts page
            _logger.LogInformation("Navigating to Accounts page");
            frame.Navigate(typeof(Views.AccountsPage), null, new Microsoft.UI.Xaml.Media.Animation.EntranceNavigationTransitionInfo());
            
            // Update NavView selection and header
            navView.SelectedItem = accountsItem;
            if (navView.Header is NavViewHeader header)
            {
                header.HeaderText = accountsItem.Name;
            }
            
            // Hide server status card (if visible on the page we're navigating away from)
            var serverStatusCard = mainPage.FindName("ServerStatusCard") as ServerStatusCard;
            if (serverStatusCard != null)
            {
                serverStatusCard.Visibility = Visibility.Collapsed;
                serverStatusCard.Opacity = 0;
            }
            
            _logger.LogInformation("Navigation to Accounts page completed");
        }
        catch (System.Exception ex)
        {
            _logger.LogError(ex, "Failed to navigate to Accounts page");
        }
    }
}
