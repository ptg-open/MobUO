// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ClassicUO.Mobile
{
    /// <summary>
    /// Platform-agnostic UO data file downloader.
    /// Downloads files from an HTTP directory listing into a local destination folder.
    /// </summary>
    public static class DataDownloader
    {
        public static readonly HashSet<string> WantedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".mul", ".idx", ".def", ".bin", ".uop", ".txt", ".enu"
        };

        public static readonly string[] WantedPrefixes = { "cliloc." };

        /// <summary>
        /// Downloads UO data files from <paramref name="baseUrl"/> into <paramref name="destDir"/>.
        /// Skips files that already exist and are not corrupt.
        /// </summary>
        /// <param name="reportStatus">Optional progress callback, called from a background thread.</param>
        /// <exception cref="OperationCanceledException">If <paramref name="ct"/> is cancelled.</exception>
        /// <exception cref="Exception">On HTTP or I/O error, or if no matching files are found.</exception>
        public static async Task DownloadAsync(
            string baseUrl, string destDir,
            Action<string>? reportStatus,
            CancellationToken ct)
        {
            Directory.CreateDirectory(destDir);
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };

            reportStatus?.Invoke("Fetching file list\u2026");
            var files = await FetchFileListAsync(http, baseUrl, ct);

            if (files.Count == 0)
                throw new Exception("No matching files found on server.\nCheck the URL and try again.");

            int total = files.Count;
            int done  = 0;

            for (int i = 0; i < total; i++)
            {
                ct.ThrowIfCancellationRequested();
                string file = files[i];
                string dest = Path.Combine(destDir, file);

                if (File.Exists(dest) && new FileInfo(dest).Length > 0 && !IsCorruptUop(dest))
                {
                    done++;
                    reportStatus?.Invoke($"({done}/{total}) Skipping {file} (exists)");
                    continue;
                }

                reportStatus?.Invoke($"({i + 1}/{total}) {file}\u2026");

                using var resp = await http.GetAsync(
                    baseUrl + file, HttpCompletionOption.ResponseHeadersRead, ct);
                resp.EnsureSuccessStatusCode();

                using var fs = File.Create(dest);
                try
                {
                    await resp.Content.CopyToAsync(fs, ct);
                }
                catch
                {
                    fs.Dispose();
                    File.Delete(dest);
                    throw;
                }
                done++;
            }
        }

        /// <summary>
        /// Fetches the HTML directory listing at <paramref name="baseUrl"/> and returns
        /// the names of files whose extensions or prefixes match the wanted sets.
        /// </summary>
        public static async Task<List<string>> FetchFileListAsync(
            HttpClient http, string baseUrl, CancellationToken ct)
        {
            string html = await http.GetStringAsync(baseUrl, ct);
            var results = new List<string>();

            foreach (Match m in Regex.Matches(html, """href=["']([^"'?#/][^"'?#]*)["']""",
                                               RegexOptions.IgnoreCase))
            {
                string name = Uri.UnescapeDataString(m.Groups[1].Value).Trim();

                if (name.IndexOfAny(new[] { '/', '\\' }) >= 0)
                    continue;

                bool wanted = string.Equals(name, "client.exe", StringComparison.OrdinalIgnoreCase)
                           || WantedExtensions.Contains(Path.GetExtension(name))
                           || Array.Exists(WantedPrefixes, p =>
                               name.StartsWith(p, StringComparison.OrdinalIgnoreCase));

                if (wanted && !results.Exists(f => string.Equals(f, name, StringComparison.OrdinalIgnoreCase)))
                    results.Add(name);
            }

            return results;
        }

        /// <summary>
        /// Returns true if the file is a UOP whose first 4 bytes do not match the UOP magic,
        /// indicating a partial or corrupt download that should be re-fetched.
        /// </summary>
        public static bool IsCorruptUop(string path)
        {
            if (!path.EndsWith(".uop", StringComparison.OrdinalIgnoreCase))
                return false;
            try
            {
                using var f = File.OpenRead(path);
                var buf = new byte[4];
                return f.Read(buf, 0, 4) < 4
                    || BitConverter.ToUInt32(buf, 0) != 0x0050594D; // UOP magic "MYP\0"
            }
            catch { return true; }
        }
    }
}
