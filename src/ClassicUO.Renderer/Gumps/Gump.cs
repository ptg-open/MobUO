using ClassicUO.Assets;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Generic;

namespace ClassicUO.Renderer.Gumps
{
    public sealed class Gump
    {
        private readonly TextureAtlas _atlas;
        private readonly SpriteInfo[] _spriteInfos;
        private readonly PixelPicker _picker = new PixelPicker();
        private readonly GumpsLoader _gumpsLoader;

        private struct PendingGump
        {
            public uint Idx;
            public uint[] Pixels;
            public int Width;
            public int Height;
        }
        private readonly Queue<PendingGump> _pendingUploads = new Queue<PendingGump>();

        public Gump(GumpsLoader gumpsLoader, GraphicsDevice device)
        {
            _gumpsLoader = gumpsLoader;
            _atlas = new TextureAtlas(device, 4096, 4096, SurfaceFormat.Color);
            _spriteInfos = new SpriteInfo[gumpsLoader.File.Entries.Length];
        }

        public ref readonly SpriteInfo GetGump(uint idx)
        {
            if (idx >= _spriteInfos.Length)
                return ref SpriteInfo.Empty;

            ref var spriteInfo = ref _spriteInfos[idx];

            if (spriteInfo.Texture == null && !spriteInfo.Pending)
            {
                var gumpInfo = _gumpsLoader.GetGump(idx);
                if (!gumpInfo.Pixels.IsEmpty)
                {
                    // CPU-only operations — safe to call from any context
                    _picker.Set(idx, gumpInfo.Width, gumpInfo.Height, gumpInfo.Pixels);

                    // Pre-fill dimensions so callers get correct Width/Height before GPU upload
                    spriteInfo.UV = new Rectangle(0, 0, gumpInfo.Width, gumpInfo.Height);
                    spriteInfo.Pending = true;

                    _pendingUploads.Enqueue(new PendingGump
                    {
                        Idx    = idx,
                        Pixels = gumpInfo.Pixels.ToArray(),
                        Width  = gumpInfo.Width,
                        Height = gumpInfo.Height,
                    });
                }
                // else: graphic doesn't exist — Texture stays null, Pending stays false
            }

            return ref spriteInfo;
        }

        // Must be called at the start of each Draw() before any rendering.
        public void FlushPendingUploads()
        {
            while (_pendingUploads.Count > 0)
            {
                var p = _pendingUploads.Dequeue();
                ref var si = ref _spriteInfos[p.Idx];
                si.Texture = _atlas.AddSprite(p.Pixels, p.Width, p.Height, out si.UV);
                si.Pending = false;
            }
        }

        public bool PixelCheck(uint idx, int x, int y) => _picker.Get(idx, x, y);
    }
}
