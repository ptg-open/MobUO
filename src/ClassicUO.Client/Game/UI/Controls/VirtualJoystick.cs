// SPDX-License-Identifier: BSD-2-Clause
#if IOS || ANDROID

using ClassicUO.Game.Data;
using ClassicUO.Game.Managers;
using ClassicUO.Game.Scenes;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;

namespace ClassicUO.Game.UI.Controls
{
    /// <summary>
    /// An analog virtual joystick that reads multi-touch finger data via the
    /// <see cref="Touch"/> static class and issues walk commands to the player.
    /// Add as a child of MobileOverlayGump; call <see cref="SetCenter"/> from the
    /// parent's layout pass to position it.
    /// </summary>
    internal sealed class VirtualJoystick : Control
    {
        // --- layout constants ---
        private const float OUTER_RADIUS_R = 0.45f;
        private const float INNER_RADIUS_R = 0.18f;
        private const float DEAD_ZONE_R    = 0.064f;
        private const float RUN_THRESH     = 0.65f;
        private const uint WALK_MS      = 100;
	public int Length;

        // --- state ---
        private readonly World _world;
        private ulong?    _fingerId;
        private Point     _center;
        private Point     _thumb;
        private Direction _lastDir = Direction.NONE;
        private uint      _nextWalkTick;

        public VirtualJoystick(World world, int length)
        {
            _world           = world;
            AcceptMouseInput = false; // finger tracking done directly via Touch
	    Length = length;
        }

        /// <summary>
        /// When false the joystick does not process input or render (e.g. on login screen).
        /// Set each frame by the parent gump based on <c>World.InGame</c>.
        /// </summary>
        public bool IsActive { get; set; }

        /// <summary>
        /// Repositions the joystick center and updates <see cref="Touch.JoystickArea"/>.
        /// Call from <c>RecalculateLayout</c> in the parent gump.
        /// </summary>
        public void SetCenter(int cx, int cy)
        {
            _center = new Point(cx, cy);
            _thumb  = _center;
	    int half_length = Length / 2;
            X      = cx - half_length;
            Y      = cy - half_length;
            Width  = Length;
            Height = Length;
            Touch.JoystickArea = new Rectangle(
                X,
                Y,
                Width,
                Height);
        }

        // ------------------------------------------------------------------
        // Update
        // ------------------------------------------------------------------
        public override void Update()
        {
            base.Update();

            if (!IsActive)
            {
                if (_fingerId.HasValue)
                {
                    Touch.JoystickFingerId = null;
                    _fingerId = null;
                    _thumb    = _center;
                    _lastDir  = Direction.NONE;
                }
                return;
            }

            ProcessJoystick();
        }

        // ------------------------------------------------------------------
        // Joystick processing
        // ------------------------------------------------------------------
        private void ProcessJoystick()
        {
            if (_fingerId.HasValue)
            {
                if (!Touch.TouchPoints.ContainsKey(_fingerId.Value))
                {
                    // Finger lifted — stop walking
                    Touch.JoystickFingerId = null;
                    _fingerId = null;
                    _thumb    = _center;
                    _lastDir  = Direction.NONE;
                    return;
                }

                Point pos = Touch.GetPosition(_fingerId.Value);

                float dx   = pos.X - _center.X;
                float dy   = pos.Y - _center.Y;
                float dist = MathF.Sqrt(dx * dx + dy * dy);

		int outer_radius = (int)(Length * OUTER_RADIUS_R);
                if (dist > outer_radius)
                {
                    float scale = outer_radius / dist;
                    dx *= scale;
                    dy *= scale;
                }

                _thumb = new Point(_center.X + (int)dx, _center.Y + (int)dy);
		int dead_zone = (int)(Length * DEAD_ZONE_R);
                if (dist < dead_zone || _world.Player == null)
                    return;

                bool      run    = dist / outer_radius >= RUN_THRESH;
                Direction facing = AngleToDirection(MathF.Atan2(dy, dx));

                if (facing != _lastDir || Time.Ticks >= _nextWalkTick)
                {
                    _world.Player.Walk(facing, run);
                    _lastDir      = facing;
                    _nextWalkTick = Time.Ticks + WALK_MS;
                }
            }
            else
            {
		int half_length = Length / 2;
                // Look for a finger inside the joystick area
                Rectangle stickArea = new Rectangle(
                    _center.X - half_length,
                    _center.Y - half_length,
                    Length,
                    Length);

                foreach (KeyValuePair<ulong, Point> kv in Touch.TouchPoints)
                {
                    if (stickArea.Contains(kv.Value))
                    {
                        _fingerId              = kv.Key;
                        Touch.JoystickFingerId = kv.Key;
                        _center                = kv.Value; // re-anchor to touch point
                        _thumb                 = kv.Value;
                        break;
                    }
                }
            }
        }

        // ------------------------------------------------------------------
        // Rendering
        // ------------------------------------------------------------------
        public override bool AddToRenderLists(RenderLists renderLists, int x, int y, ref float layerDepth)
        {
            if (!IsActive)
                return false;

            layerDepth += CHILD_LAYER_INCREMENT;
            float depth   = layerDepth;
            Point jCenter = _center;
            Point jThumb  = _thumb;

            renderLists.AddGumpNoAtlas(batcher =>
            {
                var whiteTex = SolidColorTextureCache.GetTexture(Color.White);
                var blackTex = SolidColorTextureCache.GetTexture(Color.Black);
                if (whiteTex == null || blackTex == null)
                    return false;

                var dimBlue = new Vector3(0f, 0f, 0.50f);
                var thumbCol = new Vector3(0f, 0f, 0.90f);
                var lineCol  = new Vector3(0f, 0f, 0.65f);

                // Outer ring
		int outer_radius = (int)(Length * OUTER_RADIUS_R);
                DrawFilledCircle(batcher, blackTex, whiteTex,
                    jCenter.X, jCenter.Y, outer_radius, dimBlue, depth);

                // 8-direction compass lines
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
                        jCenter.X + MathF.Cos(angle) * outer_radius,
                        jCenter.Y + MathF.Sin(angle) * outer_radius);
                    batcher.DrawLine(whiteTex, jCenterV, edge, lineCol, 2f, depth + 0.001f);
                }

                // Thumb nub
		int inner_radius = (int)(Length * INNER_RADIUS_R);
                DrawFilledCircle(batcher, blackTex, whiteTex,
                    jThumb.X, jThumb.Y, inner_radius, thumbCol, depth + 0.002f);

                return true;
            });

            return true;
        }

        // ------------------------------------------------------------------
        // Helpers
        // ------------------------------------------------------------------

        /// <summary>
        /// Maps a screen-space atan2 angle to UO 8-way direction.
        /// Screen space: +X right, +Y down.
        /// </summary>
        private static Direction AngleToDirection(float radians)
        {
            if (radians < 0f) radians += 2f * MathF.PI;
            int sector = (int)((radians + MathF.PI / 8f) / (MathF.PI / 4f)) % 8;
            return sector switch
            {
                0 => Direction.East,
                1 => Direction.Down,
                2 => Direction.South,
                3 => Direction.Left,
                4 => Direction.West,
                5 => Direction.Up,
                6 => Direction.North,
                7 => Direction.Right,
                _ => Direction.North,
            };
        }

        /// <summary>
        /// Approximate filled circle: square body with masked corners.
        /// </summary>
        private static void DrawFilledCircle(
            UltimaBatcher2D batcher,
            Microsoft.Xna.Framework.Graphics.Texture2D blackTex,
            Microsoft.Xna.Framework.Graphics.Texture2D whiteTex,
            int cx, int cy, int r,
            Vector3 color, float depth)
        {
            batcher.Draw(whiteTex, new Rectangle(cx - r, cy - r, r * 2, r * 2), color, depth);

            int c    = (int)(r * 0.293f);
            var zero = new Vector3(0f, 0f, 0f);
            batcher.Draw(blackTex, new Rectangle(cx - r,     cy - r,     c, c), zero, depth + 0.0005f);
            batcher.Draw(blackTex, new Rectangle(cx + r - c, cy - r,     c, c), zero, depth + 0.0005f);
            batcher.Draw(blackTex, new Rectangle(cx - r,     cy + r - c, c, c), zero, depth + 0.0005f);
            batcher.Draw(blackTex, new Rectangle(cx + r - c, cy + r - c, c, c), zero, depth + 0.0005f);
        }
    }
}
#endif // IOS || ANDROID
