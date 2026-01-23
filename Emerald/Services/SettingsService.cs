using Emerald.Helpers.Settings;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.IO;

namespace Emerald.Services;
public class SettingsService(IBaseSettingsService _baseService, ILogger<SettingsService> _logger)
{

    public Helpers.Settings.JSON.Settings Settings { get; private set; }
    public Helpers.Settings.JSON.Account[] Accounts { get; set; }

    public event EventHandler<string>? APINoMatch;


    public void LoadData()
    {
        try
        {
            _logger.LogInformation("Loading settings and accounts.");
            Settings = _baseService.Get("Settings", Helpers.Settings.JSON.Settings.CreateNew());
            Accounts = _baseService.Get("Accounts", Array.Empty<Helpers.Settings.JSON.Account>());

            if (Settings.APIVersion != DirectResoucres.SettingsAPIVersion)
            {
                _logger.LogWarning("API version mismatch. Triggering APINoMatch event.");
                var oldSettings = JsonSerializer.Serialize(Settings);
                APINoMatch?.Invoke(this, oldSettings);
                Settings = Helpers.Settings.JSON.Settings.CreateNew();
                _baseService.Set("Settings", Settings);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error loading settings data.");
        }
    }
    public void SaveData()
    {
        try
        {
            Settings.LastSaved = DateTime.Now;
            _baseService.Set("Settings", Settings);
            _baseService.Set("Accounts", Accounts);

            _logger.LogInformation("Settings and accounts saved successfully.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving data.");
        }
    }
}
