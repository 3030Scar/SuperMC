using CommunityToolkit.Mvvm.DependencyInjection;
using Emerald.CoreX.Models;
using Emerald.CoreX.Services;
using Emerald.Helpers;
using Emerald.CoreX.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
            
            // Load accounts from service
            await _accountService.LoadAllAccountsAsync();
            
            // Bind to ListView
            AccountsList.ItemsSource = _accountService.Accounts;
            
            // Update UI based on account count
            UpdateEmptyState();
            
            // Subscribe to collection changes
            _accountService.Accounts.CollectionChanged += (s, e) => UpdateEmptyState();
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

    private void UpdateEmptyState()
    {
        EmptyState.Visibility = _accountService.Accounts.Count == 0 
            ? Visibility.Visible 
            : Visibility.Collapsed;
    }

    private async void AddMicrosoftAccount_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            _logger.LogInformation("Adding Microsoft account...");
            btnAddMicrosoft.IsEnabled = false;
            
            await _accountService.SignInMicrosoftAccountAsync();
            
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
            btnAddMicrosoft.IsEnabled = true;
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
        try
        {
            var button = sender as Button;
            var account = button.Tag as EAccount;

            if (account == null)
            {
                _logger.LogWarning("UseAccount clicked but account is null");
                return;
            }

            _logger.LogInformation("Using account: {Name} ({Type})", account.Name, account.Type);
            
            button.IsEnabled = false;
            
            // Authenticate the account
            var session = await _accountService.AuthenticateAccountAsync(account);
            
            // Store the session in the app (you'll need to add this to your GamesPageViewModel or similar)
            // For now, we'll just show a success message
            var dialog = new ContentDialog
            {
                Title = "Success".Localize(),
                Content = $"Logged in as {session.Username}",
                CloseButtonText = "OK".Localize(),
                XamlRoot = this.XamlRoot
            };
            await dialog.ShowAsync();
            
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
            var button = sender as Button;
            if (button != null)
            {
                button.IsEnabled = true;
            }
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
