// SPDX-License-Identifier: BSD-2-Clause
#if IOS || ANDROID

using ClassicUO.Game.Scenes;
using ClassicUO.Input;
using ClassicUO.Renderer;
using Microsoft.Xna.Framework;
using System;

namespace ClassicUO.Game.UI.Controls
{
    /// <summary>
    /// A self-drawing labeled button for the mobile overlay.
    /// Draws using <see cref="SolidColorTextureCache"/> (no UO art required).
    /// Optionally draggable — the KB toggle button uses this to let the user
    /// reposition it anywhere on screen.
    /// </summary>
    internal sealed class ButtonMobileOverlay : Control
    {
        private const int DRAG_THRESH = 10;

        private readonly string _label;
        private readonly Action _onTap;
        private bool  _pressed;
        private Point _downPos;

        public ButtonMobileOverlay(int w, int h, string label, Action onTap, bool draggable = false)
        {
            Width            = w;
            Height           = h;
            _label           = label;
            _onTap           = onTap;
            IsDraggable      = draggable;
            AcceptMouseInput = true;
            CanMove          = false;
        }

        /// <summary>Whether this button can be repositioned by dragging.</summary>
        public bool IsDraggable { get; }

        /// <summary>True once the user has dragged the button at least once.</summary>
        public bool HasBeenDragged { get; private set; }

        // ------------------------------------------------------------------
        // Input
        // ------------------------------------------------------------------
        protected override void OnMouseDown(int x, int y, MouseButtonType button)
        {
            if (button == MouseButtonType.Left)
            {
                _pressed = true;
                _downPos = ClassicUO.Input.Mouse.Position;
            }
        }

        protected override void OnMouseUp(int x, int y, MouseButtonType button)
        {
            if (button != MouseButtonType.Left || !_pressed)
                return;

            _pressed = false;

            var   delta = ClassicUO.Input.Mouse.Position - _downPos;
            float dist  = MathF.Sqrt(delta.X * delta.X + delta.Y * delta.Y);

            // Fire tap only if the finger didn't move far enough to count as a drag.
            if (!IsDraggable || dist <= DRAG_THRESH)
                _onTap?.Invoke();
        }

        // ------------------------------------------------------------------
        // Update — drag repositioning
        // ------------------------------------------------------------------
        public override void Update()
        {
            base.Update();

            if (!IsDraggable || !_pressed)
                return;

            var   pos = ClassicUO.Input.Mouse.Position;
            float dx  = pos.X - _downPos.X;
            float dy  = pos.Y - _downPos.Y;

            if (MathF.Sqrt(dx * dx + dy * dy) > DRAG_THRESH)
            {
                HasBeenDragged = true;

                int maxX = (Parent != null ? Parent.Width  : Width)  - Width;
                int maxY = (Parent != null ? Parent.Height : Height) - Height;
                X = Math.Clamp(pos.X - Width  / 2, 0, maxX);
                Y = Math.Clamp(pos.Y - Height / 2, 0, maxY);
            }
        }

        // ------------------------------------------------------------------
        // Rendering
        // ------------------------------------------------------------------
        public override bool AddToRenderLists(RenderLists renderLists, int x, int y, ref float layerDepth)
        {
            layerDepth += CHILD_LAYER_INCREMENT;
            float depth = layerDepth;
            int   w     = Width;
            int   h     = Height;
            string lbl  = _label;

            renderLists.AddGumpNoAtlas(batcher =>
            {
                var whiteTex = SolidColorTextureCache.GetTexture(Color.White);
                if (whiteTex == null)
                    return false;

                var btnColor = new Vector3(0f, 0f, 0.70f);
                var textCol  = new Vector3(0f, 0f, 1.00f);

                batcher.Draw(whiteTex, new Rectangle(x, y, w, h), btnColor, depth);
                batcher.DrawString(Fonts.Bold, lbl, x + (int)(w*0.25), y + (int)(h*0.25), textCol, depth + 0.001f);

                return true;
            });

            return true;
        }
    }
}
#endif // IOS || ANDROID
