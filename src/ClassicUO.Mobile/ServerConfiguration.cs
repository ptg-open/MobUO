// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json.Serialization;

namespace ClassicUO.Mobile
{
    /// <summary>
    /// Represents a single named UO server configuration.
    /// Each configuration has its own isolated UO data directory keyed by <see cref="Id"/>.
    ///
    /// Persistence is platform-specific: each platform sets <see cref="PlatformLoadAll"/>,
    /// <see cref="PlatformSaveAll"/>, and optionally <see cref="PlatformMigrateIfNeeded"/>
    /// at application startup before calling <see cref="LoadAll"/> or <see cref="SaveAll"/>.
    /// </summary>
    public sealed class ServerConfiguration
    {
        public string Id            { get; set; } = Guid.NewGuid().ToString("N");
        public string Name          { get; set; } = string.Empty;
        public string ServerIP      { get; set; } = string.Empty;
        public ushort Port          { get; set; } = 2593;
        public byte   Encryption    { get; set; } = 0;
        public string FileServerURL { get; set; } = string.Empty;
        public bool   WriteLogToFile { get; set; } = false;

        [JsonIgnore]
        public string DataPath =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "UOData", Id);

        [JsonIgnore]
        public bool HasData =>
            (File.Exists(Path.Combine(DataPath, "art.mul")) || File.Exists(Path.Combine(DataPath, "artLegacyMUL.uop")))
         && (File.Exists(Path.Combine(DataPath, "map0.mul")) || File.Exists(Path.Combine(DataPath, "map0LegacyMUL.uop")));

        // ------------------------------------------------------------------
        // Platform persistence hooks — set by each platform at startup
        // ------------------------------------------------------------------

        public static Func<List<ServerConfiguration>>?        PlatformLoadAll        { get; set; }
        public static Action<List<ServerConfiguration>>?      PlatformSaveAll        { get; set; }
        public static Action?                                  PlatformMigrateIfNeeded { get; set; }

        // ------------------------------------------------------------------
        // Persistence API — delegates to the registered platform implementation
        // ------------------------------------------------------------------

        public static List<ServerConfiguration> LoadAll() =>
            PlatformLoadAll?.Invoke() ?? new List<ServerConfiguration>();

        public static void SaveAll(List<ServerConfiguration> configs) =>
            PlatformSaveAll?.Invoke(configs);

        public static void MigrateIfNeeded() =>
            PlatformMigrateIfNeeded?.Invoke();
    }
}
