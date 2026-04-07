// SPDX-License-Identifier: BSD-2-Clause

using System;
using Android.App;
using Android.Runtime;

namespace ClassicUO.Android
{
    /// <summary>
    /// C# peer for <c>eu.classicuo.android.SDLGameActivity</c>.
    ///
    /// The Java implementation (SDLGameActivity.java) extends <c>org.libsdl.app.SDLActivity</c>
    /// and is compiled from AndroidJavaSource.  DoNotGenerateAcw = true tells the .NET Android
    /// tooling that the Java class already exists; it should not generate a new ACW for this
    /// C# type.
    ///
    /// <see cref="MainActivity"/> extends this class so that its generated Java stub inherits
    /// from SDLGameActivity → SDLActivity, causing SDLActivity.onCreate() to run and populate
    /// all of SDL3's cached JNI method IDs before the .NET game thread starts.
    /// </summary>
    [Register("eu/classicuo/android/SDLGameActivity", DoNotGenerateAcw = true)]
    public class SDLGameActivity : Activity
    {
        // Parameterless constructor — used when .NET Android generates the ACW for a
        // subclass (e.g. MainActivity).  The Java peer is created by the Android runtime
        // and associated with this C# instance by the framework.
        public SDLGameActivity() : base() { }

        // JNI bridge constructor — used when the framework wraps an existing Java object.
        protected SDLGameActivity(IntPtr javaReference, JniHandleOwnership transfer)
            : base(javaReference, transfer) { }
    }
}
