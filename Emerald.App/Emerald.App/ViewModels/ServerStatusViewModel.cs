using Emerald.WinUI.Services;
using Microsoft.UI;
using Microsoft.UI.Xaml.Media;
using System;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Emerald.WinUI.ViewModels;

public class ServerStatusViewModel : INotifyPropertyChanged
{
    private readonly ServerStatusService _statusService;

    private bool _isOnline;
    public bool IsOnline
    {
        get => _isOnline;
        set
        {
            if (_isOnline != value)
            {
                _isOnline = value;
                OnPropertyChanged();
            }
        }
    }

    private bool _isLoading = true;
    public bool IsLoading
    {
        get => _isLoading;
        set
        {
            if (_isLoading != value)
            {
                _isLoading = value;
                OnPropertyChanged();
            }
        }
    }

    private string _statusText = "检查中...";
    public string StatusText
    {
        get => _statusText;
        set
        {
            if (_statusText != value)
            {
                _statusText = value;
                OnPropertyChanged();
            }
        }
    }

    private SolidColorBrush _statusColor = new SolidColorBrush(Colors.Gray);
    public SolidColorBrush StatusColor
    {
        get => _statusColor;
        set
        {
            if (_statusColor != value)
            {
                _statusColor = value;
                OnPropertyChanged();
            }
        }
    }

    private string _playersInfo = "-/-";
    public string PlayersInfo
    {
        get => _playersInfo;
        set
        {
            if (_playersInfo != value)
            {
                _playersInfo = value;
                OnPropertyChanged();
            }
        }
    }

    private string _latencyInfo = "-";
    public string LatencyInfo
    {
        get => _latencyInfo;
        set
        {
            if (_latencyInfo != value)
            {
                _latencyInfo = value;
                OnPropertyChanged();
            }
        }
    }

    private string _versionInfo = "-";
    public string VersionInfo
    {
        get => _versionInfo;
        set
        {
            if (_versionInfo != value)
            {
                _versionInfo = value;
                OnPropertyChanged();
            }
        }
    }

    private string _motd = "";
    public string Motd
    {
        get => _motd;
        set
        {
            if (_motd != value)
            {
                _motd = value;
                OnPropertyChanged();
            }
        }
    }

    public ServerStatusViewModel(ServerStatusService statusService)
    {
        _statusService = statusService;
        
        // Subscribe to status updates
        _statusService.StatusUpdated += OnStatusUpdated;
        
        // Start monitoring
        _statusService.StartMonitoring();
        
        // Log for debugging
        System.Diagnostics.Debug.WriteLine("ServerStatusViewModel initialized and monitoring started");
    }

    private void OnStatusUpdated(object? sender, ServerStatus status)
    {
        System.Diagnostics.Debug.WriteLine($"Server status updated: IsOnline={status.IsOnline}");
        
        IsLoading = false;
        IsOnline = status.IsOnline;
        
        if (status.IsOnline)
        {
            StatusText = "在线";
            StatusColor = new SolidColorBrush(Colors.LimeGreen);
            PlayersInfo = $"{status.CurrentPlayers}/{status.MaxPlayers}";
            LatencyInfo = $"{status.Latency}ms";
            VersionInfo = status.Version ?? "-";
            Motd = status.Motd ?? "";
            
            System.Diagnostics.Debug.WriteLine($"Server online: {PlayersInfo} players, {LatencyInfo} latency");
        }
        else
        {
            StatusText = "离线";
            StatusColor = new SolidColorBrush(Colors.Red);
            PlayersInfo = "-/-";
            LatencyInfo = "-";
            VersionInfo = "-";
            Motd = "";
            
            System.Diagnostics.Debug.WriteLine("Server offline");
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
