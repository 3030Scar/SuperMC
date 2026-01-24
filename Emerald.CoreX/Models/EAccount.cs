using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

namespace Emerald.CoreX.Models;

public enum AccountType
{
    Offline,
    Microsoft
}

public class EAccount : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private AccountType _type;
    private string _uUID = string.Empty;
    private DateTime _lastUsed;
    private string _uniqueId = string.Empty;
    private string _accessToken = string.Empty;
    private DateTime _tokenExpiration = DateTime.MinValue;

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public string Name
    {
        get => _name;
        set { _name = value; OnPropertyChanged(); }
    }

    public AccountType Type
    {
        get => _type;
        set { _type = value; OnPropertyChanged(); }
    }

    public string UUID
    {
        get => _uUID;
        set { _uUID = value; OnPropertyChanged(); }
    }

    public DateTime LastUsed
    {
        get => _lastUsed;
        set { _lastUsed = value; OnPropertyChanged(); }
    }

    public string UniqueId
    {
        get => _uniqueId;
        set { _uniqueId = value; OnPropertyChanged(); }
    }

    /// <summary>
    /// Stores the access token for Microsoft accounts (for session reuse)
    /// </summary>
    public string AccessToken
    {
        get => _accessToken;
        set { _accessToken = value; OnPropertyChanged(); }
    }

    /// <summary>
    /// Token expiration time for Microsoft accounts
    /// </summary>
    public DateTime TokenExpiration
    {
        get => _tokenExpiration;
        set { _tokenExpiration = value; OnPropertyChanged(); }
    }

    public EAccount() { }

    public EAccount(string name, AccountType type, string uuid = "", string uniqueId = "")
    {
        Name = name;
        Type = type;
        // For offline accounts, generate a persistent UUID if not provided
        if (type == AccountType.Offline && string.IsNullOrWhiteSpace(uuid))
        {
            UUID = Guid.NewGuid().ToString("N"); // No hyphens format like Minecraft
        }
        else
        {
            UUID = uuid;
        }
        UniqueId = string.IsNullOrWhiteSpace(uniqueId) ? Guid.NewGuid().ToString() : uniqueId;
        LastUsed = DateTime.UtcNow;
    }

    /// <summary>
    /// Check if the stored token is still valid (not expired)
    /// </summary>
    [JsonIgnore]
    public bool HasValidToken => 
        Type == AccountType.Microsoft && 
        !string.IsNullOrWhiteSpace(AccessToken) && 
        TokenExpiration > DateTime.UtcNow.AddMinutes(5); // 5 minutes buffer
}
