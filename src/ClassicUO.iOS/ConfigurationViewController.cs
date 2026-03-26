// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Foundation;
using UIKit;

namespace ClassicUO.iOS
{
    /// <summary>
    /// New / Edit configuration screen.
    /// Handles both creating a new server configuration and editing an existing one,
    /// including downloading UO data files and clearing them.
    /// </summary>
    internal sealed class ConfigurationViewController : UIViewController
    {
        private static readonly HashSet<string> WantedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".mul", ".idx", ".def", ".bin", ".uop", ".txt", ".enu"
        };
        private static readonly string[] WantedPrefixes = { "cliloc." };

        private readonly ServerConfiguration _config;
        private readonly bool _isNew;

        // Fields
        private UITextField?        _nameField;
        private UITextField?        _serverField;
        private UITextField?        _portField;
        private UISegmentedControl? _encryptionControl;
        private UITextField?        _urlField;
        private UISwitch?           _refreshSwitch;
        private UILabel?                  _dataStatusLabel;
        private UIButton?                 _actionButton;
        private UILabel?                  _statusLabel;
        private UIActivityIndicatorView?  _spinner;
        private CancellationTokenSource?  _cts;

        /// <summary>Called when the user taps Launch from this screen (after data is ready).</summary>
        public Action<ServerConfiguration>? LaunchAction { get; set; }

        public ConfigurationViewController(ServerConfiguration? config)
        {
            _isNew  = config == null;
            _config = config ?? new ServerConfiguration();
        }

        // ------------------------------------------------------------------
        // View lifecycle
        // ------------------------------------------------------------------

        public override void ViewDidLoad()
        {
            base.ViewDidLoad();
            Title = _isNew ? "New Configuration" : "Edit Configuration";
            View!.BackgroundColor = MobUOTheme.Background;

            // Save button in nav bar
            NavigationItem.RightBarButtonItem = new UIBarButtonItem(
                "Save", UIBarButtonItemStyle.Done, (_, _) => OnSave());
            NavigationItem.RightBarButtonItem.TintColor = MobUOTheme.Accent;

            // Scroll view
            var scroll  = new UIScrollView { TranslatesAutoresizingMaskIntoConstraints = false };
            var content = new UIView       { TranslatesAutoresizingMaskIntoConstraints = false };
            scroll.AddSubview(content);
            View.AddSubview(scroll);

            var g  = View.SafeAreaLayoutGuide;
            var cg = scroll.ContentLayoutGuide;
            var fg = scroll.FrameLayoutGuide;

            NSLayoutConstraint.ActivateConstraints(new[]
            {
                scroll.TopAnchor.ConstraintEqualTo(g.TopAnchor),
                scroll.LeadingAnchor.ConstraintEqualTo(g.LeadingAnchor),
                scroll.TrailingAnchor.ConstraintEqualTo(g.TrailingAnchor),
                scroll.BottomAnchor.ConstraintEqualTo(g.BottomAnchor),
                content.TopAnchor.ConstraintEqualTo(cg.TopAnchor),
                content.LeadingAnchor.ConstraintEqualTo(cg.LeadingAnchor),
                content.TrailingAnchor.ConstraintEqualTo(cg.TrailingAnchor),
                content.BottomAnchor.ConstraintEqualTo(cg.BottomAnchor),
                content.WidthAnchor.ConstraintEqualTo(fg.WidthAnchor),
            });

            const float m = 20f, g2 = 12f;
            UIView? lastView = null;

            // ---- Section: Configuration Name ----
            var nameHeader = MobUOTheme.MakeSectionHeader("Configuration Name");
            content.AddSubview(nameHeader);
            Pin(nameHeader, lastView ?? content, content, m, m, isFirst: true);
            lastView = nameHeader;

            _nameField = MobUOTheme.MakeTextField("My Shard", _config.Name);
            _nameField.ReturnKeyType = UIReturnKeyType.Next;
            _nameField.ShouldReturn  = tf => { _serverField!.BecomeFirstResponder(); return false; };
            content.AddSubview(_nameField);
            Pin(_nameField, lastView, content, g2, m);
            _nameField.HeightAnchor.ConstraintEqualTo(44).Active = true;
            lastView = _nameField;

            // ---- Section: UO Server ----
            var serverHeader = MobUOTheme.MakeSectionHeader("UO Server");
            content.AddSubview(serverHeader);
            Pin(serverHeader, lastView, content, 28, m);
            lastView = serverHeader;

            _serverField = MobUOTheme.MakeTextField("shard.example.com", _config.ServerIP, UIKeyboardType.Url);
            _serverField.ReturnKeyType = UIReturnKeyType.Next;
            _serverField.ShouldReturn  = tf => { _portField!.BecomeFirstResponder(); return false; };
            content.AddSubview(_serverField);
            Pin(_serverField, lastView, content, g2, m);
            _serverField.HeightAnchor.ConstraintEqualTo(44).Active = true;
            lastView = _serverField;

            // Port row
            var portRow   = new UIView { TranslatesAutoresizingMaskIntoConstraints = false };
            var portLabel = MobUOTheme.MakeLabel("Port", UIFont.SystemFontOfSize(16), MobUOTheme.TextPrimary);
            _portField = MobUOTheme.MakeTextField("2593", _config.Port.ToString(), UIKeyboardType.NumberPad);
            _portField.ReturnKeyType = UIReturnKeyType.Next;
            _portField.ShouldReturn  = tf => { tf.ResignFirstResponder(); return false; };
            portRow.AddSubview(portLabel);
            portRow.AddSubview(_portField);
            content.AddSubview(portRow);
            Pin(portRow, lastView, content, g2, m);
            portRow.HeightAnchor.ConstraintEqualTo(44).Active = true;
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                portLabel.LeadingAnchor.ConstraintEqualTo(portRow.LeadingAnchor),
                portLabel.CenterYAnchor.ConstraintEqualTo(portRow.CenterYAnchor),
                _portField.LeadingAnchor.ConstraintEqualTo(portLabel.TrailingAnchor, 12),
                _portField.TrailingAnchor.ConstraintEqualTo(portRow.TrailingAnchor),
                _portField.CenterYAnchor.ConstraintEqualTo(portRow.CenterYAnchor),
                _portField.HeightAnchor.ConstraintEqualTo(44),
                _portField.WidthAnchor.ConstraintEqualTo(100),
            });
            lastView = portRow;

            // Encryption row
            var encRow   = new UIView { TranslatesAutoresizingMaskIntoConstraints = false };
            var encLabel = MobUOTheme.MakeLabel("Encryption", UIFont.SystemFontOfSize(16), MobUOTheme.TextPrimary);
            _encryptionControl = new UISegmentedControl(new[] { "None", "Auto" })
            {
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            _encryptionControl.SelectedSegment          = _config.Encryption == 0 ? 0 : 1;
            _encryptionControl.TintColor                = MobUOTheme.Accent;
            _encryptionControl.SelectedSegmentTintColor = MobUOTheme.Accent;
            _encryptionControl.SetTitleTextAttributes(
                new UIStringAttributes { ForegroundColor = MobUOTheme.Background }, UIControlState.Selected);
            _encryptionControl.SetTitleTextAttributes(
                new UIStringAttributes { ForegroundColor = MobUOTheme.Accent }, UIControlState.Normal);
            encRow.AddSubview(encLabel);
            encRow.AddSubview(_encryptionControl);
            content.AddSubview(encRow);
            Pin(encRow, lastView, content, g2, m);
            encRow.HeightAnchor.ConstraintEqualTo(44).Active = true;
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                encLabel.LeadingAnchor.ConstraintEqualTo(encRow.LeadingAnchor),
                encLabel.CenterYAnchor.ConstraintEqualTo(encRow.CenterYAnchor),
                _encryptionControl.TrailingAnchor.ConstraintEqualTo(encRow.TrailingAnchor),
                _encryptionControl.CenterYAnchor.ConstraintEqualTo(encRow.CenterYAnchor),
            });
            lastView = encRow;

            // ---- Section: UO Data Files ----
            var dataHeader = MobUOTheme.MakeSectionHeader("UO Data Files");
            content.AddSubview(dataHeader);
            Pin(dataHeader, lastView, content, 28, m);
            lastView = dataHeader;

            bool hasData = _config.HasData;
            _dataStatusLabel = MobUOTheme.MakeLabel(
                hasData ? "UO data: ready" : "No UO data yet.\nEnter the HTTP base URL of your file server.",
                UIFont.SystemFontOfSize(14),
                hasData ? MobUOTheme.Accent : MobUOTheme.TextSecondary,
                UITextAlignment.Center);
            content.AddSubview(_dataStatusLabel);
            Pin(_dataStatusLabel, lastView, content, g2, m);
            lastView = _dataStatusLabel;

            _urlField = MobUOTheme.MakeTextField("http://yourserver.com/uo/", _config.FileServerURL, UIKeyboardType.Url);
            _urlField.ReturnKeyType = UIReturnKeyType.Go;
            _urlField.ShouldReturn  = tf => { OnActionTapped(); return true; };
            content.AddSubview(_urlField);
            Pin(_urlField, lastView, content, g2, m);
            _urlField.HeightAnchor.ConstraintEqualTo(44).Active = true;
            lastView = _urlField;

            // Refresh switch row
            var refreshRow   = new UIView { TranslatesAutoresizingMaskIntoConstraints = false };
            var refreshLabel = MobUOTheme.MakeLabel("Refresh data", UIFont.SystemFontOfSize(16), MobUOTheme.TextPrimary);
            _refreshSwitch = new UISwitch
            {
                On = false,
                OnTintColor = MobUOTheme.Accent,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            _refreshSwitch.ValueChanged += (_, _) => UpdateActionButton();
            refreshRow.AddSubview(refreshLabel);
            refreshRow.AddSubview(_refreshSwitch);
            content.AddSubview(refreshRow);
            Pin(refreshRow, lastView, content, g2, m);
            refreshRow.HeightAnchor.ConstraintEqualTo(44).Active = true;
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                refreshLabel.LeadingAnchor.ConstraintEqualTo(refreshRow.LeadingAnchor),
                refreshLabel.CenterYAnchor.ConstraintEqualTo(refreshRow.CenterYAnchor),
                _refreshSwitch.TrailingAnchor.ConstraintEqualTo(refreshRow.TrailingAnchor),
                _refreshSwitch.CenterYAnchor.ConstraintEqualTo(refreshRow.CenterYAnchor),
            });
            lastView = refreshRow;

            _statusLabel = MobUOTheme.MakeLabel(string.Empty, UIFont.SystemFontOfSize(13),
                MobUOTheme.TextSecondary, UITextAlignment.Center);
            content.AddSubview(_statusLabel);
            Pin(_statusLabel, lastView, content, g2, m);
            lastView = _statusLabel;

            _spinner = new UIActivityIndicatorView(UIActivityIndicatorViewStyle.Medium)
            {
                Color  = MobUOTheme.Accent,
                Hidden = true,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            content.AddSubview(_spinner);
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                _spinner.TopAnchor.ConstraintEqualTo(_statusLabel.BottomAnchor, 8),
                _spinner.CenterXAnchor.ConstraintEqualTo(content.CenterXAnchor),
            });
            lastView = _spinner;

            _actionButton = MobUOTheme.MakePrimaryButton("Download");
            _actionButton.TouchUpInside += (_, _) => OnActionTapped();
            _actionButton.HeightAnchor.ConstraintEqualTo(48).Active = true;
            content.AddSubview(_actionButton);
            Pin(_actionButton, lastView, content, 16, m);
            lastView = _actionButton;
            UpdateActionButton();

            // ---- Danger Zone (edit mode, data present) ----
            if (!_isNew && hasData)
            {
                lastView = AddDangerZone(content, lastView, m);
            }

            // Bottom anchor
            lastView!.BottomAnchor.ConstraintEqualTo(content.BottomAnchor, -32).Active = true;

            // Keyboard avoidance
            NSNotificationCenter.DefaultCenter.AddObserver(UIKeyboard.WillShowNotification, n =>
            {
                var kbFrame = UIKeyboard.FrameEndFromNotification(n);
                scroll.ContentInset            = new UIEdgeInsets(0, 0, kbFrame.Height, 0);
                scroll.ScrollIndicatorInsets   = scroll.ContentInset;
            });
            NSNotificationCenter.DefaultCenter.AddObserver(UIKeyboard.WillHideNotification, _ =>
            {
                scroll.ContentInset          = UIEdgeInsets.Zero;
                scroll.ScrollIndicatorInsets = UIEdgeInsets.Zero;
            });

            var tap = new UITapGestureRecognizer(() => View.EndEditing(true))
            {
                CancelsTouchesInView = false,
            };
            View.AddGestureRecognizer(tap);
        }

        private UIView AddDangerZone(UIView content, UIView above, float m)
        {
            var separator = new UIView
            {
                BackgroundColor = MobUOTheme.TextSecondary,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            content.AddSubview(separator);
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                separator.TopAnchor.ConstraintEqualTo(above.BottomAnchor, 28),
                separator.LeadingAnchor.ConstraintEqualTo(content.LeadingAnchor, m),
                separator.TrailingAnchor.ConstraintEqualTo(content.TrailingAnchor, -m),
                separator.HeightAnchor.ConstraintEqualTo(1),
            });

            var dangerHeader = MobUOTheme.MakeSectionHeader("Danger Zone");
            dangerHeader.TextColor = MobUOTheme.Danger;
            content.AddSubview(dangerHeader);
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                dangerHeader.TopAnchor.ConstraintEqualTo(separator.BottomAnchor, 16),
                dangerHeader.LeadingAnchor.ConstraintEqualTo(content.LeadingAnchor, m),
                dangerHeader.TrailingAnchor.ConstraintEqualTo(content.TrailingAnchor, -m),
            });

            var clearBtn = MobUOTheme.MakeDangerButton("Clear UO Data");
            clearBtn.HeightAnchor.ConstraintEqualTo(48).Active = true;
            clearBtn.TouchUpInside += (_, _) => OnClearData();
            content.AddSubview(clearBtn);
            NSLayoutConstraint.ActivateConstraints(new[]
            {
                clearBtn.TopAnchor.ConstraintEqualTo(dangerHeader.BottomAnchor, 12),
                clearBtn.LeadingAnchor.ConstraintEqualTo(content.LeadingAnchor, m),
                clearBtn.TrailingAnchor.ConstraintEqualTo(content.TrailingAnchor, -m),
            });

            return clearBtn;
        }

        // ------------------------------------------------------------------
        // Save
        // ------------------------------------------------------------------

        private void OnSave()
        {
            View?.EndEditing(true);

            string name = _nameField?.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(name))
            {
                ShowAlert("Validation", "Please enter a configuration name.");
                return;
            }

            string server = _serverField?.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(server))
            {
                ShowAlert("Validation", "Please enter a server address.");
                return;
            }

            if (!ushort.TryParse(_portField?.Text?.Trim(), out ushort port) || port == 0)
            {
                ShowAlert("Validation", "Please enter a valid port number (1–65535).");
                return;
            }

            _config.Name          = name;
            _config.ServerIP      = server;
            _config.Port          = port;
            _config.Encryption    = (_encryptionControl?.SelectedSegment ?? 0) == 0 ? (byte)0 : (byte)5;
            _config.FileServerURL = _urlField?.Text?.Trim() ?? string.Empty;

            var configs = ServerConfiguration.LoadAll();
            int idx = configs.FindIndex(c => c.Id == _config.Id);
            if (idx >= 0)
                configs[idx] = _config;
            else
                configs.Add(_config);
            ServerConfiguration.SaveAll(configs);

            NavigationController?.PopViewController(true);
        }

        // ------------------------------------------------------------------
        // Download
        // ------------------------------------------------------------------

        private void UpdateActionButton()
        {
            bool needsDownload = !_config.HasData || (_refreshSwitch?.On ?? false);
            _actionButton?.SetTitle(needsDownload ? "Download" : "Continue", UIControlState.Normal);
        }

        private void SetDownloadInProgress(bool inProgress)
        {
            _actionButton!.Enabled = !inProgress;
            if (inProgress)
            {
                _spinner!.Hidden = false;
                _spinner.StartAnimating();
                _actionButton.SetTitle("Downloading…", UIControlState.Normal);
            }
            else
            {
                _spinner!.StopAnimating();
                _spinner.Hidden = true;
                UpdateActionButton();
            }
        }

        private void OnActionTapped()
        {
            if (_cts != null) return;

            bool needsDownload = !_config.HasData || (_refreshSwitch?.On ?? false);

            if (!needsDownload)
            {
                SaveAndLaunch();
                return;
            }

            string url = _urlField?.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out _))
            {
                SetStatus("Please enter a valid HTTP URL.");
                return;
            }

            if (!url.EndsWith("/", StringComparison.Ordinal))
                url += "/";

            // Save URL immediately
            _config.FileServerURL = url;

            View?.EndEditing(true);
            SetDownloadInProgress(true);
            _cts = new CancellationTokenSource();
            _ = Task.Run(() => DownloadAsync(url, _cts.Token));
        }

        private async Task DownloadAsync(string baseUrl, CancellationToken ct)
        {
            try
            {
                Directory.CreateDirectory(_config.DataPath);
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };

                SetStatus("Fetching file list…");
                var files = await FetchFileListAsync(http, baseUrl, ct);

                if (files.Count == 0)
                {
                    SetStatus("No matching files found on server.\nCheck the URL and try again.");
                    _cts = null;
                    InvokeOnMainThread(() => SetDownloadInProgress(false));
                    return;
                }

                int total = files.Count;
                int done  = 0;

                for (int i = 0; i < total; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    string file = files[i];
                    string dest = Path.Combine(_config.DataPath, file);

                    if (File.Exists(dest) && new FileInfo(dest).Length > 0 && !IsCorruptUop(dest))
                    {
                        done++;
                        SetStatus($"({done}/{total}) Skipping {file} (exists)");
                        continue;
                    }

                    SetStatus($"({i + 1}/{total}) {file}…");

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
                        fs.Dispose();       // close before delete
                        File.Delete(dest);  // remove the partial file
                        throw;
                    }
                    done++;
                }

                SetStatus($"Done — {done} file(s) downloaded.");
                InvokeOnMainThread(SaveAndLaunch);
            }
            catch (OperationCanceledException)
            {
                _cts = null;
                SetStatus("Download cancelled.");
                InvokeOnMainThread(() => SetDownloadInProgress(false));
            }
            catch (Exception ex)
            {
                _cts = null;
                SetStatus($"Error: {ex.Message}");
                InvokeOnMainThread(() => SetDownloadInProgress(false));
            }
        }

        // Returns true if the file is a UOP whose first 4 bytes do NOT match the UOP magic,
        // indicating a partial or corrupt download that should be re-fetched.
        private static bool IsCorruptUop(string path)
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

        private static async Task<List<string>> FetchFileListAsync(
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

        // ------------------------------------------------------------------
        // Clear UO Data
        // ------------------------------------------------------------------

        private void OnClearData()
        {
            var alert = UIAlertController.Create(
                "Clear UO Data",
                "This will delete all UO data files for this configuration. You will need to re-download them before launching.",
                UIAlertControllerStyle.Alert);

            alert.AddAction(UIAlertAction.Create("Cancel", UIAlertActionStyle.Cancel, null));
            alert.AddAction(UIAlertAction.Create("Clear", UIAlertActionStyle.Destructive, _ =>
            {
                try
                {
                    if (Directory.Exists(_config.DataPath))
                        Directory.Delete(_config.DataPath, recursive: true);
                    _dataStatusLabel!.Text      = "UO data cleared.";
                    _dataStatusLabel.TextColor   = MobUOTheme.TextSecondary;
                    UpdateActionButton();
                }
                catch (Exception ex)
                {
                    ShowAlert("Error", ex.Message);
                }
            }));

            PresentViewController(alert, animated: true, completionHandler: null);
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private void SaveAndLaunch()
        {
            // Persist config before launching
            _config.Name          = _nameField?.Text?.Trim() ?? _config.Name;
            _config.ServerIP      = _serverField?.Text?.Trim() ?? _config.ServerIP;
            if (ushort.TryParse(_portField?.Text?.Trim(), out ushort p) && p > 0)
                _config.Port = p;
            _config.Encryption    = (_encryptionControl?.SelectedSegment ?? 0) == 0 ? (byte)0 : (byte)5;
            _config.FileServerURL = _urlField?.Text?.Trim() ?? _config.FileServerURL;

            var configs = ServerConfiguration.LoadAll();
            int idx = configs.FindIndex(c => c.Id == _config.Id);
            if (idx >= 0) configs[idx] = _config; else configs.Add(_config);
            ServerConfiguration.SaveAll(configs);

            LaunchAction?.Invoke(_config);
        }

        private void SetStatus(string msg) =>
            InvokeOnMainThread(() => _statusLabel!.Text = msg);

        private void ShowAlert(string title, string message)
        {
            var alert = UIAlertController.Create(title, message, UIAlertControllerStyle.Alert);
            alert.AddAction(UIAlertAction.Create("OK", UIAlertActionStyle.Default, null));
            PresentViewController(alert, animated: true, completionHandler: null);
        }

        /// <summary>
        /// Pins <paramref name="view"/> below <paramref name="above"/> with top gap,
        /// anchoring leading and trailing to <paramref name="container"/>.
        /// </summary>
        private static void Pin(UIView view, UIView above, UIView container,
            float topGap, float margin, bool isFirst = false)
        {
            var topConstraint = isFirst
                ? view.TopAnchor.ConstraintEqualTo(container.TopAnchor, topGap)
                : view.TopAnchor.ConstraintEqualTo(above.BottomAnchor, topGap);

            NSLayoutConstraint.ActivateConstraints(new[]
            {
                topConstraint,
                view.LeadingAnchor.ConstraintEqualTo(container.LeadingAnchor, margin),
                view.TrailingAnchor.ConstraintEqualTo(container.TrailingAnchor, -margin),
            });
        }
    }
}
