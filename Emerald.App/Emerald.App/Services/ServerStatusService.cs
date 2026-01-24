using MineStatLib;
using Microsoft.UI.Dispatching;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Emerald.WinUI.Services;

public class ServerStatus
{
    public bool IsOnline { get; set; }
    public int CurrentPlayers { get; set; }
    public int MaxPlayers { get; set; }
    public long Latency { get; set; }
    public string? Version { get; set; }
    public string? Motd { get; set; }
}

public class ServerStatusService : IDisposable
{
    private const string ServerAddress = "mc.hypixel.net";
    private const ushort ServerPort = 25565;
    private const int CheckIntervalSeconds = 30; // Check every 30 seconds

    private Timer? _timer;
    private bool _isMonitoring;
    private readonly DispatcherQueue _dispatcherQueue;

    public event EventHandler<ServerStatus>? StatusUpdated;

    public ServerStatusService()
    {
        // Get the UI thread's dispatcher
        _dispatcherQueue = DispatcherQueue.GetForCurrentThread();
    }

    public void StartMonitoring()
    {
        if (_isMonitoring)
            return;

        _isMonitoring = true;
        
        // Check immediately
        _ = CheckServerStatusAsync();
        
        // Then check periodically
        _timer = new Timer(
            async _ => await CheckServerStatusAsync(),
            null,
            TimeSpan.FromSeconds(CheckIntervalSeconds),
            TimeSpan.FromSeconds(CheckIntervalSeconds));
    }

    public void StopMonitoring()
    {
        _isMonitoring = false;
        _timer?.Dispose();
        _timer = null;
    }

    private async Task CheckServerStatusAsync()
    {
        try
        {
            var status = await Task.Run(() =>
            {
                var ms = new MineStat(ServerAddress, ServerPort);
                return new ServerStatus
                {
                    IsOnline = ms.ServerUp,
                    CurrentPlayers = ms.ServerUp ? int.Parse(ms.CurrentPlayers) : 0,
                    MaxPlayers = ms.ServerUp ? int.Parse(ms.MaximumPlayers) : 0,
                    Latency = ms.ServerUp ? ms.Latency : 0,
                    Version = ms.ServerUp ? ms.Version : null,
                    Motd = ms.ServerUp ? ms.Stripped_Motd : null
                };
            });

            // Invoke the event on the UI thread
            _dispatcherQueue.TryEnqueue(() =>
            {
                StatusUpdated?.Invoke(this, status);
            });
        }
        catch (Exception)
        {
            // If there's an error, report server as offline on the UI thread
            _dispatcherQueue.TryEnqueue(() =>
            {
                StatusUpdated?.Invoke(this, new ServerStatus { IsOnline = false });
            });
        }
    }

    public void Dispose()
    {
        StopMonitoring();
        GC.SuppressFinalize(this);
    }
}
