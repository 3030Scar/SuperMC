using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.DependencyInjection;
using Emerald.Services;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using System;

namespace Emerald.ViewModels;

public partial class ServerStatusViewModel : ObservableObject
{
    private readonly ServerStatusService _statusService;

    private bool _isOnline;
    public bool IsOnline
    {
        get => _isOnline;
        set => SetProperty(ref _isOnline, value);
    }

    private bool _isLoading = true;
    public bool IsLoading
    {
        get => _isLoading;
        set => SetProperty(ref _isLoading, value);
    }

    private string _statusText = "检查中...";
    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    private SolidColorBrush _statusColor = new SolidColorBrush(Colors.Gray);
    public SolidColorBrush StatusColor
    {
        get => _statusColor;
        set => SetProperty(ref _statusColor, value);
    }

    private string _playersInfo = "-/-";
    public string PlayersInfo
    {
        get => _playersInfo;
        set => SetProperty(ref _playersInfo, value);
    }

    private string _latencyInfo = "-";
    public string LatencyInfo
    {
        get => _latencyInfo;
        set => SetProperty(ref _latencyInfo, value);
    }

    private string _versionInfo = "-";
    public string VersionInfo
    {
        get => _versionInfo;
        set => SetProperty(ref _versionInfo, value);
    }

    private string _motd = "";
    public string Motd
    {
        get => _motd;
        set => SetProperty(ref _motd, value);
    }

    public ServerStatusViewModel()
    {
        _statusService = Ioc.Default.GetService<ServerStatusService>()!;
        
        // Subscribe to status updates
        _statusService.StatusUpdated += OnStatusUpdated;
        
        // Start monitoring
        _statusService.StartMonitoring();
    }

    private void OnStatusUpdated(object? sender, ServerStatus status)
    {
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
        }
        else
        {
            StatusText = "离线";
            StatusColor = new SolidColorBrush(Colors.Red);
            PlayersInfo = "-/-";
            LatencyInfo = "-";
            VersionInfo = "-";
            Motd = "";
        }
    }

    ~ServerStatusViewModel()
    {
        _statusService.StatusUpdated -= OnStatusUpdated;
    }
}
