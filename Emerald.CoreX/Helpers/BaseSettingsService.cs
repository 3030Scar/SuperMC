using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Text.Json.Serialization;
using System;
using System.IO;
using System.Threading.Tasks;

namespace Emerald.Services;

public class BaseSettingsService : IBaseSettingsService
{
    private readonly ILogger<BaseSettingsService> _logger;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };
    private readonly string _settingsFolder;

    public event EventHandler<string>? APINoMatch;

    public BaseSettingsService(ILogger<BaseSettingsService> logger)
    {
        _logger = logger;
        // Use .SuperMC folder in application directory
        _settingsFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".SuperMC", "__settings__");
        Directory.CreateDirectory(_settingsFolder);
        _logger.LogInformation("Settings folder initialized at: {Path}", _settingsFolder);
    }

    public void Set<T>(string key, T value, bool storeInFile = false)
    {
        try
        {
            string json = JsonSerializer.Serialize(value, _jsonOptions);
            string filePath = Path.Combine(_settingsFolder, $"{key}.json");
            File.WriteAllText(filePath, json);
            _logger.LogDebug("Saved setting '{Key}' to {Path}", key, filePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving key '{Key}'", key);
        }
    }

    public T Get<T>(string key, T defaultVal, bool loadFromFile = false)
    {
        try
        {
            string filePath = Path.Combine(_settingsFolder, $"{key}.json");
            
            if (File.Exists(filePath))
            {
                string json = File.ReadAllText(filePath);
                if (!string.IsNullOrWhiteSpace(json))
                {
                    var result = JsonSerializer.Deserialize<T>(json, _jsonOptions);
                    if (result != null)
                    {
                        _logger.LogDebug("Loaded setting '{Key}' from {Path}", key, filePath);
                        return result;
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading key '{Key}', returning default value", key);
        }

        // if all else fails, persist default so next time there's a valid value
        Set(key, defaultVal, storeInFile: loadFromFile);
        return defaultVal;
    }

    private async Task SaveToFileAsync<T>(string key, T value)
    {
        try
        {
            string filePath = Path.Combine(_settingsFolder, $"{key}.json");
            string json = JsonSerializer.Serialize(value, _jsonOptions);
            await File.WriteAllTextAsync(filePath, json);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving file for key '{Key}'", key);
        }
    }

    private async Task<T> LoadFromFileAsync<T>(string key, T defaultVal)
    {
        try
        {
            string filePath = Path.Combine(_settingsFolder, $"{key}.json");
            
            if (File.Exists(filePath))
            {
                string json = await File.ReadAllTextAsync(filePath);
                return JsonSerializer.Deserialize<T>(json, _jsonOptions) ?? defaultVal;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading file for key '{Key}'", key);
        }
        
        return defaultVal;
    }
}
