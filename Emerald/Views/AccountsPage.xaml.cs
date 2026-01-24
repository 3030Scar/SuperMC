using CommunityToolkit.Mvvm.DependencyInjection;
using Emerald.CoreX.Models;
using Emerald.CoreX.Services;
using Emerald.Helpers;
using Emerald.CoreX.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Linq;
using Microsoft.Extensions.Logging;

namespace Emerald.Views;

public sealed partial class AccountsPage : Page
{
    private readonly IAccountService _accountService;
    private readonly ILogger _logger;

    public AccountsPage()
    {
        this.InitializeComponent();
        _accountService = Ioc.Default.GetService<IAccountService>();
        _logger = Ioc.Default.GetService<ILogger<AccountsPage>>();

        this.Loaded += AccountsPage_Loaded;
    }

    private async void AccountsPage_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            _logger.LogInformation("AccountsPage loaded, loading accounts...");
            
            // Load accounts from service (they should already be loaded from App.xaml.cs)
            await _accountService.LoadAllAccountsAsync();
            
            // Bind to ListView
            AccountsList.ItemsSource = _accountService.Accounts;
            
            // Subscribe to container content changing to update button states when items are rendered
            AccountsList.ContainerContentChanging += AccountsList_ContainerContentChanging;
            
            // Update current account display
            UpdateCurrentAccountCard();
            
            // Update UI based on account count
            UpdateEmptyState();
            
            // Subscribe to collection changes
            _accountService.Accounts.CollectionChanged += (s, args) => 
            {
                UpdateEmptyState();
                // Delay button update to allow UI to render
                this.DispatcherQueue.TryEnqueue(() => UpdateAccountButtons());
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load accounts");
            var dialog = new ContentDialog
            {
                Title = "Error".Localize(),
                Content = $"Failed to load accounts: {ex.Message}",
                CloseButtonText = "OK".Localize(),
                XamlRoot = this.XamlRoot
            };
            await dialog.ShowAsync();
        }
    }
    
    private void AccountsList_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
    {
        // When container content changes (item rendered), update button state
        if (args.Phase == 0 && args.Item is EAccount account)
        {
            // Register for callback after content is fully loaded
            args.RegisterUpdateCallback((s, e) =>
            {
                var container = e.ItemContainer;
                var useButton = FindChildByName<Button>(container, "UseButton");
                if (useButton != null)
                {
                    var currentAccount = _accountService.CurrentAccount;
                    useButton.IsEnabled = currentAccount == null || account.UUID != currentAccount.UUID;
                    _logger.LogDebug("Container changing - Updated button state for {Name}: {IsEnabled}", account.Name, useButton.IsEnabled);
                }
            });
        }
    }

    private void UpdateCurrentAccountCard()
    {
        var currentAccount = _accountService.CurrentAccount;
        
        if (currentAccount != null)
        {
            // Update account info first
            CurrentAccountName.Text = currentAccount.Name;
            CurrentAvatar.DisplayName = currentAccount.Name;
            CurrentAccountTypeText.Text = currentAccount.Type.ToString();
            CurrentAccountUUID.Text = $"UUID: {currentAccount.UUID}";
            
            // Set icon based on account type
            CurrentAccountTypeIcon.Glyph = currentAccount.Type == AccountType.Microsoft 
                ? "\uEC05"  // Microsoft icon
                : "\uF384"; // Offline icon
            
            // Show card with animation if it was hidden
            if (CurrentAccountCard.Visibility == Visibility.Collapsed)
            {
                CurrentAccountCard.Visibility = Visibility.Visible;
                ShowCardStoryboard.Begin();
            }
                
            _logger.LogInformation("Updated current account card for: {Name}", currentAccount.Name);
        }
        else
        {
            // Hide card with animation if it was visible
            if (CurrentAccountCard.Visibility == Visibility.Visible)
            {
                HideCardStoryboard.Begin();
                // Actual Visibility.Collapsed is set in HideCardStoryboard_Completed event
            }
            
            _logger.LogInformation("No current account, hiding card");
        }
        
        // Update all account buttons
        UpdateAccountButtons();
    }
    
    private void HideCardStoryboard_Completed(object sender, object e)
    {
        // Set visibility to Collapsed after animation completes
        CurrentAccountCard.Visibility = Visibility.Collapsed;
    }
    
    private void UpdateAccountButtons()
    {
        if (AccountsList.ItemsSource == null)
            return;
            
        var currentAccount = _accountService.CurrentAccount;
        
        // Find all UseButton controls in the ListView and update their state
        for (int i = 0; i < _accountService.Accounts.Count; i++)
        {
            var container = AccountsList.ContainerFromIndex(i) as ListViewItem;
            if (container != null)
            {
                var useButton = FindChildByName<Button>(container, "UseButton");
                if (useButton != null)
                {
                    var account = _accountService.Accounts[i];
                    // Disable button if this is the current account
                    useButton.IsEnabled = currentAccount == null || account.UUID != currentAccount.UUID;
                    
                    _logger.LogDebug("Updated button state for {Name}: {IsEnabled}", account.Name, useButton.IsEnabled);
                }
            }
        }
    }
    
    // Helper method to find child controls by name
    private T FindChildByName<T>(DependencyObject parent, string name) where T : FrameworkElement
    {
        if (parent == null)
            return null;
            
        int childCount = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < childCount; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            
            if (child is T element && element.Name == name)
                return element;
                
            var result = FindChildByName<T>(child, name);
            if (result != null)
                return result;
        }
        
        return null;
    }

    private void UpdateEmptyState()
    {
        EmptyState.Visibility = _accountService.Accounts.Count == 0 
            ? Visibility.Visible 
            : Visibility.Collapsed;
    }

    private void ShowLoading(string message = null)
    {
        if (!string.IsNullOrEmpty(message))
        {
            LoadingText.Text = message;
        }
        else
        {
            LoadingText.Text = "PleaseWait".Localize();
        }
        
        LoadingOverlay.Visibility = Visibility.Visible;
        LoadingRing.IsActive = true;
        
        // Disable interactive elements
        btnAddMicrosoft.IsEnabled = false;
        btnAddOffline.IsEnabled = false;
        AccountsList.IsEnabled = false;
        ContentScrollViewer.IsEnabled = false;
    }

    private void HideLoading()
    {
        LoadingOverlay.Visibility = Visibility.Collapsed;
        LoadingRing.IsActive = false;
        
        // Re-enable interactive elements
        btnAddMicrosoft.IsEnabled = true;
        btnAddOffline.IsEnabled = true;
        AccountsList.IsEnabled = true;
        ContentScrollViewer.IsEnabled = true;
    }

    private async void AddMicrosoftAccount_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            // Check if Microsoft login is available
            if (!_accountService.IsMicrosoftLoginAvailable)
            {
                _logger.LogWarning("Microsoft login is not available - MsalClientID.txt not found");
                var infoDialog = new ContentDialog
                {
                    Title = "MicrosoftLoginUnavailable".Localize(),
                    Content = "MicrosoftLoginUnavailableDescription".Localize(),
                    CloseButtonText = "OK".Localize(),
                    XamlRoot = this.XamlRoot
                };
                await infoDialog.ShowAsync();
                return;
            }
            
            _logger.LogInformation("Adding Microsoft account...");
            ShowLoading("SigningIn".Localize());
            
            await _accountService.SignInMicrosoftAccountAsync();
            
            // Update UI to show the new account and current account card
            UpdateCurrentAccountCard();
            UpdateEmptyState();
            
            _logger.LogInformation("Microsoft account added successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add Microsoft account");
            var dialog = new ContentDialog
            {
                Title = "Error".Localize(),
                Content = $"Failed to sign in: {ex.Message}",
                CloseButtonText = "OK".Localize(),
                XamlRoot = this.XamlRoot
            };
            await dialog.ShowAsync();
        }
        finally
        {
            HideLoading();
        }
    }

    private async void AddOfflineAccount_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            // Show input dialog for username
            var dialog = new ContentDialog
            {
                Title = "AddOfflineAccount".Localize(),
                PrimaryButtonText = "Add".Localize(),
                CloseButtonText = "Cancel".Localize(),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.XamlRoot
            };

            var inputBox = new TextBox
            {
                PlaceholderText = "Username".Localize(),
                Width = 300
            };

            dialog.Content = new StackPanel
            {
                Spacing = 12,
                Children =
                {
                    new TextBlock 
                    { 
                        Text = "EnterUsername".Localize(),
                        TextWrapping = TextWrapping.Wrap
                    },
                    inputBox
                }
            };

            var result = await dialog.ShowAsync();

            if (result == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(inputBox.Text))
            {
                _logger.LogInformation("Adding offline account: {Username}", inputBox.Text);
                _accountService.CreateOfflineAccount(inputBox.Text);
                _logger.LogInformation("Offline account added successfully");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add offline account");
            var dialog = new ContentDialog
            {
                Title = "Error".Localize(),
                Content = $"Failed to create account: {ex.Message}",
                CloseButtonText = "OK".Localize(),
                XamlRoot = this.XamlRoot
            };
            await dialog.ShowAsync();
        }
    }

    private async void UseAccount_Click(object sender, RoutedEventArgs e)
    {
        var button = sender as Button;
        
        try
        {
            var account = button?.Tag as EAccount;

            if (account == null)
            {
                _logger.LogWarning("UseAccount clicked but account is null");
                return;
            }

            _logger.LogInformation("Using account: {Name} ({Type})", account.Name, account.Type);
            
            // Show loading for Microsoft accounts (may require authentication)
            if (account.Type == AccountType.Microsoft && !account.HasValidToken)
            {
                ShowLoading("Authenticating".Localize());
            }
            else
            {
                ShowLoading("PleaseWait".Localize());
            }
            
            // Authenticate the account (this will set CurrentSession and CurrentAccount)
            var session = await _accountService.AuthenticateAccountAsync(account);
            
            // Update UI to show current logged in account (this also updates button states)
            UpdateCurrentAccountCard();
            
            _logger.LogInformation("Account authenticated successfully: {Username}", session.Username);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to authenticate account");
            
            var dialog = new ContentDialog
            {
                Title = "Error".Localize(),
                Content = $"Failed to authenticate: {ex.Message}",
                CloseButtonText = "OK".Localize(),
                XamlRoot = this.XamlRoot
            };
            await dialog.ShowAsync();
        }
        finally
        {
            HideLoading();
        }
    }

    private async void RemoveAccount_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var button = sender as Button;
            var account = button.Tag as EAccount;

            if (account == null)
            {
                _logger.LogWarning("RemoveAccount clicked but account is null");
                return;
            }

            // Confirm deletion
            var confirmDialog = new ContentDialog
            {
                Title = "ConfirmDelete".Localize(),
                Content = $"Are you sure you want to remove account '{account.Name}'?",
                PrimaryButtonText = "Yes".Localize(),
                CloseButtonText = "No".Localize(),
                DefaultButton = ContentDialogButton.Close,
                XamlRoot = this.XamlRoot
            };
            var result = await confirmDialog.ShowAsync();

            if (result == ContentDialogResult.Primary)
            {
                _logger.LogInformation("Removing account: {Name} ({Type})", account.Name, account.Type);
                await _accountService.RemoveAccountAsync(account);
                
                // Update UI after removal (this will hide card if no accounts left or if current account was removed)
                UpdateCurrentAccountCard();
                
                _logger.LogInformation("Account removed successfully");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remove account");
            var dialog = new ContentDialog
            {
                Title = "Error".Localize(),
                Content = $"Failed to remove account: {ex.Message}",
                CloseButtonText = "OK".Localize(),
                XamlRoot = this.XamlRoot
            };
            await dialog.ShowAsync();
        }
    }
}
