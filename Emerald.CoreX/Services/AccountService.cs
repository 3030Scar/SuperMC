using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.Auth.Microsoft.Sessions;
using Emerald.CoreX.Models;
using Emerald.Services;
using Microsoft.Extensions.Logging;
using Microsoft.Identity.Client;
using Uno.Extensions.Specialized;
using XboxAuthNet.Game.Accounts;
using XboxAuthNet.Game.Msal;
using XboxAuthNet.Game.Msal.OAuth;

namespace Emerald.CoreX.Services;

public class AccountService : IAccountService
{
    private readonly ILogger<AccountService> _logger;
    private readonly IBaseSettingsService _settingsService;
    private readonly ObservableCollection<EAccount> _accounts;
    private JELoginHandler? _loginHandler;
    private IPublicClientApplication? _msalApp;
    private MSession? _currentSession;
    private EAccount? _currentAccount;

    private const string ACCOUNTS_SETTINGS_KEY = "MinecraftAccounts";

    public ObservableCollection<EAccount> Accounts => _accounts;
    public MSession? CurrentSession => _currentSession;
    public EAccount? CurrentAccount => _currentAccount;
    public bool IsMicrosoftLoginAvailable => _loginHandler != null;

    public AccountService(ILogger<AccountService> logger, IBaseSettingsService settingsService)
    {
        _logger = logger;
        _settingsService = settingsService;
        _accounts = new ObservableCollection<EAccount>();
    }

    public async Task InitializeAsync(string clientId)
    {
        try
        {
            _logger.LogInformation("Initializing AccountService with client ID: {ClientId}", clientId);

            // Skip Microsoft login initialization if using dummy client ID (offline-only mode)
            if (string.IsNullOrWhiteSpace(clientId) || clientId == "dummy-client-id")
            {
                _logger.LogInformation("AccountService initialized in offline-only mode (no Microsoft login support)");
                return;
            }

            // Initialize MSAL application for Microsoft login
            _msalApp = await MsalClientHelper.BuildApplicationWithCache(clientId);

            // Use MSAL's built-in account cache for persistence
            // This will persist accounts between sessions
            _loginHandler = new JELoginHandlerBuilder()
                .WithLogger(_logger)
                .WithOAuthProvider(new MsalCodeFlowProvider(_msalApp))
                .Build();

            _logger.LogInformation("AccountService initialized successfully with Microsoft login support");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize AccountService with Microsoft login, but offline accounts will still work");
            // Don't throw - allow the app to continue with offline-only support
        }
    }

    public async Task LoadAllAccountsAsync()
    {
        try
        {
            _logger.LogInformation("Loading all accounts");

            // Clear current accounts
            _accounts.Clear();

            // Load all stored accounts (both offline and Microsoft)
            var storedAccounts = _settingsService.Get<List<EAccount>>(ACCOUNTS_SETTINGS_KEY, new List<EAccount>());
            _logger.LogInformation("Found {Count} stored accounts in settings", storedAccounts.Count);

            // Add all stored accounts (offline and Microsoft)
            foreach (var account in storedAccounts)
            {
                _accounts.Add(account);
                _logger.LogDebug("Loaded account: {Name} ({Type})", account.Name, account.Type);
            }

            var offlineCount = storedAccounts.Count(acc => acc.Type == AccountType.Offline);
            var microsoftCount = storedAccounts.Count(acc => acc.Type == AccountType.Microsoft);
            _logger.LogInformation("Loaded {OfflineCount} offline accounts and {MicrosoftCount} Microsoft accounts", 
                offlineCount, microsoftCount);

            _logger.LogInformation("Successfully loaded {Count} total accounts", _accounts.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load accounts");
            throw;
        }
    }

    public void CreateOfflineAccount(string username)
    {
        try
        {
            _logger.LogInformation("Creating offline account for username: {Username}", username);

            if (string.IsNullOrWhiteSpace(username))
            {
                throw new ArgumentException("Username cannot be empty", nameof(username));
            }

            // Check if account already exists
            if (_accounts.Any(acc => acc.Name.Equals(username, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"Account with username '{username}' already exists");
            }

            var account = new EAccount(username, AccountType.Offline);
            _accounts.Add(account);

             SaveAccounts();

            _logger.LogInformation("Successfully created offline account: {Username}", username);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create offline account for username: {Username}", username);
            throw;
        }
    }

    public async Task SignInMicrosoftAccountAsync()
    {
        try
        {
            _logger.LogInformation("Starting Microsoft account sign-in");

            if (_loginHandler == null || _msalApp == null)
            {
                throw new InvalidOperationException("LoginHandler not initialized. Call InitializeAsync first.");
            }

            // Authenticate interactively to add a new account
            var session = await _loginHandler.AuthenticateInteractively();

            _logger.LogInformation("Successfully signed in Microsoft account: {Username}", session.Username);
            
            // Get MSAL account identifier for storage
            var msalAccounts = await _msalApp.GetAccountsAsync();
            var msalAccount = msalAccounts.FirstOrDefault();
            var msalAccountId = msalAccount?.HomeAccountId?.Identifier ?? session.UUID;
            
            _logger.LogInformation("MSAL Account ID: {MsalAccountId}", msalAccountId);
            
            // Check if account already exists
            var existingAccount = _accounts.FirstOrDefault(acc => 
                acc.UUID == session.UUID && acc.Type == AccountType.Microsoft);
            
            if (existingAccount != null)
            {
                // Update existing account
                existingAccount.LastUsed = DateTime.UtcNow;
                existingAccount.UniqueId = msalAccountId;
                existingAccount.AccessToken = session.AccessToken;
                existingAccount.TokenExpiration = DateTime.UtcNow.AddHours(23);
                _logger.LogInformation("Updated existing Microsoft account: {Username}", session.Username);
                
                _currentSession = session;
                _currentAccount = existingAccount;
            }
            else
            {
                // Create new EAccount for the Microsoft account and add to collection
                var newAccount = new EAccount(session.Username, AccountType.Microsoft, session.UUID, msalAccountId);
                newAccount.LastUsed = DateTime.UtcNow;
                newAccount.AccessToken = session.AccessToken;
                newAccount.TokenExpiration = DateTime.UtcNow.AddHours(23);
                _accounts.Add(newAccount);
                _logger.LogInformation("Added new Microsoft account to collection: {Username} with MSAL ID: {MsalId}", session.Username, msalAccountId);
                
                _currentSession = session;
                _currentAccount = newAccount;
            }
            
            // Save accounts to persist the new Microsoft account
            SaveAccounts();
            
            _logger.LogInformation("Set current account to: {Username}", session.Username);
            
            return;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to sign in Microsoft account");
            throw;
        }
    }

    public async Task RemoveAccountAsync(EAccount account)
    {
        try
        {
            _logger.LogInformation("Removing account: {Name} ({Type})", account.Name, account.Type);

            // Check if this is the current account
            bool isCurrentAccount = _currentAccount != null && _currentAccount.UUID == account.UUID;

            if (account.Type == AccountType.Microsoft && _loginHandler != null)
            {
                // Sign out from Microsoft account
                var accounts = _loginHandler.AccountManager.GetAccounts().Select(x => x as JEGameAccount);
                var selectedAccount = accounts.FirstOrDefault(acc => acc?.Profile?.UUID == account.UUID);
               
                if (selectedAccount != null)
                {
                    await _loginHandler.Signout(selectedAccount);
                    _logger.LogInformation("Signed out Microsoft account: {Name}", account.Name);
                }
            }

            // Remove from collection
            _accounts.Remove(account);

            // If this was the current account, or if no accounts left, clear current session
            if (isCurrentAccount || _accounts.Count == 0)
            {
                _currentSession = null;
                _currentAccount = null;
                _logger.LogInformation("Cleared current session and account");
            }

            // Save updated accounts
            SaveAccounts();

            _logger.LogInformation("Successfully removed account: {Name}", account.Name);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to remove account: {Name}", account.Name);
            throw;
        }
    }

    public async Task<MSession> AuthenticateAccountAsync(EAccount account)
    {
        try
        {
            _logger.LogInformation("Authenticating account: {Name} ({Type})", account.Name, account.Type);

            MSession session;

            if (account.Type == AccountType.Offline)
            {
                // Use the account's saved UUID instead of generating a new one
                var uuid = account.UUID;
                if (string.IsNullOrWhiteSpace(uuid))
                {
                    uuid = Guid.NewGuid().ToString("N");
                    account.UUID = uuid;
                }
                session = new MSession(account.Name, "access_token", uuid);
                _logger.LogInformation("Created offline session for: {Name} with UUID: {UUID}", account.Name, uuid);
            }
            else if (account.Type == AccountType.Microsoft)
            {
                if (_loginHandler == null || _msalApp == null)
                {
                    throw new InvalidOperationException("LoginHandler not initialized. Call InitializeAsync first.");
                }

                // First, check if we have a valid cached token
                if (account.HasValidToken)
                {
                    _logger.LogInformation("Using cached token for {Name}, expires at {Expiration}", 
                        account.Name, account.TokenExpiration);
                    session = new MSession(account.Name, account.AccessToken, account.UUID);
                }
                else
                {
                    _logger.LogInformation("No valid cached token for {Name}, performing authentication", account.Name);
                    
                    // Perform interactive authentication
                    session = await _loginHandler.AuthenticateInteractively();
                    
                    _logger.LogInformation("Authentication successful for Microsoft account: {Name}", session.Username);
                    
                    // Update account information
                    account.Name = session.Username;
                    account.UUID = session.UUID;
                    account.AccessToken = session.AccessToken;
                    // Set token expiration to 23 hours from now (typical Xbox token lifetime is 24 hours)
                    account.TokenExpiration = DateTime.UtcNow.AddHours(23);
                    
                    // Update MSAL account ID
                    var msalAccounts = await _msalApp.GetAccountsAsync();
                    var msalAccount = msalAccounts.FirstOrDefault();
                    if (msalAccount != null)
                    {
                        account.UniqueId = msalAccount.HomeAccountId?.Identifier;
                        _logger.LogInformation("Updated MSAL account ID to: {MsalId}", account.UniqueId);
                    }
                }

                _logger.LogInformation("Authenticated Microsoft account: {Name}", account.Name);
            }
            else
            {
                throw new ArgumentException($"Unknown account type: {account.Type}");
            }

            // Update last used time
            account.LastUsed = DateTime.UtcNow;
            
            // Set as current session and account
            _currentSession = session;
            _currentAccount = account;
            
            SaveAccounts();

            return session;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to authenticate account: {Name}", account.Name);
            throw;
        }
    }

    public EAccount? GetMostRecentlyUsedAccount()
    {
        try
        {
            var mostRecent = _accounts.OrderByDescending(acc => acc.LastUsed).FirstOrDefault();

            if (mostRecent != null)
            {
                _logger.LogInformation("Most recently used account: {Name} (Last used: {LastUsed})",
                    mostRecent.Name, mostRecent.LastUsed);
            }
            else
            {
                _logger.LogInformation("No accounts available");
            }

            return mostRecent;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get most recently used account");
            return null;
        }
    }

    public async Task<MSession?> TryAutoAuthenticateAsync()
    {
        try
        {
            _logger.LogInformation("Attempting auto-authentication");

            var mostRecent = GetMostRecentlyUsedAccount();
            if (mostRecent == null)
            {
                _logger.LogInformation("No accounts available for auto-authentication");
                return null;
            }

            _logger.LogInformation("Auto-authenticating account: {Name} ({Type})", mostRecent.Name, mostRecent.Type);
            var session = await AuthenticateAccountAsync(mostRecent);
            _logger.LogInformation("Auto-authentication successful for account: {Name}", mostRecent.Name);
            
            // Current session and account are already set in AuthenticateAccountAsync
            return session;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Auto-authentication failed, user will need to manually login");
            return null;
        }
    }

    private void SaveAccounts()
    {
        try
        {
            var accountsToSave = _accounts.ToList();
            _settingsService.Set(ACCOUNTS_SETTINGS_KEY, accountsToSave);
             _loginHandler?.AccountManager.SaveAccounts();
            _logger.LogDebug("Saved {Count} accounts to settings", accountsToSave.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save accounts to settings");
            throw;
        }
    }
}
