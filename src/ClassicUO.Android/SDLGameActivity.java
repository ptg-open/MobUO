// SPDX-License-Identifier: BSD-2-Clause

package eu.classicuo.android;

import android.content.pm.ActivityInfo;
import android.widget.RelativeLayout;
import org.libsdl.app.SDL;
import org.libsdl.app.SDLActivity;

/**
 * Bootstraps SDL3's Android JNI initialization.
 * The .NET game loop drives rendering; SDL's own game thread is suppressed.
 */
public class SDLGameActivity extends SDLActivity {

    /**
     * Always enforce landscape regardless of what SDL requests.
     * SDL calls setRequestedOrientation(SCREEN_ORIENTATION_FULL_USER) when it
     * creates a resizable fullscreen window, which overrides the manifest
     * screenOrientation and allows the device to revert to portrait.
     */
    @Override
    public void setRequestedOrientation(int requestedOrientation) {
        super.setRequestedOrientation(ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE);
    }

    /** Load our native libraries in dependency order. */
    @Override
    protected String[] getLibraries() {
        return new String[] { "SDL3", "FNA3D", "FAudio" };
    }

    // surfaceLatch: counted down by main() when SDL surface is ready.
    // gameDoneLatch: counted down by C# when Client.Run() finishes.
    // main() must block on gameDoneLatch so SDLMain.run() does not call
    // mSingleton.finish() (which destroys the surface) before the game is done.
    private final java.util.concurrent.CountDownLatch surfaceLatch =
        new java.util.concurrent.CountDownLatch(1);
    private final java.util.concurrent.CountDownLatch gameDoneLatch =
        new java.util.concurrent.CountDownLatch(1);

    /**
     * Called by SDLThread once the surface is ready.
     * Signals the C# game thread to start Client.Run(), then blocks until
     * Client.Run() finishes so that SDLMain.run() does not prematurely call
     * finish() and destroy the surface.
     */
    @Override
    public void main() {
        surfaceLatch.countDown();   // surface ready — wake C# game thread
        try {
            gameDoneLatch.await();  // block until Client.Run() is done
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
    }

    /** Blocks until main() fires (i.e. SDL surface is ready). */
    public void waitForSurface() {
        try {
            surfaceLatch.await();
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
    }

    /** Called by C# when Client.Run() exits — unblocks main() so SDLMain can finish. */
    public void signalGameDone() {
        gameDoneLatch.countDown();
    }

    /**
     * Replicates the essential SDL setup from SDLActivity.onCreate().
     *
     * The .NET Android ACW for MainActivity calls n_onCreate() (C#) without
     * calling super.onCreate(), so SDLActivity.onCreate() never runs.  C# code
     * must call this method before starting the game thread so that:
     *   - Native libraries are loaded
     *   - SDL JNI method IDs are populated (SDL.setupJNI)
     *   - mSingleton / context are set (required by SDL3 native callbacks)
     *   - The SDL surface and layout are created and set as content view
     *   - Immersive fullscreen mode is applied (hides status + nav bars)
     */
    public void bootstrapSDL() {
        loadLibraries();

        // Order matters: setupJNI first, then initialize (resets mSingleton to
        // null), then set mSingleton AFTER initialize().
        SDL.setupJNI();
        SDL.initialize();
        mSingleton = this;
        SDL.setContext(this);

        mSurface = createSDLSurface(this);
        mLayout  = new RelativeLayout(this);
        mLayout.addView(mSurface);
        setContentView(mLayout);
        // Initialize orientation so SDL can map touch coordinates correctly.
        SDLActivity.nativeSetNaturalOrientation(SDLActivity.getNaturalOrientation());
        mCurrentRotation = SDLActivity.getCurrentRotation();
        SDLActivity.onNativeRotationChanged(mCurrentRotation);

        // Hide status bar and navigation bar (immersive sticky).
        // SDLActivity.onCreate() would normally handle this, but our .NET Android
        // ACW bypasses super.onCreate(), so we replicate it here.
        applyImmersiveMode();
    }

    /**
     * Re-apply immersive mode when the window regains focus (e.g. after a
     * notification shade or dialog temporarily reveals the system bars).
     */
    @Override
    public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) {
            applyImmersiveMode();
        }
    }

    private void applyImmersiveMode() {
        if (android.os.Build.VERSION.SDK_INT >= android.os.Build.VERSION_CODES.R) {
            getWindow().setDecorFitsSystemWindows(false);
            android.view.WindowInsetsController ic = getWindow().getInsetsController();
            if (ic != null) {
                ic.hide(android.view.WindowInsets.Type.systemBars());
                ic.setSystemBarsBehavior(
                    android.view.WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
            }
        } else {
            //noinspection deprecation
            getWindow().getDecorView().setSystemUiVisibility(
                android.view.View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY
                | android.view.View.SYSTEM_UI_FLAG_FULLSCREEN
                | android.view.View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
                | android.view.View.SYSTEM_UI_FLAG_LAYOUT_STABLE
                | android.view.View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION
                | android.view.View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN);
        }
    }
}
