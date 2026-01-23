using Emerald.WinUI.Helpers.Settings.JSON;
using System.Text.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Emerald.WinUI.Helpers.Settings
{
    public static class SettingsSystem
    {
        private static readonly string SettingsFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".SuperMC", "__settings__");
        
        static SettingsSystem()
        {
            Directory.CreateDirectory(SettingsFolder);
        }

        public static JSON.Settings Settings { get; private set; }
        public static Account[] Accounts { get; set; }

        public static event EventHandler<string>? APINoMatch;

        public static T GetSerializedFromSettings<T>(string key, T def)
        {
            try
            {
                string filePath = Path.Combine(SettingsFolder, $"{key}.json");
                
                if (File.Exists(filePath))
                {
                    string json = File.ReadAllText(filePath);
                    if (!string.IsNullOrWhiteSpace(json))
                    {
                        return JsonSerializer.Deserialize<T>(json);
                    }
                }
                
                // If file doesn't exist or is empty, save default
                string defJson = JsonSerializer.Serialize(def);
                File.WriteAllText(filePath, defJson);
                return def;
            }
            catch
            {
                // On error, save and return default
                try
                {
                    string filePath = Path.Combine(SettingsFolder, $"{key}.json");
                    string defJson = JsonSerializer.Serialize(def);
                    File.WriteAllText(filePath, defJson);
                }
                catch { }
                return def;
            }
        }

        public static void LoadData()
        {
            Settings = GetSerializedFromSettings("Settings", JSON.Settings.CreateNew());
            Accounts = GetSerializedFromSettings("Accounts", Array.Empty<Account>());

            if (Settings.APIVersion != DirectResoucres.SettingsAPIVersion)
            {
                string filePath = Path.Combine(SettingsFolder, "Settings.json");
                string oldSettings = File.Exists(filePath) ? File.ReadAllText(filePath) : "";
                
                APINoMatch?.Invoke(null, oldSettings);
                
                Settings = JSON.Settings.CreateNew();
                File.WriteAllText(filePath, Settings.Serialize());
            }
        }

        public static async Task CreateBackup(string system)
        {
            string backupsFile = Path.Combine(SettingsFolder, "backups.json");
            string json = "";
            
            if (File.Exists(backupsFile))
            {
                json = await File.ReadAllTextAsync(backupsFile);
            }
            
            var l = json.IsNullEmptyOrWhiteSpace() ? new Backups() : JsonSerializer.Deserialize<Backups>(json);

            var bl = l.AllBackups == null ? new List<SettingsBackup>() : l.AllBackups.ToList();
            bl.Add(new SettingsBackup() { Time = DateTime.Now, Backup = system });
            l.AllBackups = bl.ToArray();
            json = l.Serialize();

            await File.WriteAllTextAsync(backupsFile, json);
        }

        public static async Task DeleteBackup(int Index)
        {
            string backupsFile = Path.Combine(SettingsFolder, "backups.json");
            string json = "";
            
            if (File.Exists(backupsFile))
            {
                json = await File.ReadAllTextAsync(backupsFile);
            }
            
            var l = json.IsNullEmptyOrWhiteSpace() ? new Backups() : JsonSerializer.Deserialize<Backups>(json);

            var bl = l.AllBackups == null ? new List<SettingsBackup>() : l.AllBackups.ToList();
            bl.RemoveAt(Index);
            l.AllBackups = bl.ToArray();
            json = l.Serialize();

            await File.WriteAllTextAsync(backupsFile, json);
        }

        public static async Task DeleteBackup(DateTime time)
        {
            string backupsFile = Path.Combine(SettingsFolder, "backups.json");
            string json = "";
            
            if (File.Exists(backupsFile))
            {
                json = await File.ReadAllTextAsync(backupsFile);
            }
            
            var l = json.IsNullEmptyOrWhiteSpace() ? new Backups() : JsonSerializer.Deserialize<Backups>(json);

            var bl = l.AllBackups == null ? new List<SettingsBackup>() : l.AllBackups.ToList();
            bl.Remove(x => x.Time == time);
            l.AllBackups = bl.ToArray();
            json = l.Serialize();

            await File.WriteAllTextAsync(backupsFile, json);
        }

        public static async Task RenameBackup(DateTime time, string name)
        {
            string backupsFile = Path.Combine(SettingsFolder, "backups.json");
            string json = "";
            
            if (File.Exists(backupsFile))
            {
                json = await File.ReadAllTextAsync(backupsFile);
            }
            
            var l = json.IsNullEmptyOrWhiteSpace() ? new Backups() : JsonSerializer.Deserialize<Backups>(json);

            var bl = l.AllBackups == null ? new List<SettingsBackup>() : l.AllBackups.ToList();
            bl.FirstOrDefault(x => x.Time == time).Name = name;
            l.AllBackups = bl.ToArray();
            json = l.Serialize();

            await File.WriteAllTextAsync(backupsFile, json);
        }

        public static async Task<List<SettingsBackup>> GetBackups()
        {
            string backupsFile = Path.Combine(SettingsFolder, "backups.json");
            string json = "";
            
            if (File.Exists(backupsFile))
            {
                json = await File.ReadAllTextAsync(backupsFile);
            }
            
            var l = json.IsNullEmptyOrWhiteSpace() ? new Backups() : JsonSerializer.Deserialize<Backups>(json);

            return l.AllBackups == null ? new List<SettingsBackup>() : l.AllBackups.ToList();
        }

        public static void SaveData()
        {
            Settings.LastSaved = DateTime.Now;
            string settingsFile = Path.Combine(SettingsFolder, "Settings.json");
            string accountsFile = Path.Combine(SettingsFolder, "Accounts.json");
            
            File.WriteAllText(settingsFile, Settings.Serialize());
            File.WriteAllText(accountsFile, JsonSerializer.Serialize(Accounts));
        }
    }
}
