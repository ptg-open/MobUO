// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using Foundation;

namespace ClassicUO.iOS
{
    /// <summary>
    /// Represents a single named UO server configuration.
    /// Each configuration has its own isolated UO data directory keyed by <see cref="Id"/>.
    /// </summary>
    public sealed class ServerConfiguration
    {
        public string Id            { get; set; } = Guid.NewGuid().ToString("N");
        public string Name          { get; set; } = string.Empty;
        public string ServerIP      { get; set; } = string.Empty;
        public ushort Port          { get; set; } = 2593;
        public byte   Encryption    { get; set; } = 0;
        public string FileServerURL { get; set; } = string.Empty;

        [JsonIgnore]
        public string DataPath =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "UOData", Id);

        [JsonIgnore]
        public bool HasData =>
            (File.Exists(Path.Combine(DataPath, "art.mul")) || File.Exists(Path.Combine(DataPath, "artLegacyMUL.uop")))
         && (File.Exists(Path.Combine(DataPath, "map0.mul")) || File.Exists(Path.Combine(DataPath, "map0LegacyMUL.uop")));

        private const string DefaultsKey = "MobUOConfigurations";

        // ------------------------------------------------------------------
        // Persistence
        // ------------------------------------------------------------------

        public static List<ServerConfiguration> LoadAll()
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

        public static void SaveAll(List<ServerConfiguration> configs)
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
        public static void MigrateIfNeeded()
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
