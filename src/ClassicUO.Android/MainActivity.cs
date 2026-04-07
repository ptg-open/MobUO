// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;
using System.Threading;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Runtime;
using ClassicUO.Game.Managers;
using ClassicUO.Game.UI.Gumps;

namespace ClassicUO.Android
{
    /// <summary>
    /// SDL game activity — the ClassicUO game loop runs here.
    ///
    /// Flow:
    ///   1. Launched from <see cref="LauncherActivity"/> with config extras.
    ///   2. Sets <c>CUOEnviroment</c> paths and starts <c>Client.Run()</c> on a background thread.
    ///   3. When the game loop exits, returns to <see cref="LauncherActivity"/> and calls Finish().
    /// </summary>
    [Activity(Label = "MobUO", Name = "eu.classicuo.android.MainActivity",
              ScreenOrientation = global::Android.Content.PM.ScreenOrientation.SensorLandscape,
              ConfigurationChanges = global::Android.Content.PM.ConfigChanges.Orientation
                                   | global::Android.Content.PM.ConfigChanges.ScreenSize
                                   | global::Android.Content.PM.ConfigChanges.KeyboardHidden
                                   | global::Android.Content.PM.ConfigChanges.Density,
              LaunchMode = global::Android.Content.PM.LaunchMode.SingleTask)]
    public class MainActivity : SDLGameActivity
    {
        // Required by .NET Android's TypeManager to create the C# peer from an existing
        // Java handle (called when the Android runtime activates the Activity).
        protected MainActivity(IntPtr javaReference, JniHandleOwnership transfer)
            : base(javaReference, transfer) { }

        public const string ExtraDataPath = "eu.classicuo.android.DATA_PATH";
        public const string ExtraServerIp = "eu.classicuo.android.SERVER_IP";
        public const string ExtraPort     = "eu.classicuo.android.PORT";
        public const string ExtraEncrypt  = "eu.classicuo.android.ENCRYPTION";
        public const string ExtraWriteLog = "eu.classicuo.android.WRITE_LOG";

        // Calls SDLGameActivity.bootstrapSDL() on the Java peer via JNI.
        private void BootstrapSDL()
        {
            IntPtr cls = JNIEnv.FindClass("eu/classicuo/android/SDLGameActivity");
            IntPtr mid = JNIEnv.GetMethodID(cls, "bootstrapSDL", "()V");
            JNIEnv.CallVoidMethod(Handle, mid);
            // Do not DeleteLocalRef — FindClass returns a global ref in .NET Android.
        }

        // Blocks until SDLGameActivity.main() fires (surface ready for rendering).
        private void WaitForSurface()
        {
            IntPtr cls = JNIEnv.FindClass("eu/classicuo/android/SDLGameActivity");
            IntPtr mid = JNIEnv.GetMethodID(cls, "waitForSurface", "()V");
            JNIEnv.CallVoidMethod(Handle, mid);
        }

        // Unblocks Java main() so SDLMain.run() can complete its lifecycle.
        private void SignalGameDone()
        {
            IntPtr cls = JNIEnv.FindClass("eu/classicuo/android/SDLGameActivity");
            IntPtr mid = JNIEnv.GetMethodID(cls, "signalGameDone", "()V");
            JNIEnv.CallVoidMethod(Handle, mid);
        }

        protected override void OnCreate(Bundle? savedInstanceState)
        {
            base.OnCreate(savedInstanceState);

            // SDLActivity.onCreate() is never invoked because the generated Java ACW
            // calls n_onCreate() directly without calling super.onCreate().
            // bootstrapSDL() replicates the essential SDL setup that would have run there:
            // loadLibraries → SDL.setupJNI (JNI method IDs) → SDL.initialize →
            // mSingleton → SDL.setContext → create surface/layout → setContentView.
            // Must run synchronously so the SDL lifecycle (onResume, surface latch) works.
            BootstrapSDL();

            string dataPath  = Intent?.GetStringExtra(ExtraDataPath)  ?? string.Empty;
            string serverIp  = Intent?.GetStringExtra(ExtraServerIp)  ?? string.Empty;
            int    port      = Intent?.GetIntExtra(ExtraPort, 2593)   ?? 2593;
            int    encrypt   = Intent?.GetIntExtra(ExtraEncrypt, 0)   ?? 0;

            // Set executable path to external app files directory so all writes land
            // in the writable sandbox rather than the read-only APK.
            string docsDir = GetExternalFilesDir(null)?.AbsolutePath
                          ?? FilesDir!.AbsolutePath;
            CUOEnviroment.ExecutablePath = docsDir;
            CUOEnviroment.IsMobile       = true;

            bool writeLog = Intent?.GetBooleanExtra(ExtraWriteLog, false) ?? false;
            if (writeLog)
            {
                string logPath = Path.Combine(docsDir, "mobuo.log");
                var logWriter  = new StreamWriter(logPath, append: false) { AutoFlush = true };
                Console.SetOut(logWriter);
                Console.SetError(logWriter);
                Console.Error.WriteLine("[MobUO] === SESSION START " + DateTime.Now.ToString("O") + " ===");
            }

            // Redirect settings.json to the writable directory.
            Configuration.Settings.CustomSettingsFilepath = Path.Combine(
                docsDir, Configuration.Settings.SETTINGS_FILENAME);

            // Register the mobile overlay gump factory.
            GameController.OnMobileGumpsReady = world =>
                UIManager.Add(new MobileOverlayGump(world));

            // Apply per-config settings then override server fields.
            Configuration.Settings.LoadForConfig(dataPath);
            var gs = Configuration.Settings.GlobalSettings;
            gs.IP                    = serverIp;
            gs.Port                  = (ushort)port;
            gs.Encryption            = (byte)encrypt;
            gs.UltimaOnlineDirectory = dataPath;
            CUOEnviroment.NoServerPing = false;

            // SDL's SurfaceView uses setZOrderOnTop(true) and renders above any view added
            // via AddContentView().  An AlertDialog creates its own window layer that sits
            // above the SurfaceView, so it is visible during SDL/FNA initialisation.
            // We defer show + game-thread start to the next UI frame (Post) so the decor
            // window is fully attached and the dialog can be displayed.
            Window!.DecorView.Post(() =>
            {
                var dialog = new AlertDialog.Builder(this)
                    .SetMessage("Launching\u2026")!
                    .SetCancelable(false)!
                    .Create()!;
                dialog.Show();

                // Dismiss the dialog once FNA has finished Initialize() — at that point
                // the game loop is about to draw its first frame, minimising the black flash.
                GameController.OnInitialized = () => RunOnUiThread(() => dialog.Dismiss());

                // Run the game on a dedicated thread; SDL requires its own thread.
                string? fatalError = null;
                var gameThread = new Thread(() =>
                {
                    try
                    {
                        // Wait for the SDL surface to be ready before SDL_CreateWindow().
                        WaitForSurface();
                        Client.Run(pluginHost: null);
                    }
                    catch (Exception ex)
                    {
                        fatalError = ex.ToString();
                        Console.Error.WriteLine($"[MobUO] Fatal: {fatalError}");
                    }
                    finally
                    {
                        // Unblock Java main() so SDLMain.run() finishes normally.
                        SignalGameDone();

                        RunOnUiThread(() =>
                        {
                            if (fatalError != null)
                                Console.Error.WriteLine($"[MobUO] Game crashed:\n{fatalError}");

                            // Return to the launcher.
                            var intent = new Intent(this, typeof(LauncherActivity));
                            intent.AddFlags(ActivityFlags.ClearTop | ActivityFlags.SingleTop);
                            StartActivity(intent);
                            Finish();
                        });
                    }
                })
                {
                    IsBackground = false,
                    Name         = "SDL-Main",
                };
                gameThread.Start();
            });
        }
    }
}
