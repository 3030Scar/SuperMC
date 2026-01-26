using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using Emerald.CoreX.Models;
using Emerald.CoreX.Versions;

namespace Emerald.CoreX.Services.ServerGame;

/// <summary>
/// Represents the game information parsed from game.json on the server.
/// Structure matches SavedGames.json format for easy integration.
/// </summary>
public class ServerGameInfo
{
    [JsonPropertyName("BasePath")]
    public string BasePath { get; set; } = string.Empty;

    [JsonPropertyName("Games")]
    public ServerGame[] Games { get; set; } = [];
}

/// <summary>
/// Represents a single game entry from the server's game.json
/// </summary>
public class ServerGame
{
    [JsonPropertyName("Path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("Version")]
    public ServerGameVersion Version { get; set; } = new();

    [JsonPropertyName("GameOptions")]
    public ServerGameOptions GameOptions { get; set; } = new();
}

/// <summary>
/// Version information for a server game
/// </summary>
public class ServerGameVersion
{
    [JsonPropertyName("Type")]
    public string Type { get; set; } = "Vanilla";

    [JsonPropertyName("BasedOn")]
    public string BasedOn { get; set; } = string.Empty;

    [JsonPropertyName("ReleaseType")]
    public string ReleaseType { get; set; } = "release";

    [JsonPropertyName("ModVersion")]
    public string? ModVersion { get; set; }

    [JsonPropertyName("DisplayName")]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Converts to CoreX Version type
    /// </summary>
    public Versions.Version ToCoreVersion()
    {
        var versionType = Type.ToLowerInvariant() switch
        {
            "forge" => Versions.Type.Forge,
            "fabric" => Versions.Type.Fabric,
            "quilt" => Versions.Type.Quilt,
            "liteloader" => Versions.Type.LiteLoader,
            "optifine" => Versions.Type.OptiFine,
            _ => Versions.Type.Vanilla
        };

        return new Versions.Version
        {
            Type = versionType,
            BasedOn = BasedOn,
            ReleaseType = ReleaseType,
            ModVersion = ModVersion,
            DisplayName = DisplayName
        };
    }
}

/// <summary>
/// Game options from server's game.json
/// </summary>
public class ServerGameOptions
{
    [JsonPropertyName("JVMArgs")]
    public string[] JVMArgs { get; set; } = [];

    [JsonPropertyName("UseAutoMemory")]
    public bool UseAutoMemory { get; set; } = true;

    [JsonPropertyName("MaximumRamMb")]
    public int MaximumRamMb { get; set; } = 8000;

    [JsonPropertyName("MinimumRamMb")]
    public int MinimumRamMb { get; set; } = 2040;

    [JsonPropertyName("IsDemo")]
    public bool IsDemo { get; set; }

    [JsonPropertyName("ScreenWidth")]
    public int ScreenWidth { get; set; }

    [JsonPropertyName("ScreenHeight")]
    public int ScreenHeight { get; set; }

    [JsonPropertyName("FullScreen")]
    public bool FullScreen { get; set; }

    [JsonPropertyName("ServerPort")]
    public int ServerPort { get; set; } = 25565;

    [JsonPropertyName("HashCheck")]
    public bool HashCheck { get; set; }

    [JsonPropertyName("AssetsCheck")]
    public bool AssetsCheck { get; set; }

    [JsonPropertyName("IsAdmin")]
    public bool IsAdmin { get; set; }

    /// <summary>
    /// Converts to CoreX GameSettings
    /// </summary>
    public GameSettings ToCoreGameSettings()
    {
        var settings = new GameSettings
        {
            UseAutoMemory = UseAutoMemory,
            MaximumRamMb = MaximumRamMb,
            MinimumRamMb = MinimumRamMb,
            IsDemo = IsDemo,
            ScreenWidth = ScreenWidth,
            ScreenHeight = ScreenHeight,
            FullScreen = FullScreen,
            ServerPort = ServerPort,
            HashCheck = HashCheck,
            AssetsCheck = AssetsCheck,
            IsAdmin = IsAdmin
        };

        // Add JVM args if provided
        if (JVMArgs != null)
        {
            foreach (var arg in JVMArgs)
            {
                // Skip placeholder strings
                if (!arg.Contains("CmlLib.Core.ProcessBuilder"))
                {
                    settings.JVMArgs.Add(arg);
                }
            }
        }

        return settings;
    }
}

/// <summary>
/// Represents a file entry from the IIS directory listing
/// </summary>
public class ServerFileEntry
{
    public string Name { get; set; } = string.Empty;
    public DateTime LastModified { get; set; }
    public long Size { get; set; }
    public bool IsDirectory { get; set; }
}

/// <summary>
/// Result of a sync operation
/// </summary>
public class SyncResult
{
    public bool Success { get; set; }
    public int FilesDownloaded { get; set; }
    public int FilesDeleted { get; set; }
    public List<string> Errors { get; set; } = [];
    public string Message { get; set; } = string.Empty;
}

/// <summary>
/// Progress information for download/sync operations
/// </summary>
public class ServerGameProgress
{
    public string CurrentOperation { get; set; } = string.Empty;
    public string CurrentFile { get; set; } = string.Empty;
    public double OverallProgress { get; set; }
    public double FileProgress { get; set; }
    public int TotalFiles { get; set; }
    public int ProcessedFiles { get; set; }
}
