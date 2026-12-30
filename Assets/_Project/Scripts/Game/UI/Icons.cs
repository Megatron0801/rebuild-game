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

        /// <summary>A map pin: white, to be tinted, with a pale edge that sets it off from any ground.</summary>
        public static Sprite Pin => Draw("pin", p =>
        {
            float head = (p - new Vector2(0f, 0.22f)).magnitude - 0.74f;
            float tip = Triangle(p, new Vector2(0.5f, -0.3f), new Vector2(-0.5f, -0.3f), new Vector2(0f, -0.97f));
            float edge = Mathf.Min(head, tip);
            Color color = Color.Lerp(new Color(1.6f, 1.6f, 1.5f), new Color(0.8f, 0.8f, 0.8f), Cover(edge + 0.09f));
            color.a = Cover(edge);
            return color;
        });

        public static Sprite Pause => Draw("pause", p => Sign(Mathf.Max(Mathf.Abs(Mathf.Abs(p.x) - 0.35f) - 0.19f, Mathf.Abs(p.y) - 0.7f)));

        public static Sprite Lock => Draw("lock", p =>
        {
            float body = Mathf.Max(Mathf.Abs(p.x) - 0.58f, Mathf.Abs(p.y + 0.3f) - 0.45f);
            float bow = Mathf.Max(Mathf.Abs(new Vector2(p.x, Mathf.Max(p.y - 0.3f, 0f)).magnitude - 0.38f) - 0.1f, -p.y);
            return Sign(Mathf.Min(body, bow));
        });

        /// <summary>Points to the right.</summary>
        public static Sprite Arrow => Draw("arrow", p => Sign(Triangle(p, new Vector2(0.75f, 0f), new Vector2(-0.45f, 0.75f), new Vector2(-0.45f, -0.75f))));

        /// <summary>Marks what must not be harmed.</summary>
        public static Sprite Shield => Draw("shield", p =>
        {
            float low = Mathf.Clamp01(-p.y / 0.9f);
            return Sign(Mathf.Max(Mathf.Abs(p.x) - 0.68f * (1f - low * low), Mathf.Abs(p.y) - 0.86f));
        });

        public static Sprite Check => Draw("check", p => Sign(Mathf.Min(Segment(p, new Vector2(-0.6f, 0f), new Vector2(-0.15f, -0.45f)), Segment(p, new Vector2(-0.15f, -0.45f), new Vector2(0.65f, 0.5f))) - 0.14f));

        /// <summary>The sign of a kind of work: shovel, wrecking ball, drop or lightning.</summary>
        public static Sprite For(WorkKind work) => Draw("work" + work, p =>
        {
            switch (work)
            {
                case WorkKind.Clearing: // A shovel, leaning.
                    var q = new Vector2(p.x - p.y, p.x + p.y) * 0.7071f;
                    float handle = Segment(q, new Vector2(0f, -0.1f), new Vector2(0f, 0.8f)) - 0.085f;
                    float grip = Segment(q, new Vector2(-0.24f, 0.82f), new Vector2(0.24f, 0.82f)) - 0.09f;
                    float along = Mathf.Clamp01((q.y + 0.95f) / 0.5f);
                    float blade = Mathf.Max(Mathf.Abs(q.x) - 0.4f * Mathf.Sqrt(along), Mathf.Abs(q.y + 0.52f) - 0.43f);
                    return Sign(Mathf.Min(blade, Mathf.Min(handle, grip)));
                case WorkKind.Demolition: // A ball on its chain.
                    return Sign(Mathf.Min((p - new Vector2(-0.15f, -0.3f)).magnitude - 0.5f, Segment(p, new Vector2(0f, 0.1f), new Vector2(0.45f, 0.85f)) - 0.08f));
                case WorkKind.Water:
                    float r = 0.52f, y = p.y + 0.28f;
                    float drop = y < 0.2f ? new Vector2(p.x, y).magnitude - r : Mathf.Abs(p.x) - Mathf.Lerp(0.48f, 0f, (y - 0.2f) / 0.98f);
                    return Sign(drop * 0.9f);
                default: // Two triangles of a bolt.
                    return Sign(Mathf.Min(Triangle(p, new Vector2(0.25f, 0.9f), new Vector2(-0.55f, -0.12f), new Vector2(0.12f, -0.12f)), Triangle(p, new Vector2(-0.25f, -0.9f), new Vector2(0.55f, 0.12f), new Vector2(-0.12f, 0.12f))));
            }
        });

        /// <summary>A card's face: cream paper in a wooden frame.</summary>
        public static Sprite Paper => Draw("paper", p =>
        {
            float edge = Rounded(p);
            Color color = Color.Lerp(Color.Lerp(Ui.Wood, Props.Hex(0x7C5230), Cover(edge + 0.045f) > 0.5f ? 0f : 1f), Ui.Cream, Cover(edge + 0.13f));
            color.a = Cover(edge);
            return color;
        }, 32f);

        /// <summary>A button's face: white, to be tinted, with a darker lip below.</summary>
        public static Sprite Button => Draw("button", p =>
        {
            float shade = Mathf.Lerp(0.74f, 1f, Cover(Rounded(p + new Vector2(0f, -0.14f)) + 0.0f));
            return new Color(shade, shade, shade, Cover(Rounded(p)));
        }, 32f);

        public static Sprite Pill => Draw("pill", p => new Color(1f, 1f, 1f, Cover(p.magnitude - 0.97f)), 47f);

        private static float Rounded(Vector2 p) => new Vector2(Mathf.Max(Mathf.Abs(p.x) - 0.4f, 0f), Mathf.Max(Mathf.Abs(p.y) - 0.4f, 0f)).magnitude - 0.58f;

        private static Color Sign(float distance) => new Color(1f, 1f, 1f, Cover(distance));

        private static float Segment(Vector2 p, Vector2 a, Vector2 b) => (p - a - (b - a) * Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude)).magnitude;

        private static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            // The corners run anticlockwise, so the outside is on the right of every edge.
            float Side(Vector2 from, Vector2 to)
            {
                Vector2 along = (to - from).normalized;
                return (p.x - from.x) * along.y - (p.y - from.y) * along.x;
            }
            return Mathf.Max(Side(a, b), Side(b, c), Side(c, a));
        }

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
