// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;
using Android.Widget;
using ClassicUO.Mobile;

namespace ClassicUO.Android
{
    /// <summary>
    /// New / Edit configuration screen.
    /// Handles both creating a new server configuration and editing an existing one,
    /// including downloading UO data files and clearing them.
    /// </summary>
    [Activity(Label = "Configuration", Name = "eu.classicuo.android.ConfigurationActivity",
              WindowSoftInputMode = global::Android.Views.SoftInput.AdjustResize)]
    public class ConfigurationActivity : Activity
    {
        public const string ExtraConfigId = "eu.classicuo.android.CONFIG_ID";

        private ServerConfiguration _config = null!;
        private bool                _isNew;

        private EditText?   _nameField;
        private EditText?   _serverField;
        private EditText?   _portField;
        private Spinner?    _encryptionSpinner;
        private EditText?   _urlField;
        private Switch?     _refreshSwitch;
        private Switch?     _logSwitch;
        private TextView?   _dataStatusLabel;
        private Button?     _actionButton;
        private TextView?   _statusLabel;
        private ProgressBar? _spinner;

        private CancellationTokenSource? _cts;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);
            Window!.DecorView.SetBackgroundColor(MobUOTheme.Background);

            string? configId = Intent?.GetStringExtra(ExtraConfigId);
            if (configId != null)
            {
                var configs = ServerConfiguration.LoadAll();
                var found   = configs.Find(c => c.Id == configId);
                _config = found ?? new ServerConfiguration();
                _isNew  = found == null;
            }
            else
            {
                _config = new ServerConfiguration();
                _isNew  = true;
            }

            Title = _isNew ? "New Configuration" : "Edit Configuration";

            BuildLayout();
        }

        protected override void OnDestroy()
        {
            _cts?.Cancel();
            _cts?.Dispose();
            base.OnDestroy();
        }

        // ------------------------------------------------------------------
        // Layout
        // ------------------------------------------------------------------

        private void BuildLayout()
        {
            var scroll  = new ScrollView(this);
            var content = new LinearLayout(this) { Orientation = Orientation.Vertical };
            int m = MobUOTheme.DpToPx(this, 16);
            content.SetPadding(m, m, m, m);
            scroll.SetBackgroundColor(MobUOTheme.Background);

            // ---- Configuration Name ----
            content.AddView(MobUOTheme.MakeSectionHeader(this, "Configuration Name"));
            _nameField = MobUOTheme.MakeEditText(this, "My Shard", _config.Name);
            content.AddView(_nameField, MatchWidth(m));

            // ---- UO Server ----
            content.AddView(MobUOTheme.MakeSectionHeader(this, "UO Server"), TopMargin(m));
            _serverField = MobUOTheme.MakeEditText(this, "shard.example.com", _config.ServerIP);
            content.AddView(_serverField, MatchWidth(m));

            var portRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            var portLabel = MobUOTheme.MakeLabel(this, "Port");
            portLabel.SetMinimumWidth(MobUOTheme.DpToPx(this, 80));
            _portField = MobUOTheme.MakeEditText(this, "2593", _config.Port.ToString());
            _portField.InputType = global::Android.Text.InputTypes.ClassNumber;
            portRow.AddView(portLabel);
            portRow.AddView(_portField, new LinearLayout.LayoutParams(0,
                ViewGroup.LayoutParams.WrapContent, 1f));
            content.AddView(portRow, MatchWidth(MobUOTheme.DpToPx(this, 8)));

            var encRow   = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            var encLabel = MobUOTheme.MakeLabel(this, "Encryption");
            encLabel.SetMinimumWidth(MobUOTheme.DpToPx(this, 120));
            _encryptionSpinner = new Spinner(this);
            var encAdapter = ArrayAdapter.CreateFromResource(this,
                global::Android.Resource.Array.EmailAddressTypes,
                global::Android.Resource.Layout.SimpleSpinnerItem)!;
            // Use a simple string adapter for None/Auto
            var encOptions = new ArrayAdapter<string>(this,
                global::Android.Resource.Layout.SimpleSpinnerItem,
                new[] { "None", "Auto" });
            encOptions.SetDropDownViewResource(
                global::Android.Resource.Layout.SimpleSpinnerDropDownItem);
            _encryptionSpinner.Adapter = encOptions;
            _encryptionSpinner.SetSelection(_config.Encryption == 0 ? 0 : 1);
            encRow.AddView(encLabel);
            encRow.AddView(_encryptionSpinner, new LinearLayout.LayoutParams(0,
                ViewGroup.LayoutParams.WrapContent, 1f));
            content.AddView(encRow, MatchWidth(MobUOTheme.DpToPx(this, 8)));

            // ---- UO Data Files ----
            content.AddView(MobUOTheme.MakeSectionHeader(this, "UO Data Files"), TopMargin(m));

            bool hasData = _config.HasData;
            _dataStatusLabel = MobUOTheme.MakeLabel(this,
                hasData ? "UO data: ready"
                        : "No UO data yet.\nEnter the HTTP base URL of your file server.");
            _dataStatusLabel.SetTextColor(hasData ? MobUOTheme.Accent : MobUOTheme.TextSecondary);
            _dataStatusLabel.TextAlignment = TextAlignment.Center;
            content.AddView(_dataStatusLabel, MatchWidth(MobUOTheme.DpToPx(this, 8)));

            _urlField = MobUOTheme.MakeEditText(this, "http://yourserver.com/uo/", _config.FileServerURL);
            _urlField.InputType = global::Android.Text.InputTypes.TextVariationUri;
            content.AddView(_urlField, MatchWidth(MobUOTheme.DpToPx(this, 8)));

            var refreshRow  = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            var refreshLabel = MobUOTheme.MakeLabel(this, "Refresh data");
            _refreshSwitch  = new Switch(this);
            _refreshSwitch.Checked = false;
            _refreshSwitch.CheckedChange += (_, _) => UpdateActionButton();
            refreshRow.AddView(refreshLabel, new LinearLayout.LayoutParams(0,
                ViewGroup.LayoutParams.WrapContent, 1f));
            refreshRow.AddView(_refreshSwitch);
            content.AddView(refreshRow, MatchWidth(MobUOTheme.DpToPx(this, 8)));

            _statusLabel = MobUOTheme.MakeLabel(this, string.Empty);
            _statusLabel.SetTextColor(MobUOTheme.TextSecondary);
            _statusLabel.TextAlignment = TextAlignment.Center;
            _statusLabel.TextSize = 13f;
            content.AddView(_statusLabel, MatchWidth(MobUOTheme.DpToPx(this, 4)));

            _spinner = new ProgressBar(this) { Visibility = ViewStates.Gone };
            content.AddView(_spinner, CenteredWrap(MobUOTheme.DpToPx(this, 4)));

            _actionButton = MobUOTheme.MakePrimaryButton(this, "Download");
            _actionButton.Click += (_, _) => OnActionTapped();
            content.AddView(_actionButton, MatchWidth(MobUOTheme.DpToPx(this, 16)));
            UpdateActionButton();

            // ---- Diagnostics ----
            content.AddView(MobUOTheme.MakeSectionHeader(this, "Diagnostics"), TopMargin(m));
            var logRow   = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            var logLabel = MobUOTheme.MakeLabel(this, "Write log to file");
            _logSwitch   = new Switch(this);
            _logSwitch.Checked = _config.WriteLogToFile;
            logRow.AddView(logLabel, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));
            logRow.AddView(_logSwitch);
            content.AddView(logRow, MatchWidth(MobUOTheme.DpToPx(this, 8)));
            var logHint = MobUOTheme.MakeLabel(this, "Saves output to mobuo.log in app external storage.");
            logHint.SetTextColor(MobUOTheme.TextSecondary);
            logHint.TextSize = 12f;
            content.AddView(logHint, MatchWidth(MobUOTheme.DpToPx(this, 2)));

            // ---- Danger Zone (edit, data present) ----
            if (!_isNew && hasData)
                AddDangerZone(content, m);

            // ---- Save button ----
            var saveBtn = MobUOTheme.MakePrimaryButton(this, "Save");
            saveBtn.Click += (_, _) => OnSave();
            content.AddView(saveBtn, MatchWidth(MobUOTheme.DpToPx(this, 16)));

            scroll.AddView(content);
            SetContentView(scroll);
        }

        private void AddDangerZone(LinearLayout parent, int m)
        {
            var sep = new View(this);
            sep.SetBackgroundColor(MobUOTheme.TextSecondary);
            var sepLp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MatchParent,
                MobUOTheme.DpToPx(this, 1));
            sepLp.SetMargins(0, MobUOTheme.DpToPx(this, 24), 0, 0);
            parent.AddView(sep, sepLp);

            var header = MobUOTheme.MakeSectionHeader(this, "Danger Zone");
            header.SetTextColor(MobUOTheme.Danger);
            parent.AddView(header, TopMargin(MobUOTheme.DpToPx(this, 12)));

            var clearBtn = MobUOTheme.MakeDangerButton(this, "Clear UO Data");
            clearBtn.Click += (_, _) => OnClearData();
            parent.AddView(clearBtn, MatchWidth(MobUOTheme.DpToPx(this, 12)));
        }

        // ------------------------------------------------------------------
        // Save
        // ------------------------------------------------------------------

        private void OnSave()
        {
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
                ShowAlert("Validation", "Please enter a valid port number (1\u201365535).");
                return;
            }

            _config.Name          = name;
            _config.ServerIP      = server;
            _config.Port          = port;
            _config.Encryption    = (_encryptionSpinner?.SelectedItemPosition ?? 0) == 0 ? (byte)0 : (byte)5;
            _config.FileServerURL = _urlField?.Text?.Trim() ?? string.Empty;
            _config.WriteLogToFile = _logSwitch?.Checked ?? false;

            PersistConfig();
            Finish();
        }

        // ------------------------------------------------------------------
        // Download
        // ------------------------------------------------------------------

        private void UpdateActionButton()
        {
            bool needsDownload = !_config.HasData || (_refreshSwitch?.Checked ?? false);
            _actionButton?.SetText(needsDownload ? "Download" : "Continue", TextView.BufferType.Normal);
        }

        private void SetDownloadInProgress(bool inProgress)
        {
            _actionButton!.Enabled     = !inProgress;
            _spinner!.Visibility       = inProgress ? ViewStates.Visible : ViewStates.Gone;
            if (inProgress)
                _actionButton.SetText("Downloading\u2026", TextView.BufferType.Normal);
            else
                UpdateActionButton();
        }

        private void OnActionTapped()
        {
            if (_cts != null) return;

            bool needsDownload = !_config.HasData || (_refreshSwitch?.Checked ?? false);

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

            _config.FileServerURL = url;

            SetDownloadInProgress(true);
            _cts = new CancellationTokenSource();
            _ = Task.Run(() => DownloadAsync(url, _cts.Token));
        }

        private async Task DownloadAsync(string baseUrl, CancellationToken ct)
        {
            try
            {
                await DataDownloader.DownloadAsync(baseUrl, _config.DataPath, SetStatus, ct);
                RunOnUiThread(SaveAndLaunch);
            }
            catch (System.OperationCanceledException)
            {
                _cts = null;
                SetStatus("Download cancelled.");
                RunOnUiThread(() => SetDownloadInProgress(false));
            }
            catch (Exception ex)
            {
                _cts = null;
                SetStatus($"Error: {ex.Message}");
                RunOnUiThread(() => SetDownloadInProgress(false));
            }
        }

        // ------------------------------------------------------------------
        // Clear UO Data
        // ------------------------------------------------------------------

        private void OnClearData()
        {
            new AlertDialog.Builder(this)!
                .SetTitle("Clear UO Data")!
                .SetMessage("This will delete all UO data files for this configuration. " +
                            "You will need to re-download them before launching.")!
                .SetNegativeButton("Cancel", (_, _) => { })!
                .SetPositiveButton("Clear", (_, _) =>
                {
                    try
                    {
                        if (Directory.Exists(_config.DataPath))
                            Directory.Delete(_config.DataPath, recursive: true);
                        _dataStatusLabel!.Text = "UO data cleared.";
                        _dataStatusLabel.SetTextColor(MobUOTheme.TextSecondary);
                        UpdateActionButton();
                    }
                    catch (Exception ex)
                    {
                        ShowAlert("Error", ex.Message);
                    }
                })!
                .Show();
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private void SaveAndLaunch()
        {
            // Persist current field values before launching.
            if (ushort.TryParse(_portField?.Text?.Trim(), out ushort p) && p > 0)
                _config.Port = p;
            _config.Name          = _nameField?.Text?.Trim() ?? _config.Name;
            _config.ServerIP      = _serverField?.Text?.Trim() ?? _config.ServerIP;
            _config.Encryption    = (_encryptionSpinner?.SelectedItemPosition ?? 0) == 0 ? (byte)0 : (byte)5;
            _config.FileServerURL = _urlField?.Text?.Trim() ?? _config.FileServerURL;
            _config.WriteLogToFile = _logSwitch?.Checked ?? false;

            PersistConfig();

            var intent = new Intent(this, typeof(MainActivity));
            intent.PutExtra(MainActivity.ExtraDataPath, _config.DataPath);
            intent.PutExtra(MainActivity.ExtraServerIp, _config.ServerIP);
            intent.PutExtra(MainActivity.ExtraPort,     (int)_config.Port);
            intent.PutExtra(MainActivity.ExtraEncrypt,  (int)_config.Encryption);
            intent.PutExtra(MainActivity.ExtraWriteLog, _config.WriteLogToFile);
            StartActivity(intent);
            Finish();
        }

        private void PersistConfig()
        {
            var configs = ServerConfiguration.LoadAll();
            int idx     = configs.FindIndex(c => c.Id == _config.Id);
            if (idx >= 0)
                configs[idx] = _config;
            else
                configs.Add(_config);
            ServerConfiguration.SaveAll(configs);
        }

        private void SetStatus(string msg) =>
            RunOnUiThread(() => _statusLabel!.Text = msg);

        private void ShowAlert(string title, string message)
        {
            new AlertDialog.Builder(this)!
                .SetTitle(title)!
                .SetMessage(message)!
                .SetPositiveButton("OK", (_, _) => { })!
                .Show();
        }

        // ------------------------------------------------------------------
        // Layout helpers
        // ------------------------------------------------------------------

        private LinearLayout.LayoutParams MatchWidth(int topMargin)
        {
            var lp = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(0, topMargin, 0, 0);
            return lp;
        }

        private LinearLayout.LayoutParams TopMargin(int topMargin)
        {
            var lp = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.WrapContent,
                ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(0, topMargin, 0, 0);
            return lp;
        }

        private LinearLayout.LayoutParams CenteredWrap(int topMargin)
        {
            var lp = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.WrapContent,
                ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(0, topMargin, 0, 0);
            lp.Gravity = GravityFlags.CenterHorizontal;
            return lp;
        }
    }
}
