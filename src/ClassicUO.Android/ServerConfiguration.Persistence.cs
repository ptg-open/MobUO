// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.Text.Json;
using Android.Content;
using ClassicUO.Mobile;

namespace ClassicUO.Android
{
    /// <summary>
    /// Android-specific persistence for <see cref="ServerConfiguration"/> via
    /// <see cref="ISharedPreferences"/>.
    /// Call <see cref="Register"/> once at application startup (e.g. in
    /// <c>LauncherActivity.OnCreate</c>) to wire up the platform implementations.
    /// </summary>
    internal static class ServerConfigurationPersistence
    {
        private const string PrefsName = "MobUOConfigurations";
        private const string PrefsKey  = "configurations_json";

        private static ISharedPreferences? _prefs;

        public static void Register(Context context)
        {
            _prefs = context.GetSharedPreferences(PrefsName, FileCreationMode.Private);
            ServerConfiguration.PlatformLoadAll         = LoadAll;
            ServerConfiguration.PlatformSaveAll         = SaveAll;
            ServerConfiguration.PlatformMigrateIfNeeded = null; // Android starts fresh — no migration needed
        }

        private static List<ServerConfiguration> LoadAll()
        {
            string? json = _prefs?.GetString(PrefsKey, null);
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
            _prefs?.Edit()!
                   .PutString(PrefsKey, json)!
                   .Apply();
        }
    }
}
