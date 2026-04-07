// SPDX-License-Identifier: BSD-2-Clause
#if IOS || ANDROID

using ClassicUO.Configuration;
using ClassicUO.Game.Managers;
using ClassicUO.Game.Scenes;
using ClassicUO.Game.UI.Controls;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;

namespace ClassicUO.Game.UI.Gumps
{
    /// <summary>
    /// A persistent, non-closeable translucent overlay rendered on top of all other gumps
    /// when running on a mobile device (<see cref="CUOEnviroment.IsMobile"/> is true).
    ///
    /// Layout (landscape):
    ///   Bottom-left : <see cref="VirtualJoystick"/> — analog 8-way walk control
    ///   Top-right   : <see cref="ButtonMobileOverlay"/> — keyboard toggle (draggable)
    ///                 <see cref="ButtonMobileOverlay"/> ×2 — zoom in / zoom out
    ///
    /// Two-finger tap on any closeable gump dismisses it.
    /// </summary>
    internal sealed class MobileOverlayGump : Gump
    {
        // --- layout constants ---
        private const int BASE_BTN_GAP     = 16;
        private const int BASE_KB_BTN_W    = 104;
        private const int BASE_KB_BTN_H    = 56;
        private const int BASE_ZOOM_BTN_W  = BASE_KB_BTN_W;
        private const int BASE_ZOOM_BTN_H  = BASE_KB_BTN_H;
	private const int BASE_JOY_L       = 312;

	// --- layout fields to calculate based upon scale ---
	private int btn_gap;
	private int kb_btn_w;
	private int kb_btn_h;
	private int zoom_btn_w;
	private int zoom_btn_h;
	private int joy_l;

        // --- two-finger gesture ---
        private const uint GESTURE_TIMEOUT_MS  = 250;
        private const int  GESTURE_MOVE_THRESH = 20;

        // --- child controls ---
        private readonly VirtualJoystick      _joystick;
        private readonly ButtonMobileOverlay  _kbButton;
        private readonly ButtonMobileOverlay  _zoomIn;
        private readonly ButtonMobileOverlay  _zoomOut;

        // --- gesture tracking ---
        private struct GestureFinger { public Point Pos; public uint DownTick; }
        private readonly Dictionary<ulong, GestureFinger> _gestureFingers = new();
        private readonly HashSet<ulong> _prevFingers = new();

        // --- keyboard state ---
        private bool _keyboardVisible;

        public MobileOverlayGump(World world) : base(world, 0, 0)
        {
            CanMove                = false;
            CanCloseWithEsc        = false;
            CanCloseWithRightClick = false;
            AcceptMouseInput       = false;
            AcceptKeyboardInput    = false;
            IsVisible              = true;
            LayerOrder             = UILayer.Over;

	    (Width, Height) = calculateDimensions();
	    RecalculateControlConstraints();
            _joystick = new VirtualJoystick(world, joy_l);
            Add(_joystick);

            _kbButton = new ButtonMobileOverlay(kb_btn_w, kb_btn_h, "KB", ToggleKeyboard, draggable: true);
            _zoomIn   = new ButtonMobileOverlay(zoom_btn_w, zoom_btn_h, "+", () => AdjustZoom(+0.1f));
            _zoomOut  = new ButtonMobileOverlay(zoom_btn_w, zoom_btn_h, "-", () => AdjustZoom(-0.1f));
            Add(_kbButton);
            Add(_zoomIn);
            Add(_zoomOut);

            RecalculateLayout();
        }

        public override GumpType GumpType => GumpType.MobileOverlay;

        // Never serialise this gump
        public override void Save(System.Xml.XmlTextWriter writer) { }
        public override void Restore(System.Xml.XmlElement xml)    { }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------
        public override void Update()
        {
            base.Update(); // propagates Update() to all child controls

            if (IsDisposed)
                return;

	    var (w, h) = calculateDimensions();

            if (Width != w || Height != h)
            {
                Width  = w;
                Height = h;
	        RecalculateControlConstraints();
                RecalculateLayout();
            }

            _joystick.IsActive = World.InGame;
            UIManager.MakeTopMostGump(this);
            UpdateGestures();
        }

        // ------------------------------------------------------------------
        // Layout
        // ------------------------------------------------------------------
	private (int w, int h) calculateDimensions()
        {
            int w = (int)(Client.Game.GraphicManager.PreferredBackBufferWidth / Client.Game.DpiScale);
            int h = (int)(Client.Game.GraphicManager.PreferredBackBufferHeight / Client.Game.DpiScale);
            return (w, h);
        }

	private void RecalculateControlConstraints()
	{
	    float dpi = Client.Game.DpiScale;
	    btn_gap = (int)(BASE_BTN_GAP / dpi);
	    kb_btn_w = (int)(BASE_KB_BTN_W / dpi);
	    kb_btn_h = (int)(BASE_KB_BTN_H / dpi);
	    zoom_btn_w = (int)(BASE_ZOOM_BTN_W / dpi);
	    zoom_btn_h = (int)(BASE_ZOOM_BTN_H / dpi);
	    joy_l = (int)(BASE_JOY_L / dpi);
	}

        private void RecalculateLayout()
        {
            Rectangle bounds = new Rectangle(0, 8, Width, Height);
	    _kbButton.Width = kb_btn_w;
	    _kbButton.Height = kb_btn_h;
	    _zoomIn.Width = zoom_btn_w;
	    _zoomIn.Height = zoom_btn_h;
	    _zoomOut.Width = zoom_btn_w;
	    _zoomOut.Height = zoom_btn_h;
	    _joystick.Length = joy_l;

            _joystick.SetCenter(
                bounds.X + (joy_l / 2),
                bounds.Bottom - (joy_l / 2));

            if (!_kbButton.HasBeenDragged)
            {
                _kbButton.X = bounds.Right - kb_btn_w - btn_gap;
                _kbButton.Y = bounds.Top + btn_gap;
            }

            int zoomY = bounds.Top + btn_gap + kb_btn_h + btn_gap;
            _zoomIn.X  = bounds.Right - kb_btn_w - btn_gap;
            _zoomIn.Y  = zoomY;
            _zoomOut.X = bounds.Right - 2 * kb_btn_w - 2 * btn_gap;
            _zoomOut.Y = zoomY;
        }

        // ------------------------------------------------------------------
        // Rendering — delegate to children
        // ------------------------------------------------------------------
        public override bool AddToRenderLists(RenderLists renderLists, int x, int y, ref float layerDepth)
        {
            if (!IsVisible || IsDisposed)
                return false;

            layerDepth += CHILD_LAYER_INCREMENT;
            return base.AddToRenderLists(renderLists, x, y, ref layerDepth);
        }

        // ------------------------------------------------------------------
        // Two-finger gesture detection (close gumps)
        // ------------------------------------------------------------------
        private void UpdateGestures()
        {
            // Detect released fingers
            foreach (ulong id in _prevFingers)
                if (!Touch.TouchPoints.ContainsKey(id))
                    OnFingerUp(id);

            // Detect new fingers
            foreach (KeyValuePair<ulong, Point> kv in Touch.TouchPoints)
                if (!_prevFingers.Contains(kv.Key))
                    OnFingerDown(kv.Key, kv.Value);

            _prevFingers.Clear();
            foreach (ulong id in Touch.TouchPoints.Keys)
                _prevFingers.Add(id);
        }

        private bool IsOnAnyButton(Point pos)
            => _kbButton.Bounds.Contains(pos)
            || _zoomIn.Bounds.Contains(pos)
            || _zoomOut.Bounds.Contains(pos);

        private void OnFingerDown(ulong id, Point pos)
        {
            if (id == Touch.PrimaryFingerId)   return; // mapped to mouse, not a gesture finger
            if (id == Touch.JoystickFingerId)  return; // joystick owns this finger
            if (IsOnAnyButton(pos))            return; // button owns this finger
            _gestureFingers[id] = new GestureFinger { Pos = pos, DownTick = Time.Ticks };
        }

        private void OnFingerUp(ulong id)
        {
            if (!_gestureFingers.TryGetValue(id, out GestureFinger gf))
                return;

            _gestureFingers.Remove(id);

            // A two-finger close gesture requires exactly one remaining tracked finger.
            if (_gestureFingers.Count != 1)
                return;

            Point curPos = Touch.TouchPoints.TryGetValue(id, out Point p) ? p : gf.Pos;
            float moved  = Vector2.Distance(
                new Vector2(gf.Pos.X, gf.Pos.Y),
                new Vector2(curPos.X, curPos.Y));

            if (moved > GESTURE_MOVE_THRESH || Time.Ticks - gf.DownTick > GESTURE_TIMEOUT_MS)
                return;

            foreach (KeyValuePair<ulong, GestureFinger> kvp in _gestureFingers)
            {
                Point mid = new Point(
                    (gf.Pos.X + kvp.Value.Pos.X) / 2,
                    (gf.Pos.Y + kvp.Value.Pos.Y) / 2);
                TryCloseGumpAt(mid);
                break;
            }
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------
        private void ToggleKeyboard()
        {
            if (_keyboardVisible)
            {
                TextInputEXT.StopTextInput();
                _keyboardVisible = false;
            }
            else
            {
                TextInputEXT.StartTextInput();
                _keyboardVisible = true;
            }
        }

        private static void AdjustZoom(float delta)
        {
            float newScale = Math.Clamp(Client.Game.ScreenScale + delta, 0.5f, 2.0f);
            Client.Game.ScreenScale = newScale;
            Settings.GlobalSettings.ScreenScale = newScale;
        }

        private void TryCloseGumpAt(Point pos)
        {
            foreach (Gump g in UIManager.Gumps)
            {
                if (g == this || g.IsDisposed)
                    continue;

                if (g.Bounds.Contains(pos) && (g.CanCloseWithEsc || g.CanCloseWithRightClick))
                {
                    g.Dispose();
                    return;
                }
            }
        }
    }
}
#endif // IOS || ANDROID
