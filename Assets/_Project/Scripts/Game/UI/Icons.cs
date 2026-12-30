using System;
using System.Collections.Generic;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Draws the interface's sprites once. Each material has its own shape, so colour is never the only clue.</summary>
    public static class Icons
    {
        private const int Size = 96;
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>White badge with the material's sign: log, nut, pane or block.</summary>
        public static Sprite For(MaterialKind kind) => Draw("kind" + kind, p =>
        {
            Color badge = Color.white;
            Color sign = Color.Lerp(Props.ColorOf(kind), Color.black, 0.3f);
            float mark;
            switch (kind)
            {
                case MaterialKind.Wood: // Rings of a log.
                    float r = p.magnitude;
                    mark = Mathf.Min(Mathf.Abs(r - 0.56f) - 0.09f, Mathf.Abs(r - 0.28f) - 0.07f);
                    break;
                case MaterialKind.Metal: // Hexagonal nut.
                    mark = Mathf.Max(Polygon(p, 6, 0.6f), 0.26f - p.magnitude);
                    break;
                case MaterialKind.Glass: // Diamond with a shine.
                    mark = Mathf.Max(Mathf.Abs(p.x) + Mathf.Abs(p.y) - 0.68f, 0.07f - Mathf.Abs(p.x - p.y + 0.18f));
                    break;
                default: // Three stacked blocks.
                    float lower = Mathf.Max(Mathf.Abs(Mathf.Abs(p.x) - 0.31f) - 0.26f, Mathf.Abs(p.y + 0.27f) - 0.23f);
                    mark = Mathf.Min(lower, Mathf.Max(Mathf.Abs(p.x) - 0.33f, Mathf.Abs(p.y - 0.27f) - 0.23f));
                    break;
            }
            Color color = Color.Lerp(badge, sign, Cover(mark));
            color.a = Cover(p.magnitude - 0.95f);
            return color;
        });

        public static Sprite Coin => Draw("coin", p =>
        {
            float r = p.magnitude;
            Color color = Color.Lerp(Props.Hex(0xFFD15C), Props.Hex(0xD9962A), Cover(Mathf.Abs(r - 0.68f) - 0.08f));
            color.a = Cover(r - 0.92f);
            return color;
        });

        public static Sprite Star => Draw("star", p =>
        {
            float angle = Mathf.Repeat(Mathf.Atan2(p.x, p.y) + Mathf.PI / 5f, Mathf.PI * 2f / 5f) - Mathf.PI / 5f;
            var q = new Vector2(Mathf.Abs(Mathf.Sin(angle)), Mathf.Cos(angle)) * p.magnitude;
            // The edge from the outer point to the inner notch.
            Vector2 tip = new Vector2(0f, 0.95f), notch = new Vector2(Mathf.Sin(Mathf.PI / 5f), Mathf.Cos(Mathf.PI / 5f)) * 0.45f;
            Vector2 edge = (notch - tip).normalized;
            float distance = (q.x - tip.x) * -edge.y + (q.y - tip.y) * edge.x;
            return new Color(1f, 1f, 1f, Cover(distance));
        });

        public static Sprite Disc => Draw("disc", p => new Color(1f, 1f, 1f, Cover(p.magnitude - 0.95f)));

        public static Sprite Gear => Draw("gear", p =>
        {
            float teeth = Mathf.Cos(Mathf.Atan2(p.y, p.x) * 8f) > 0f ? 0.9f : 0.7f;
            return new Color(1f, 1f, 1f, Cover(Mathf.Max(p.magnitude - teeth, 0.32f - p.magnitude)));
        });

        /// <summary>Rounded rectangle that stretches without distorting its corners.</summary>
        public static Sprite Panel => Draw("panel", p =>
        {
            var q = new Vector2(Mathf.Max(Mathf.Abs(p.x) - 0.4f, 0f), Mathf.Max(Mathf.Abs(p.y) - 0.4f, 0f));
            return new Color(1f, 1f, 1f, Cover(q.magnitude - 0.58f));
        }, 32f);

        private static float Polygon(Vector2 p, int sides, float radius)
        {
            float sector = Mathf.PI * 2f / sides;
            float angle = Mathf.Repeat(Mathf.Atan2(p.y, p.x), sector) - sector / 2f;
            return p.magnitude * Mathf.Cos(angle) - radius;
        }

        /// <summary>Coverage of a pixel at a signed distance from an edge.</summary>
        private static float Cover(float distance) => Mathf.Clamp01(0.5f - distance * Size * 0.5f);

        private static Sprite Draw(string key, Func<Vector2, Color> shade, float border = 0f)
        {
            // Unity destroys the sprites when play mode ends; the cache must notice.
            if (Cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = key, wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                    pixels[y * Size + x] = shade(new Vector2((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f));
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, Size, Size), Vector2.one * 0.5f, Size, 0, SpriteMeshType.FullRect, Vector4.one * border);
            Cache[key] = sprite;
            return sprite;
        }
    }
}
