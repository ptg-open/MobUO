// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;
using ClassicUO.Game.Managers;
using ClassicUO.Mobile;
using Foundation;
using UIKit;

namespace ClassicUO.iOS
{
    /// <summary>
    /// iOS application entry point.
    ///
    /// Flow:
    ///   1. Migrate any pre-multi-config NSUserDefaults data (<see cref="ServerConfiguration.MigrateIfNeeded"/>).
    ///   2. Show <see cref="LauncherViewController"/> (MobUO launcher) wrapped in a UINavigationController.
    ///   3. When the user taps Launch: apply config → GlobalSettings, release UIKit window, run game loop.
    ///   4. When the game exits (<c>Client.Run()</c> returns), show the launcher again on the main thread.
    /// </summary>
    [Register("AppDelegate")]
    public class AppDelegate : UIApplicationDelegate
    {
        public override UIWindow? Window { get; set; }

        public override bool FinishedLaunching(UIApplication application, NSDictionary launchOptions)
        {
            // Set CurrentDirectory to Documents before CUOEnviroment is first accessed.
            // CUOEnviroment.ExecutablePath is a static readonly field initialised from
            // Environment.CurrentDirectory; on iOS the default is the read-only app bundle.
            // Pointing it at Documents makes all client-side file writes (Data/, Logs/, etc.)
            // land in the writable sandbox instead of crashing with UnauthorizedAccessException.
            CUOEnviroment.ExecutablePath =
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);

            CUOEnviroment.IsMobile = true;

            // Redirect settings.json (and crash.log) to the writable Documents directory.
            // The app bundle is read-only on iOS; any write attempt there throws
            // UnauthorizedAccessException.  CustomSettingsFilepath is the existing hook in
            // Settings.GetSettingsFilepath() that all Save() call-sites already honour.
            Configuration.Settings.CustomSettingsFilepath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Configuration.Settings.SETTINGS_FILENAME);

            // Register the mobile overlay so GameController doesn't need to reference it directly.
            GameController.OnMobileGumpsReady = world =>
                UIManager.Add(new ClassicUO.Game.UI.Gumps.MobileOverlayGump(world));

            ServerConfigurationPersistence.Register();

            Foundation.NSRunLoop.Main.BeginInvokeOnMainThread(() =>
            {
                ServerConfiguration.MigrateIfNeeded();
                ShowLauncher();
            });

            return true;
        }

        // ------------------------------------------------------------------
        // Launcher
        // ------------------------------------------------------------------

        internal void ShowLauncher()
        {
            var launcherVC = new LauncherViewController
            {
                LaunchAction = StartGame,
            };

            var nav = new UINavigationController(launcherVC);
            MobUOTheme.StyleNavigationController(nav);
            nav.View!.BackgroundColor = MobUOTheme.Background;

            Window = new UIWindow(UIScreen.MainScreen.Bounds)
            {
                BackgroundColor = MobUOTheme.Background,
            };
            Window.RootViewController = nav;
            Window.MakeKeyAndVisible();
        }

        // ------------------------------------------------------------------
        // Game startup
        // ------------------------------------------------------------------

        internal void StartGame(ServerConfiguration config)
        {
            // Load per-config settings.json (restores saved username/password/saveaccount).
            // ApplyConfig follows to overwrite the server-specific fields unconditionally.
            Configuration.Settings.LoadForConfig(config.DataPath);
            ApplyConfig(config);
            ShowLaunchingOverlay();

            // Yield two run-loop cycles so the overlay paints before SDL takes over.
            // One cycle is enough on session 1 (cold start), but session 2 starts
            // fast enough that a single deferral can race with UIKit's render pass.
            Foundation.NSRunLoop.Main.BeginInvokeOnMainThread(() =>
                Foundation.NSRunLoop.Main.BeginInvokeOnMainThread(() =>
            {
                // Release UIKit window so SDL can create its own.
                Window = null;

                string? fatalError = null;
                try
                {
                    // Client.Run() blocks until the game exits; Client.Game is always
                    // null when it returns (reset in the finally block inside Client.Run).
                    Client.Run(pluginHost: null);
                }
                catch (Exception ex)
                {
                    fatalError = ex.ToString();
                    Console.Error.WriteLine($"[MobUO] Fatal: {fatalError}");
                }
                finally
                {
                    Foundation.NSRunLoop.Main.BeginInvokeOnMainThread(() =>
                    {
                        ShowLauncher();
                        if (fatalError != null)
                        {
                            Console.Error.WriteLine($"[MobUO] Game crashed:\n{fatalError}");
                            ShowErrorAlert("Game crashed", fatalError);
                        }
                    });
                }
            }));
        }

        private void ShowErrorAlert(string title, string message)
        {
            var alert = UIAlertController.Create(title, message, UIAlertControllerStyle.Alert);
            alert.AddAction(UIAlertAction.Create("OK", UIAlertActionStyle.Default, null));
            Window?.RootViewController?.PresentViewController(alert, animated: true, completionHandler: null);
        }

        private void ShowLaunchingOverlay()
        {
            var vc = new UIViewController();
            vc.View!.BackgroundColor = MobUOTheme.Background;

            var spinner = new UIActivityIndicatorView(UIActivityIndicatorViewStyle.Large)
            {
                Color = MobUOTheme.Accent,
                TranslatesAutoresizingMaskIntoConstraints = false,
            };
            spinner.StartAnimating();

            var label = MobUOTheme.MakeLabel(
                "Launching…",
                UIFont.SystemFontOfSize(18),
                MobUOTheme.TextPrimary,
                UITextAlignment.Center);

            vc.View.AddSubview(spinner);
            vc.View.AddSubview(label);

            NSLayoutConstraint.ActivateConstraints(new[]
            {
                spinner.CenterXAnchor.ConstraintEqualTo(vc.View.CenterXAnchor),
                spinner.CenterYAnchor.ConstraintEqualTo(vc.View.CenterYAnchor, -20),
                label.TopAnchor.ConstraintEqualTo(spinner.BottomAnchor, 16),
                label.CenterXAnchor.ConstraintEqualTo(vc.View.CenterXAnchor),
            });

            // Replace launcher window content with the overlay so it renders
            // before we release the window and block the thread with Client.Run().
            Window ??= new UIWindow(UIScreen.MainScreen.Bounds);
            Window.RootViewController = vc;
            Window.MakeKeyAndVisible();
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        private static void ApplyConfig(ServerConfiguration config)
        {
            var gs = Configuration.Settings.GlobalSettings;
            gs.IP                    = config.ServerIP;
            gs.Port                  = config.Port;
            gs.Encryption            = config.Encryption;
            gs.UltimaOnlineDirectory = config.DataPath;
            CUOEnviroment.NoServerPing = false;
        }
    }
}
