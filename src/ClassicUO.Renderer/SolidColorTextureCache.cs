// SPDX-License-Identifier: BSD-2-Clause

using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Generic;

namespace ClassicUO.Renderer
{
    public static class SolidColorTextureCache
    {
        private static readonly Dictionary<Color, Texture2D> _textures = new Dictionary<Color, Texture2D>();
        private static readonly HashSet<Color> _pending = new HashSet<Color>();

        private static GraphicsDevice _device;

        public static void Initialize(GraphicsDevice device)
        {
            if (_device != device)
            {
                foreach (var tex in _textures.Values)
                {
                    try { tex?.Dispose(); } catch { }
                }
                _textures.Clear();
                _pending.Clear();
            }
            _device = device;
        }

        // Safe to call from any phase. Returns null on first call (queues for creation).
        // Returns the real Texture2D on subsequent calls after FlushPendingTextures().
        public static Texture2D GetTexture(Color color)
        {
            if (_textures.TryGetValue(color, out Texture2D texture))
            {
                return texture;
            }

            _pending.Add(color);
            return null;
        }

        // Must be called during the Draw phase (GL context active).
        public static void FlushPendingTextures()
        {
            if (_pending.Count == 0 || _device == null)
            {
                return;
            }

            foreach (Color color in _pending)
            {
                if (!_textures.ContainsKey(color))
                {
                    var texture = new Texture2D(_device, 1, 1, false, SurfaceFormat.Color);
                    texture.SetData(new[] { color });
                    _textures[color] = texture;
                }
            }

            _pending.Clear();
        }
    }
}
