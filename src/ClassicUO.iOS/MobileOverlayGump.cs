// SPDX-License-Identifier: BSD-2-Clause

using ClassicUO.Game.Data;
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
    ///   Top bar              : shortcut buttons (Map, Inv, Stat, Menu)
    ///   Floating button      : keyboard toggle (draggable)
    ///   Bottom-left  quadrant: analog joystick with 8-direction lines (walks character)
    ///   Bottom-right quadrant: 4 configurable action buttons
    ///
    /// Two-finger tap on any closeable gump dismisses it.
    /// </summary>
    internal sealed class MobileOverlayGump : Gump
    {
        // --- layout constants (logical pixels) ---
        private const int BTN_GAP    = 8;

        // Joystick
        private const int STICK_OUTER   = 70;   // outer radius
        private const int STICK_INNER   = 28;   // thumb nub radius
        private const int STICK_DEAD    = 10;   // dead-zone radius
        private const float RUN_THRESH  = 0.65f;// normalised distance → run

        // Keyboard button
        private const int KB_BTN_W      = 52;
        private const int KB_BTN_H      = 28;
        private const int KB_DRAG_THRESH = 10;

        // Two-finger gesture
        private const uint GESTURE_TIMEOUT_MS  = 250;
        private const int  GESTURE_MOVE_THRESH = 20;

        // --- joystick state ---
        private ulong? _joystickFingerId;
        private Point  _joystickCenter;
        private Point  _joystickThumb;

        // --- walk repeat state ---
        private Direction _lastDirection = Direction.NONE;
        private uint      _nextWalkTick;
        private const uint WALK_INTERVAL_MS = 100;

        // --- keyboard button state ---
        private Point  _kbBtnPos;
        private ulong? _kbBtnFingerId;
        private Point  _kbBtnDownPos;
        private bool   _kbBtnDragging;
        private bool   _keyboardVisible;

        // --- two-finger gesture state ---
        private struct GestureFinger { public Point Pos; public uint DownTick; }
        private readonly Dictionary<ulong, GestureFinger> _gestureFingers = new();

        // --- finger delta tracking (for both keyboard drag and gesture) ---
        private readonly HashSet<ulong> _prevFingers = new();

        public MobileOverlayGump(World world) : base(world, 0, 0)
        {
            CanMove                = false;
            CanCloseWithEsc        = false;
            CanCloseWithRightClick = false;
            AcceptMouseInput       = false;
            AcceptKeyboardInput    = false;
            IsVisible              = true;
            LayerOrder             = UILayer.Over;

            Width  = Client.Game.GraphicManager.PreferredBackBufferWidth;
            Height = Client.Game.GraphicManager.PreferredBackBufferHeight;

            RecalculateLayout();
        }

        public override GumpType GumpType => GumpType.MobileOverlay;

        // Never serialise this gump
        public override void Save(System.Xml.XmlTextWriter writer)   { }
        public override void Restore(System.Xml.XmlElement xml)      { }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------
        public override void Update()
        {
            base.Update();

            if (IsDisposed)
                return;

            int w = Client.Game.GraphicManager.PreferredBackBufferWidth;
            int h = Client.Game.GraphicManager.PreferredBackBufferHeight;

            if (Width != w || Height != h)
            {
                Width  = w;
                Height = h;
                RecalculateLayout();
            }

            // Compute which fingers changed since last frame
            ProcessFingerDeltas();

            // Keep the overlay above all other gumps every frame.
            UIManager.MakeTopMostGump(this);

            if (World.InGame)
                ProcessJoystick();
            else
            {
                if (_joystickFingerId.HasValue)
                {
                    Touch.JoystickFingerId = null;
                    _joystickFingerId = null;
                    _joystickThumb    = _joystickCenter;
                    _lastDirection    = Direction.NONE;
                }
            }
        }

        // ------------------------------------------------------------------
        // Finger delta tracking
        // ------------------------------------------------------------------
        private void ProcessFingerDeltas()
        {
            // Detect fingers just released
            foreach (ulong id in _prevFingers)
            {
                if (!Touch.TouchPoints.ContainsKey(id))
                    OnFingerUp(id);
            }

            // Detect fingers just pressed
            foreach (KeyValuePair<ulong, Point> kv in Touch.TouchPoints)
            {
                if (!_prevFingers.Contains(kv.Key))
                    OnFingerDown(kv.Key, kv.Value);
            }

            // Update keyboard button drag position
            if (_kbBtnFingerId.HasValue && Touch.TouchPoints.TryGetValue(_kbBtnFingerId.Value, out Point kbPos))
            {
                float dx = kbPos.X - _kbBtnDownPos.X;
                float dy = kbPos.Y - _kbBtnDownPos.Y;
                if (MathF.Sqrt(dx * dx + dy * dy) > KB_DRAG_THRESH)
                {
                    _kbBtnDragging = true;
                    // Keep button centred on finger
                    _kbBtnPos = new Point(kbPos.X - KB_BTN_W / 2, kbPos.Y - KB_BTN_H / 2);
                    // Clamp to screen
                    _kbBtnPos = new Point(
                        Math.Clamp(_kbBtnPos.X, 0, Width  - KB_BTN_W),
                        Math.Clamp(_kbBtnPos.Y, 0, Height - KB_BTN_H));
                }
            }

            // Rebuild previous-finger set
            _prevFingers.Clear();
            foreach (ulong id in Touch.TouchPoints.Keys)
                _prevFingers.Add(id);
        }

        private Rectangle KbBtnBounds => new Rectangle(_kbBtnPos.X, _kbBtnPos.Y, KB_BTN_W, KB_BTN_H);

        private void OnFingerDown(ulong id, Point pos)
        {
            // Keyboard button takes priority
            if (KbBtnBounds.Contains(pos))
            {
                _kbBtnFingerId = id;
                _kbBtnDownPos  = pos;
                _kbBtnDragging = false;
                return;
            }

            // Everything else is a potential gesture finger
            // (joystick may later claim it in ProcessJoystick)
            if (id != Touch.PrimaryFingerId || _gestureFingers.Count > 0)
            {
                _gestureFingers[id] = new GestureFinger { Pos = pos, DownTick = Time.Ticks };
            }
        }

        private void OnFingerUp(ulong id)
        {
            // Keyboard button released
            if (_kbBtnFingerId == id)
            {
                if (!_kbBtnDragging)
                    ToggleKeyboard();
                _kbBtnFingerId = null;
                _kbBtnDragging = false;
                _gestureFingers.Remove(id);
                return;
            }

            // Joystick released — handled by ProcessJoystick already
            if (_joystickFingerId == id)
            {
                _gestureFingers.Remove(id);
                return;
            }

            // Gesture finger released
            if (_gestureFingers.TryGetValue(id, out GestureFinger gf))
            {
                Point curPos = Touch.TouchPoints.TryGetValue(id, out Point p) ? p : gf.Pos;
                float moved = Vector2.Distance(new Vector2(gf.Pos.X, gf.Pos.Y),
                                               new Vector2(curPos.X,  curPos.Y));

                if (moved <= GESTURE_MOVE_THRESH &&
                    _gestureFingers.Count == 2 &&
                    Time.Ticks - gf.DownTick <= GESTURE_TIMEOUT_MS)
                {
                    // Compute midpoint of both gesture fingers
                    Point other = gf.Pos;
                    foreach (KeyValuePair<ulong, GestureFinger> kvp in _gestureFingers)
                    {
                        if (kvp.Key != id)
                            other = kvp.Value.Pos;
                    }
                    Point mid = new Point((gf.Pos.X + other.X) / 2, (gf.Pos.Y + other.Y) / 2);
                    TryCloseGumpAt(mid);
                }

                _gestureFingers.Remove(id);
            }
        }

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

        // ------------------------------------------------------------------
        // Rendering
        // ------------------------------------------------------------------
        public override bool AddToRenderLists(RenderLists renderLists, int x, int y, ref float layerDepth)
        {
            if (!IsVisible || IsDisposed)
                return false;

            layerDepth += CHILD_LAYER_INCREMENT;
            float depth = layerDepth;

            int w = Width;
            int h = Height;
            bool inGame = World.InGame;

            Point jCenter = _joystickCenter;
            Point jThumb  = _joystickThumb;
            Point kbBtn   = _kbBtnPos;

            renderLists.AddGumpNoAtlas(batcher =>
            {
                DrawOverlay(batcher, w, h, depth, inGame, jCenter, jThumb, kbBtn);
                return true;
            });

            return true;
        }

        // ------------------------------------------------------------------
        // Layout
        // ------------------------------------------------------------------
        private void RecalculateLayout()
        {
            _joystickCenter = new Point(STICK_OUTER + BTN_GAP * 2,
                                        Height - STICK_OUTER - BTN_GAP * 2);
            _joystickThumb  = _joystickCenter;

            Touch.JoystickArea = new Rectangle(
                _joystickCenter.X - STICK_OUTER - BTN_GAP,
                _joystickCenter.Y - STICK_OUTER - BTN_GAP,
                (STICK_OUTER + BTN_GAP) * 2,
                (STICK_OUTER + BTN_GAP) * 2);

            // Keyboard button: top-right corner (preserves drag position if already set)
            if (_kbBtnPos == Point.Zero)
                _kbBtnPos = new Point(Width - KB_BTN_W - BTN_GAP, BTN_GAP);
        }

        // ------------------------------------------------------------------
        // Joystick processing
        // ------------------------------------------------------------------
        private void ProcessJoystick()
        {
            if (_joystickFingerId.HasValue)
            {
                if (!Touch.TouchPoints.ContainsKey(_joystickFingerId.Value))
                {
                    // Finger lifted – stop walking
                    _gestureFingers.Remove(_joystickFingerId.Value);
                    Touch.JoystickFingerId = null;
                    _joystickFingerId = null;
                    _joystickThumb    = _joystickCenter;
                    _lastDirection    = Direction.NONE;
                    return;
                }

                Point pos = Touch.GetPosition(_joystickFingerId.Value);

                // Clamp thumb to outer radius
                float dx   = pos.X - _joystickCenter.X;
                float dy   = pos.Y - _joystickCenter.Y;
                float dist = MathF.Sqrt(dx * dx + dy * dy);

                if (dist > STICK_OUTER)
                {
                    float scale = STICK_OUTER / dist;
                    dx *= scale;
                    dy *= scale;
                }

                _joystickThumb = new Point(_joystickCenter.X + (int)dx,
                                           _joystickCenter.Y + (int)dy);

                if (dist < STICK_DEAD || World.Player == null)
                    return;

                bool run        = dist / STICK_OUTER >= RUN_THRESH;
                Direction facing = AngleToDirection(MathF.Atan2(dy, dx));

                if (facing != _lastDirection || Time.Ticks >= _nextWalkTick)
                {
                    World.Player.Walk(facing, run);
                    _lastDirection = facing;
                    _nextWalkTick  = Time.Ticks + WALK_INTERVAL_MS;
                }
            }
            else
            {
                // Look for a finger inside the joystick area
                Rectangle stickArea = new Rectangle(
                    _joystickCenter.X - STICK_OUTER - BTN_GAP,
                    _joystickCenter.Y - STICK_OUTER - BTN_GAP,
                    (STICK_OUTER + BTN_GAP) * 2,
                    (STICK_OUTER + BTN_GAP) * 2);

                foreach (KeyValuePair<ulong, Point> kv in Touch.TouchPoints)
                {
                    if (stickArea.Contains(kv.Value))
                    {
                        _joystickFingerId      = kv.Key;
                        Touch.JoystickFingerId = kv.Key;
                        _joystickCenter        = kv.Value; // re-anchor center to touch point
                        _joystickThumb         = kv.Value;
                        // Remove from gesture tracking — joystick owns this finger now
                        _gestureFingers.Remove(kv.Key);
                        break;
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Drawing helpers
        // ------------------------------------------------------------------
        private static void DrawOverlay(UltimaBatcher2D batcher,
                                         int w, int h, float depth,
                                         bool inGame,
                                         Point jCenter, Point jThumb,
                                         Point kbBtn)
        {
            // Semi-transparent colour vectors: Vector3(hue, unused, alpha)
            // ShaderHueTranslator convention: z = alpha (1 = opaque, 0 = fully transparent)
            var dimBlue  = new Vector3(0f, 0f, 0.50f);
            var btnColor = new Vector3(0f, 0f, 0.70f);
            var thumbCol = new Vector3(0f, 0f, 0.90f);
            var lineCol  = new Vector3(0f, 0f, 0.65f);
            var textCol  = new Vector3(0f, 0f, 1.00f);

            var whiteTex = SolidColorTextureCache.GetTexture(Color.White);
            var blackTex = SolidColorTextureCache.GetTexture(Color.Black);

            // --- Floating keyboard button ---
            batcher.Draw(whiteTex,
                new Rectangle(kbBtn.X, kbBtn.Y, KB_BTN_W, KB_BTN_H),
                btnColor, depth + 0.001f);
            batcher.DrawString(Fonts.Bold, "KB",
                kbBtn.X + 10, kbBtn.Y + 6, textCol, depth + 0.002f);

            if (!inGame)
                return;

            // --- Joystick ---
            // Outer ring
            DrawFilledCircle(batcher, blackTex, whiteTex, jCenter.X, jCenter.Y, STICK_OUTER, dimBlue, depth);

            // 8 direction lines (compass rose) drawn before the thumb nub
            float[] lineAngles =
            {
                0f,
                MathF.PI / 4f,
                MathF.PI / 2f,
                3f * MathF.PI / 4f,
                MathF.PI,
                5f * MathF.PI / 4f,
                3f * MathF.PI / 2f,
                7f * MathF.PI / 4f,
            };

            var jCenterV = new Vector2(jCenter.X, jCenter.Y);
            foreach (float angle in lineAngles)
            {
                var edge = new Vector2(
                    jCenter.X + MathF.Cos(angle) * STICK_OUTER,
                    jCenter.Y + MathF.Sin(angle) * STICK_OUTER);
                batcher.DrawLine(whiteTex, jCenterV, edge, lineCol, 2f, depth + 0.001f);
            }

            // Inner thumb nub (on top of lines)
            DrawFilledCircle(batcher, blackTex, whiteTex, jThumb.X, jThumb.Y, STICK_INNER, thumbCol, depth + 0.002f);
        }

        /// <summary>
        /// Draws an approximate filled circle by drawing a full bounding square and then
        /// overdrawing the corners with a transparent (black/zero-alpha) square.
        /// </summary>
        private static void DrawFilledCircle(UltimaBatcher2D batcher,
                                              Microsoft.Xna.Framework.Graphics.Texture2D blackTex,
                                              Microsoft.Xna.Framework.Graphics.Texture2D whiteTex,
                                              int cx, int cy, int r,
                                              Vector3 color, float depth)
        {
            batcher.Draw(whiteTex, new Rectangle(cx - r, cy - r, r * 2, r * 2), color, depth);

            // Mask corners to approximate a circle (corner size ≈ r * (1 - 1/√2))
            int c = (int)(r * 0.293f);
            var zero = new Vector3(0f, 0f, 0f);

            batcher.Draw(blackTex, new Rectangle(cx - r,       cy - r,       c, c), zero, depth + 0.0005f);
            batcher.Draw(blackTex, new Rectangle(cx + r - c,   cy - r,       c, c), zero, depth + 0.0005f);
            batcher.Draw(blackTex, new Rectangle(cx - r,       cy + r - c,   c, c), zero, depth + 0.0005f);
            batcher.Draw(blackTex, new Rectangle(cx + r - c,   cy + r - c,   c, c), zero, depth + 0.0005f);
        }

        // ------------------------------------------------------------------
        // Direction mapping
        // ------------------------------------------------------------------
        /// <summary>
        /// Maps a screen-space atan2 angle to UO 8-way direction.
        /// Screen space: +X = right, +Y = down. atan2(dy, dx):
        ///   East=0, SE=π/4, South=π/2, SW=3π/4,
        ///   West=±π, NW=-3π/4, North=-π/2, NE=-π/4
        /// UO direction values: N=0, NE=1, E=2, SE=3, S=4, SW=5, W=6, NW=7
        /// </summary>
        private static Direction AngleToDirection(float radians)
        {
            // Normalise to [0, 2π)
            if (radians < 0f) radians += 2f * MathF.PI;

            // Sector 0=East at angle 0, increasing clockwise (screen coords)
            int sector = (int)((radians + MathF.PI / 8f) / (MathF.PI / 4f)) % 8;

            return sector switch
            {
                0 => Direction.East,
                1 => Direction.Down,    // SE
                2 => Direction.South,
                3 => Direction.Left,    // SW
                4 => Direction.West,
                5 => Direction.Up,      // NW
                6 => Direction.North,
                7 => Direction.Right,   // NE
                _ => Direction.North,
            };
        }
    }
}
