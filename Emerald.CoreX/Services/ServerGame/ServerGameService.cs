using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CmlLib.Core;
using Emerald.CoreX.Helpers;
using Emerald.CoreX.Notifications;
using Microsoft.Extensions.Logging;

namespace Emerald.CoreX.Services.ServerGame;

/// <summary>
/// Service for downloading and syncing game files from the server.
/// Supports IIS directory listing format for file discovery.
/// </summary>
public class ServerGameService
{
    private readonly ILogger _logger;
    private readonly HttpClient _httpClient;
    private readonly INotificationService _notify;
    
    /// <summary>
    /// Base URL of the server file directory
    /// </summary>
    public string ServerBaseUrl { get; set; } = "http://x6.sjcmc.cn:34056/";

    /// <summary>
    /// Minimum folder size in bytes to consider a game as properly installed (200MB)
    /// </summary>
    private const long MinimumGameFolderSize = 200 * 1024 * 1024;

    /// <summary>
    /// Folders to sync from server
    /// </summary>
    private static readonly string[] SyncFolders = ["mods", "resourcepacks", "shaderpacks"];

    public ServerGameService(ILogger<ServerGameService> logger, INotificationService notify)
    {
        _logger = logger;
        _notify = notify;
        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(30) // Long timeout for large file downloads
        };
        
        _logger.LogInformation("ServerGameService initialized with base URL: {Url}", ServerBaseUrl);
    }

    #region Public API

    /// <summary>
    /// Fetches and parses the game.json from the server.
    /// </summary>
    /// <returns>ServerGameInfo containing game configuration, or null if failed</returns>
    public async Task<ServerGameInfo?> GetServerGameInfoAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("=== GetServerGameInfoAsync Started ===");
        _logger.LogInformation("Fetching game.json from: {Url}", ServerBaseUrl + "game.json");
        
        try
        {
            var response = await _httpClient.GetAsync(ServerBaseUrl + "game.json", cancellationToken);
            _logger.LogInformation("HTTP Response Status: {Status}", response.StatusCode);
            
            response.EnsureSuccessStatusCode();
            
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogDebug("Received game.json content (length: {Length}): {Content}", json.Length, json);
            
            // The game.json is an array of SavedGameCollection
            var gameInfoArray = JsonSerializer.Deserialize<ServerGameInfo[]>(json);
            
            if (gameInfoArray == null || gameInfoArray.Length == 0)
            {
                _logger.LogWarning("game.json is empty or invalid");
                return null;
            }

            // Return the first collection (should only be one)
            var gameInfo = gameInfoArray[0];
            _logger.LogInformation("Successfully parsed game.json. BasePath: {BasePath}, Games count: {Count}", 
                gameInfo.BasePath, gameInfo.Games?.Length ?? 0);
            
            if (gameInfo.Games != null)
            {
                foreach (var game in gameInfo.Games)
                {
                    _logger.LogInformation("  - Game: {Name}, Version: {Version}, Type: {Type}, ModVersion: {ModVersion}",
                        game.Version.DisplayName, game.Version.BasedOn, game.Version.Type, game.Version.ModVersion);
                }
            }

            return gameInfo;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error fetching game.json: {Message}", ex.Message);
            return null;
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "JSON parsing error for game.json: {Message}", ex.Message);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error fetching game.json: {Message}", ex.Message);
            return null;
        }
    }

    /// <summary>
    /// Downloads the game zip file from the server and extracts it to the specified path.
    /// </summary>
    /// <param name="gameName">Name of the game (used to find the zip file)</param>
    /// <param name="targetPath">Path to extract the game files to</param>
    /// <param name="progress">Progress reporter</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>True if download and extraction succeeded</returns>
    public async Task<bool> DownloadGameAsync(
        string gameName, 
        string targetPath,
        IProgress<ServerGameProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("=== DownloadGameAsync Started ===");
        _logger.LogInformation("Game Name: {GameName}", gameName);
        _logger.LogInformation("Target Path: {TargetPath}", targetPath);

        var not = _notify.Create(
            "DownloadingGame",
            $"正在下载游戏: {gameName}",
            progress: 0,
            isIndeterminate: false,
            isCancellable: true
        );

        try
        {
            // Construct the zip file URL
            var zipFileName = $"{gameName}.zip";
            var zipUrl = ServerBaseUrl + Uri.EscapeDataString(zipFileName);
            _logger.LogInformation("Zip URL: {Url}", zipUrl);

            // Create temp file path for download
            var tempZipPath = Path.Combine(Path.GetTempPath(), $"emerald_game_{Guid.NewGuid()}.zip");
            _logger.LogInformation("Temp zip path: {Path}", tempZipPath);

            // Report progress: Starting download
            progress?.Report(new ServerGameProgress
            {
                CurrentOperation = "正在下载游戏压缩包",
                CurrentFile = zipFileName,
                OverallProgress = 0,
                TotalFiles = 1,
                ProcessedFiles = 0
            });

            // Download the zip file
            _logger.LogInformation("Starting download from: {Url}", zipUrl);
            var downloadSuccess = await DownloadFileWithProgressAsync(
                zipUrl, 
                tempZipPath,
                (downloadProgress) =>
                {
                    progress?.Report(new ServerGameProgress
                    {
                        CurrentOperation = "正在下载游戏压缩包",
                        CurrentFile = zipFileName,
                        OverallProgress = downloadProgress * 0.8, // Download is 80% of total progress
                        FileProgress = downloadProgress,
                        TotalFiles = 1,
                        ProcessedFiles = 0
                    });
                    _notify.Update(not.Id, progress: downloadProgress * 0.8 / 100.0);
                },
                cancellationToken);

            if (!downloadSuccess)
            {
                _logger.LogError("Failed to download game zip file");
                _notify.Complete(not.Id, false, "下载游戏失败");
                return false;
            }

            _logger.LogInformation("Download completed. File size: {Size} bytes", new FileInfo(tempZipPath).Length);

            // Report progress: Starting extraction
            progress?.Report(new ServerGameProgress
            {
                CurrentOperation = "正在解压游戏文件",
                CurrentFile = "",
                OverallProgress = 80,
                TotalFiles = 1,
                ProcessedFiles = 0
            });
            _notify.Update(not.Id, message: "正在解压游戏文件...", progress: 0.8);

            // Ensure target directory exists
            Directory.CreateDirectory(targetPath);
            _logger.LogInformation("Target directory ensured: {Path}", targetPath);

            // Extract the zip file
            _logger.LogInformation("Starting extraction to: {Path}", targetPath);
            await ExtractZipWithProgressAsync(tempZipPath, targetPath, progress, cancellationToken);

            // Clean up temp file
            try
            {
                File.Delete(tempZipPath);
                _logger.LogInformation("Temp file deleted: {Path}", tempZipPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to delete temp file: {Path}", tempZipPath);
            }

            // Report progress: Complete
            progress?.Report(new ServerGameProgress
            {
                CurrentOperation = "下载完成",
                CurrentFile = "",
                OverallProgress = 100,
                TotalFiles = 1,
                ProcessedFiles = 1
            });

            _logger.LogInformation("=== DownloadGameAsync Completed Successfully ===");
            _notify.Complete(not.Id, true, $"游戏 {gameName} 下载完成");
            return true;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Game download was cancelled");
            _notify.Complete(not.Id, false, "下载已取消");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading game: {Message}", ex.Message);
            _notify.Complete(not.Id, false, $"下载失败: {ex.Message}", ex);
            return false;
        }
    }

    /// <summary>
    /// Syncs the mods, resourcepacks, and shaderpacks folders from the server.
    /// Downloads missing files and removes extra files.
    /// </summary>
    /// <param name="gameName">Name of the game folder on the server</param>
    /// <param name="localGamePath">Local path to the game folder</param>
    /// <param name="progress">Progress reporter</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Sync result with details of operations performed</returns>
    public async Task<SyncResult> SyncGameFoldersAsync(
        string gameName,
        string localGamePath,
        IProgress<ServerGameProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("=== SyncGameFoldersAsync Started ===");
        _logger.LogInformation("Game Name: {GameName}", gameName);
        _logger.LogInformation("Local Game Path: {Path}", localGamePath);

        var result = new SyncResult { Success = true };

        var not = _notify.Create(
            "SyncingGame",
            $"正在同步游戏: {gameName}",
            progress: 0,
            isIndeterminate: false,
            isCancellable: true
        );

        try
        {
            var totalFolders = SyncFolders.Length;
            var processedFolders = 0;

            foreach (var folderName in SyncFolders)
            {
                _logger.LogInformation("Processing sync folder: {Folder}", folderName);
                
                progress?.Report(new ServerGameProgress
                {
                    CurrentOperation = $"正在同步 {folderName} 文件夹",
                    CurrentFile = "",
                    OverallProgress = (double)processedFolders / totalFolders * 100
                });
                _notify.Update(not.Id, message: $"正在同步 {folderName}...", progress: (double)processedFolders / totalFolders);

                var folderResult = await SyncSingleFolderAsync(
                    gameName, 
                    localGamePath, 
                    folderName,
                    progress,
                    cancellationToken);

                result.FilesDownloaded += folderResult.FilesDownloaded;
                result.FilesDeleted += folderResult.FilesDeleted;
                result.Errors.AddRange(folderResult.Errors);
                
                if (!folderResult.Success)
                {
                    result.Success = false;
                }

                processedFolders++;
            }

            result.Message = $"同步完成: 下载 {result.FilesDownloaded} 个文件, 删除 {result.FilesDeleted} 个文件";
            
            _logger.LogInformation("=== SyncGameFoldersAsync Completed ===");
            _logger.LogInformation("Result: {Message}", result.Message);
            
            _notify.Complete(not.Id, result.Success, result.Message);
            return result;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Game sync was cancelled");
            result.Success = false;
            result.Message = "同步已取消";
            _notify.Complete(not.Id, false, "同步已取消");
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error syncing game folders: {Message}", ex.Message);
            result.Success = false;
            result.Message = $"同步失败: {ex.Message}";
            result.Errors.Add(ex.Message);
            _notify.Complete(not.Id, false, result.Message, ex);
            return result;
        }
    }

    /// <summary>
    /// Checks if a game needs to be downloaded (doesn't exist or is too small).
    /// </summary>
    /// <param name="gamePath">Path to the game folder</param>
    /// <returns>True if the game needs to be downloaded</returns>
    public bool NeedsDownload(string gamePath)
    {
        _logger.LogInformation("Checking if game needs download: {Path}", gamePath);

        if (!Directory.Exists(gamePath))
        {
            _logger.LogInformation("Game folder does not exist, needs download");
            return true;
        }

        var folderSize = GetDirectorySize(gamePath);
        _logger.LogInformation("Game folder size: {Size} bytes ({SizeMB} MB), minimum required: {MinSize} MB",
            folderSize, folderSize / (1024 * 1024), MinimumGameFolderSize / (1024 * 1024));

        if (folderSize < MinimumGameFolderSize)
        {
            _logger.LogInformation("Game folder is too small, needs download");
            return true;
        }

        _logger.LogInformation("Game folder exists and is large enough, no download needed");
        return false;
    }

    /// <summary>
    /// Lists all files available on the server in the specified directory.
    /// Parses IIS directory listing HTML format.
    /// </summary>
    /// <param name="relativePath">Relative path from server base URL</param>
    /// <returns>List of file entries</returns>
    public async Task<List<ServerFileEntry>> ListServerFilesAsync(string relativePath = "", CancellationToken cancellationToken = default)
    {
        var url = ServerBaseUrl + Uri.EscapeDataString(relativePath);
        _logger.LogInformation("Listing server files at: {Url}", url);

        try
        {
            var response = await _httpClient.GetAsync(url, cancellationToken);
            response.EnsureSuccessStatusCode();
            
            var html = await response.Content.ReadAsStringAsync(cancellationToken);
            var files = ParseIISDirectoryListing(html);
            
            _logger.LogInformation("Found {Count} entries in server directory", files.Count);
            foreach (var file in files)
            {
                _logger.LogDebug("  - {Name} ({Size} bytes, IsDir: {IsDir})", 
                    file.Name, file.Size, file.IsDirectory);
            }

            return files;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error listing server files: {Message}", ex.Message);
            return [];
        }
    }

    #endregion

    #region Private Helper Methods

    /// <summary>
    /// Parses IIS directory listing HTML to extract file information.
    /// </summary>
    private List<ServerFileEntry> ParseIISDirectoryListing(string html)
    {
        var entries = new List<ServerFileEntry>();
        
        // IIS directory listing format typically has lines like:
        // <date> <time> <dir or size> <name>
        // Or in anchor tags: <a href="filename">filename</a>
        
        // Try to find <pre> section which contains the file listing
        var preMatch = Regex.Match(html, @"<pre[^>]*>(.*?)</pre>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        
        if (preMatch.Success)
        {
            var content = preMatch.Groups[1].Value;
            _logger.LogDebug("Found <pre> section content: {Content}", content);
            
            // Pattern for IIS directory listing lines
            // Format: "2026/1/26    17:10        <dir> [v1.2]探索自然2"
            // Or:     "2026/1/26    17:09    730599804 [v1.2]探索自然2.zip"
            var linePattern = @"(\d{4}/\d{1,2}/\d{1,2})\s+(\d{1,2}:\d{2})\s+(<dir>|\d+)\s+<[Aa][^>]*href=""([^""]+)""[^>]*>([^<]+)</[Aa]>";
            var matches = Regex.Matches(content, linePattern);
            
            foreach (Match match in matches)
            {
                var dateStr = match.Groups[1].Value;
                var timeStr = match.Groups[2].Value;
                var sizeOrDir = match.Groups[3].Value;
                var href = match.Groups[4].Value;
                var name = match.Groups[5].Value;
                
                // Skip parent directory links
                if (name == ".." || name == "[To Parent Directory]")
                    continue;
                
                var entry = new ServerFileEntry
                {
                    Name = Uri.UnescapeDataString(name.Trim()),
                    IsDirectory = sizeOrDir.Equals("<dir>", StringComparison.OrdinalIgnoreCase),
                    Size = sizeOrDir.Equals("<dir>", StringComparison.OrdinalIgnoreCase) ? 0 : long.TryParse(sizeOrDir, out var size) ? size : 0
                };

                // Try to parse date
                if (DateTime.TryParse($"{dateStr} {timeStr}", out var lastModified))
                {
                    entry.LastModified = lastModified;
                }

                entries.Add(entry);
                _logger.LogDebug("Parsed entry: Name={Name}, IsDir={IsDir}, Size={Size}", 
                    entry.Name, entry.IsDirectory, entry.Size);
            }
        }
        
        // If no entries found with pre pattern, try alternate anchor-based pattern
        if (entries.Count == 0)
        {
            _logger.LogDebug("No entries found with <pre> pattern, trying alternate pattern");
            
            var anchorPattern = @"<[Aa][^>]*href=""([^""]+)""[^>]*>([^<]+)</[Aa]>";
            var anchorMatches = Regex.Matches(html, anchorPattern);
            
            foreach (Match match in anchorMatches)
            {
                var href = match.Groups[1].Value;
                var name = match.Groups[2].Value;
                
                // Skip parent directory and system links
                if (string.IsNullOrWhiteSpace(name) || 
                    name == ".." || 
                    name.StartsWith("[") && name.EndsWith("]") ||
                    href.StartsWith("?") ||
                    href.StartsWith("/"))
                    continue;
                
                var entry = new ServerFileEntry
                {
                    Name = Uri.UnescapeDataString(name.Trim()),
                    IsDirectory = href.EndsWith("/") || !Path.HasExtension(name)
                };
                
                entries.Add(entry);
            }
        }

        return entries;
    }

    /// <summary>
    /// Downloads a file with progress reporting.
    /// </summary>
    private async Task<bool> DownloadFileWithProgressAsync(
        string url, 
        string filePath,
        Action<double>? progressCallback = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Downloading: {Url} -> {Path}", url, filePath);
        
        try
        {
            using var response = await _httpClient.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            
            _logger.LogInformation("Response status: {Status}, Content-Length: {Length}", 
                response.StatusCode, response.Content.Headers.ContentLength);
            
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? -1L;
            var canReportProgress = totalBytes > 0;

            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }

            using var contentStream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None, 8192, true);

            var buffer = new byte[81920]; // 80KB buffer for faster downloads
            long totalBytesRead = 0;
            int bytesRead;
            var lastProgressReport = DateTime.MinValue;

            while ((bytesRead = await contentStream.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                totalBytesRead += bytesRead;

                // Report progress at most every 100ms to avoid UI flooding
                if (canReportProgress && (DateTime.Now - lastProgressReport).TotalMilliseconds > 100)
                {
                    var progress = (double)totalBytesRead / totalBytes * 100;
                    progressCallback?.Invoke(progress);
                    lastProgressReport = DateTime.Now;
                    
                    _logger.LogDebug("Download progress: {Progress:F1}% ({Downloaded}/{Total} bytes)",
                        progress, totalBytesRead, totalBytes);
                }
            }

            progressCallback?.Invoke(100);
            _logger.LogInformation("Download completed: {TotalBytes} bytes written to {Path}", totalBytesRead, filePath);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Download failed: {Message}", ex.Message);
            return false;
        }
    }

    /// <summary>
    /// Extracts a zip file with progress reporting.
    /// </summary>
    private async Task ExtractZipWithProgressAsync(
        string zipPath, 
        string targetPath,
        IProgress<ServerGameProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Extracting: {ZipPath} -> {TargetPath}", zipPath, targetPath);
        
        await Task.Run(() =>
        {
            using var archive = ZipFile.OpenRead(zipPath);
            var totalEntries = archive.Entries.Count;
            var processedEntries = 0;

            _logger.LogInformation("Zip contains {Count} entries", totalEntries);

            foreach (var entry in archive.Entries)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var destinationPath = Path.Combine(targetPath, entry.FullName);
                
                // Handle directory entries
                if (string.IsNullOrEmpty(entry.Name))
                {
                    Directory.CreateDirectory(destinationPath);
                }
                else
                {
                    // Ensure parent directory exists
                    var parentDir = Path.GetDirectoryName(destinationPath);
                    if (!string.IsNullOrEmpty(parentDir))
                    {
                        Directory.CreateDirectory(parentDir);
                    }

                    // Extract file
                    entry.ExtractToFile(destinationPath, overwrite: true);
                    _logger.LogDebug("Extracted: {Name}", entry.FullName);
                }

                processedEntries++;
                
                // Report progress
                var extractProgress = 80 + (double)processedEntries / totalEntries * 20;
                progress?.Report(new ServerGameProgress
                {
                    CurrentOperation = "正在解压游戏文件",
                    CurrentFile = entry.FullName,
                    OverallProgress = extractProgress,
                    FileProgress = (double)processedEntries / totalEntries * 100,
                    TotalFiles = totalEntries,
                    ProcessedFiles = processedEntries
                });
            }

            _logger.LogInformation("Extraction completed: {Count} entries processed", processedEntries);
        }, cancellationToken);
    }

    /// <summary>
    /// Syncs a single folder (mods, resourcepacks, or shaderpacks).
    /// </summary>
    private async Task<SyncResult> SyncSingleFolderAsync(
        string gameName,
        string localGamePath,
        string folderName,
        IProgress<ServerGameProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var result = new SyncResult { Success = true };
        
        _logger.LogInformation("Syncing folder: {Folder} for game: {Game}", folderName, gameName);
        
        var serverFolderPath = $"{gameName}/{folderName}/";
        var localFolderPath = Path.Combine(localGamePath, folderName);

        // Ensure local folder exists
        Directory.CreateDirectory(localFolderPath);

        try
        {
            // Get server file list
            var serverFiles = await ListServerFolderFilesAsync(serverFolderPath, cancellationToken);
            _logger.LogInformation("Server has {Count} files in {Folder}", serverFiles.Count, folderName);

            // Get local file list
            var localFiles = Directory.Exists(localFolderPath) 
                ? Directory.GetFiles(localFolderPath).Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _logger.LogInformation("Local has {Count} files in {Folder}", localFiles.Count, folderName);

            var serverFileNames = serverFiles.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

            // Find files to download (on server but not local)
            var filesToDownload = serverFiles.Where(f => !localFiles.Contains(f.Name)).ToList();
            _logger.LogInformation("Files to download: {Count}", filesToDownload.Count);
            foreach (var f in filesToDownload)
            {
                _logger.LogDebug("  - To download: {Name}", f.Name);
            }

            // Find files to delete (local but not on server)
            var filesToDelete = localFiles.Where(f => !serverFileNames.Contains(f)).ToList();
            _logger.LogInformation("Files to delete: {Count}", filesToDelete.Count);
            foreach (var f in filesToDelete)
            {
                _logger.LogDebug("  - To delete: {Name}", f);
            }

            // Delete extra local files
            foreach (var fileName in filesToDelete)
            {
                var filePath = Path.Combine(localFolderPath, fileName);
                try
                {
                    File.Delete(filePath);
                    _logger.LogInformation("Deleted: {Path}", filePath);
                    result.FilesDeleted++;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to delete file: {Path}", filePath);
                    result.Errors.Add($"删除失败: {fileName}");
                }
            }

            // Download missing files
            var totalToDownload = filesToDownload.Count;
            var downloaded = 0;

            foreach (var serverFile in filesToDownload)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var fileUrl = ServerBaseUrl + Uri.EscapeDataString(gameName) + "/" + 
                              Uri.EscapeDataString(folderName) + "/" + 
                              Uri.EscapeDataString(serverFile.Name);
                var localFilePath = Path.Combine(localFolderPath, serverFile.Name);

                _logger.LogInformation("Downloading: {Name} from {Url}", serverFile.Name, fileUrl);

                progress?.Report(new ServerGameProgress
                {
                    CurrentOperation = $"正在同步 {folderName}",
                    CurrentFile = serverFile.Name,
                    FileProgress = 0,
                    ProcessedFiles = downloaded,
                    TotalFiles = totalToDownload
                });

                var success = await DownloadFileWithProgressAsync(
                    fileUrl, 
                    localFilePath,
                    p => progress?.Report(new ServerGameProgress
                    {
                        CurrentOperation = $"正在同步 {folderName}",
                        CurrentFile = serverFile.Name,
                        FileProgress = p,
                        ProcessedFiles = downloaded,
                        TotalFiles = totalToDownload
                    }),
                    cancellationToken);

                if (success)
                {
                    result.FilesDownloaded++;
                    _logger.LogInformation("Downloaded: {Name}", serverFile.Name);
                }
                else
                {
                    result.Errors.Add($"下载失败: {serverFile.Name}");
                    _logger.LogWarning("Failed to download: {Name}", serverFile.Name);
                }

                downloaded++;
            }

            _logger.LogInformation("Sync completed for {Folder}: Downloaded={Downloaded}, Deleted={Deleted}, Errors={Errors}",
                folderName, result.FilesDownloaded, result.FilesDeleted, result.Errors.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error syncing folder {Folder}: {Message}", folderName, ex.Message);
            result.Success = false;
            result.Errors.Add($"{folderName}: {ex.Message}");
        }

        return result;
    }

    /// <summary>
    /// Lists files in a server folder (not directories).
    /// </summary>
    private async Task<List<ServerFileEntry>> ListServerFolderFilesAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var entries = await ListServerFilesAsync(relativePath, cancellationToken);
        return entries.Where(e => !e.IsDirectory).ToList();
    }

    /// <summary>
    /// Calculates the total size of a directory.
    /// </summary>
    private long GetDirectorySize(string path)
    {
        if (!Directory.Exists(path))
            return 0;

        try
        {
            return Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
                .Sum(file => new FileInfo(file).Length);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error calculating directory size for: {Path}", path);
            return 0;
        }
    }

    #endregion
}
