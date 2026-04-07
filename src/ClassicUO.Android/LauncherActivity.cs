// SPDX-License-Identifier: BSD-2-Clause

using System.Collections.Generic;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;
using Android.Widget;
using ClassicUO.Mobile;

namespace ClassicUO.Android
{
    /// <summary>
    /// MobUO launcher screen — shows a scrollable list of server configuration cards.
    /// Each card has Launch and Edit buttons.
    ///
    /// This is the MAIN/LAUNCHER activity declared in <c>AndroidManifest.xml</c>.
    /// </summary>
    [Activity(Label = "MobUO", Name = "eu.classicuo.android.LauncherActivity", MainLauncher = false,
              ScreenOrientation = global::Android.Content.PM.ScreenOrientation.SensorLandscape,
              ConfigurationChanges = global::Android.Content.PM.ConfigChanges.Orientation
                                   | global::Android.Content.PM.ConfigChanges.ScreenSize
                                   | global::Android.Content.PM.ConfigChanges.KeyboardHidden)]
    public class LauncherActivity : Activity
    {
        private LinearLayout? _cardContainer;

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            // Register platform persistence on first create.
            ServerConfigurationPersistence.Register(this);

            Window!.DecorView.SetBackgroundColor(MobUOTheme.Background);

            var scroll = new ScrollView(this);
            scroll.SetBackgroundColor(MobUOTheme.Background);

            _cardContainer = new LinearLayout(this)
            {
                Orientation = Orientation.Vertical,
            };
            int pad = MobUOTheme.DpToPx(this, 16);
            _cardContainer.SetPadding(pad, pad, pad, pad);

            scroll.AddView(_cardContainer);
            SetContentView(scroll);
        }

        protected override void OnResume()
        {
            base.OnResume();
            ReloadCards();
        }

        // ------------------------------------------------------------------
        // Card list
        // ------------------------------------------------------------------

        private void ReloadCards()
        {
            _cardContainer!.RemoveAllViews();

            var configs = ServerConfiguration.LoadAll();
            int gap = MobUOTheme.DpToPx(this, 16);

            if (configs.Count == 0)
            {
                AddEmptyCard(gap);
            }
            else
            {
                foreach (var config in configs)
                    AddConfigCard(config, gap);
            }

            AddNewButton(gap);
        }

        private void AddEmptyCard(int gap)
        {
            var card = MobUOTheme.MakeCardView(this);
            var lp   = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(0, 0, 0, gap);

            var label = MobUOTheme.MakeLabel(this,
                "No servers configured.\nTap + to add your first server.");
            label.SetTextColor(MobUOTheme.TextSecondary);
            label.TextAlignment = TextAlignment.Center;
            card.AddView(label);
            _cardContainer!.AddView(card, lp);
        }

        private void AddConfigCard(ServerConfiguration config, int gap)
        {
            var card = MobUOTheme.MakeCardView(this);
            var lp   = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.WrapContent);
            lp.SetMargins(0, 0, 0, gap);

            // Name
            var nameLabel = MobUOTheme.MakeLabel(this, config.Name);
            nameLabel.TextSize = 18f;
            nameLabel.SetTypeface(null, global::Android.Graphics.TypefaceStyle.Bold);
            card.AddView(nameLabel);

            // Server + encryption
            string encText    = config.Encryption == 0 ? "No enc" : "Auto enc";
            var serverLabel   = MobUOTheme.MakeLabel(this,
                $"{config.ServerIP}:{config.Port}  ·  {encText}");
            serverLabel.SetTextColor(MobUOTheme.TextSecondary);
            serverLabel.TextSize = 14f;
            card.AddView(serverLabel);

            // Data status
            var dataLabel = MobUOTheme.MakeLabel(this,
                config.HasData ? "UO data: ready" : "UO data: not downloaded");
            dataLabel.SetTextColor(config.HasData ? MobUOTheme.Accent : MobUOTheme.Danger);
            dataLabel.TextSize = 13f;
            int smallGap = MobUOTheme.DpToPx(this, 4);
            var dataLp = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent,
                ViewGroup.LayoutParams.WrapContent);
            dataLp.SetMargins(0, smallGap, 0, MobUOTheme.DpToPx(this, 12));
            card.AddView(dataLabel, dataLp);

            // Button row
            var btnRow = new LinearLayout(this) { Orientation = Orientation.Horizontal };
            var btnLp  = new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f);
            btnLp.SetMargins(0, 0, MobUOTheme.DpToPx(this, 8), 0);

            var launchBtn = MobUOTheme.MakePrimaryButton(this, "Launch");
            launchBtn.Click += (_, _) => LaunchConfig(config);
            btnRow.AddView(launchBtn, btnLp);

            var editBtn = MobUOTheme.MakeSecondaryButton(this, "Edit");
            editBtn.Click += (_, _) => PushConfigActivity(config);
            btnRow.AddView(editBtn, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WrapContent, 1f));

            card.AddView(btnRow);
            _cardContainer!.AddView(card, lp);
        }

        private void AddNewButton(int gap)
        {
            var btn = MobUOTheme.MakeSecondaryButton(this, "+ New Configuration");
            var lp  = new LinearLayout.LayoutParams(
                ViewGroup.LayoutParams.MatchParent, MobUOTheme.DpToPx(this, 48));
            lp.SetMargins(0, gap, 0, 0);
            btn.Click += (_, _) => PushConfigActivity(null);
            _cardContainer!.AddView(btn, lp);
        }

        // ------------------------------------------------------------------
        // Navigation
        // ------------------------------------------------------------------

        private void PushConfigActivity(ServerConfiguration? config)
        {
            var intent = new Intent(this, typeof(ConfigurationActivity));
            if (config != null)
                intent.PutExtra(ConfigurationActivity.ExtraConfigId, config.Id);
            StartActivity(intent);
        }

        private void LaunchConfig(ServerConfiguration config)
        {
            if (!config.HasData)
            {
                PushConfigActivity(config);
                return;
            }

            Configuration.Settings.LoadForConfig(config.DataPath);
            var intent = new Intent(this, typeof(MainActivity));
            intent.PutExtra(MainActivity.ExtraDataPath, config.DataPath);
            intent.PutExtra(MainActivity.ExtraServerIp, config.ServerIP);
            intent.PutExtra(MainActivity.ExtraPort,     (int)config.Port);
            intent.PutExtra(MainActivity.ExtraEncrypt,  (int)config.Encryption);
            intent.PutExtra(MainActivity.ExtraWriteLog, config.WriteLogToFile);
            StartActivity(intent);
        }
    }
}
