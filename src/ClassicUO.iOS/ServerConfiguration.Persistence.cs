// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using ClassicUO.Mobile;
using Foundation;

namespace ClassicUO.iOS
{
    /// <summary>
    /// iOS-specific persistence for <see cref="ServerConfiguration"/> via NSUserDefaults.
    /// Call <see cref="Register"/> once at application startup to wire up the platform
    /// implementations for <see cref="ServerConfiguration.LoadAll"/>,
    /// <see cref="ServerConfiguration.SaveAll"/>, and <see cref="ServerConfiguration.MigrateIfNeeded"/>.
    /// </summary>
    internal static class ServerConfigurationPersistence
    {
        private const string DefaultsKey = "MobUOConfigurations";

        public static void Register()
        {
            ServerConfiguration.PlatformLoadAll         = LoadAll;
            ServerConfiguration.PlatformSaveAll         = SaveAll;
            ServerConfiguration.PlatformMigrateIfNeeded = MigrateIfNeeded;
        }

        // ------------------------------------------------------------------
        // Persistence
        // ------------------------------------------------------------------

        private static List<ServerConfiguration> LoadAll()
        {
            string? json = NSUserDefaults.StandardUserDefaults.StringForKey(DefaultsKey);
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    var list = JsonSerializer.Deserialize<List<ServerConfiguration>>(json);
                    if (list != null) return list;
                }
                catch { /* corrupted — start fresh */ }
            }
            return new List<ServerConfiguration>();
        }

        private static void SaveAll(List<ServerConfiguration> configs)
        {
            string json = JsonSerializer.Serialize(configs);
            NSUserDefaults.StandardUserDefaults.SetString(json, DefaultsKey);
            NSUserDefaults.StandardUserDefaults.Synchronize();
        }

        // ------------------------------------------------------------------
        // Migration from pre-multi-config format
        // ------------------------------------------------------------------

        /// <summary>
        /// On first launch after update: if the new key is absent but old single-config
        /// keys exist, migrate them into a single <see cref="ServerConfiguration"/> and
        /// move <c>Documents/UOData/</c> → <c>Documents/UOData/&lt;id&gt;/</c>.
        /// </summary>
        private static void MigrateIfNeeded()
        {
            var defaults = NSUserDefaults.StandardUserDefaults;

            // Already migrated?
            if (!string.IsNullOrEmpty(defaults.StringForKey(DefaultsKey)))
                return;

            string? savedIP   = defaults.StringForKey("UOServerIP");
            string? savedPath = defaults.StringForKey("UODataDirectory");

            // Nothing to migrate
            if (string.IsNullOrEmpty(savedIP) && string.IsNullOrEmpty(savedPath))
                return;

            var config = new ServerConfiguration
            {
                Name          = "My Server",
                ServerIP      = savedIP ?? string.Empty,
                FileServerURL = defaults.StringForKey("UOFileServerURL") ?? string.Empty,
            };

            string? savedPort = defaults.StringForKey("UOServerPort");
            if (ushort.TryParse(savedPort, out ushort port) && port > 0)
                config.Port = port;

            nint savedEnc = defaults.IntForKey("UOEncryption");
            config.Encryption = (byte)savedEnc;

            // Move Documents/UOData/ → Documents/UOData/<id>/
            string docsDir    = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string oldRoot    = Path.Combine(docsDir, "UOData");
            string newDataDir = config.DataPath; // Documents/UOData/<id>/

            if (Directory.Exists(oldRoot) && !string.IsNullOrEmpty(savedPath)
                && string.Equals(Path.GetFullPath(savedPath), Path.GetFullPath(oldRoot),
                                 StringComparison.OrdinalIgnoreCase))
            {
                // Move old flat UOData folder into the UUID subfolder
                string tmp = oldRoot + "_migrating";
                Directory.Move(oldRoot, tmp);
                Directory.CreateDirectory(oldRoot); // recreate parent
                Directory.Move(tmp, newDataDir);
            }

            SaveAll(new List<ServerConfiguration> { config });
        }
    }
}
