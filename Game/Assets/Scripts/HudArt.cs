using System;
using UnityEngine;
using UnityEngine.UI;

namespace Runner.Game
{
    /// <summary>
    /// The shapes the interface is made of, drawn once at the start: storm-glass panels with two corners cut off
    /// like a splinter, their thin edges and their glow, and the little pictures. They all lie in one texture, so
    /// they can be drawn together. Everything is white here; the interface gives it its colour.
    /// </summary>
    public sealed class HudArt
    {
        /// <summary>One kind of panel. The glow reaches "Spill" beyond the edge.</summary>
        public struct Slab
        {
            public Sprite Fill, Line, Glow;
            public float Spill;
        }

        public readonly Slab Card, Button, Bar, Pill;
        public readonly Sprite Hair, Bolt, Cloud, Eyes, Storm, Arrow, Tick, Tail, Halo, Fade, Arc, Mist;

        private const int Wide = 1024, High = 512;
        private readonly Color32[] _pixels = new Color32[Wide * High];
        private readonly Texture2D _sheet = new Texture2D(Wide, High, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, mipMapBias = -0.5f };
        private int _x, _y, _tallest;

        // Corners of the little pictures, clockwise, from -1 to 1 each way.
        private static readonly float[] BoltTop = { 0.0f, 0.95f, 0.5f, 0.95f, 0.2f, 0.05f, -0.4f, 0.05f }, BoltTip = { -0.1f, 0.25f, 0.5f, 0.25f, -0.3f, -0.95f };
        private static readonly float[] SmallTop = { -0.02f, -0.02f, 0.28f, -0.02f, 0.10f, -0.46f, -0.24f, -0.46f }, SmallTip = { -0.06f, -0.36f, 0.26f, -0.36f, -0.16f, -0.98f };
        private static readonly float[] Head = { 0f, 0.92f, 0.78f, 0.10f, -0.78f, 0.10f };
        private static readonly float[] TickShort = { -0.85f, 0.05f, -0.60f, 0.30f, -0.12f, -0.18f, -0.22f, -0.62f }, TickLong = { -0.38f, -0.44f, 0.62f, 0.72f, 0.88f, 0.48f, -0.16f, -0.68f };
        private static readonly float[] LeftEye = { -0.52f, 0.16f, -0.10f, -0.10f, -0.20f, -0.22f, -0.42f, -0.18f }, RightEye = { 0.52f, 0.16f, 0.42f, -0.18f, 0.20f, -0.22f, 0.10f, -0.10f };
        private static readonly float[] Point = { -0.95f, 0f, 1f, 0.95f, 1f, -0.95f };
        private static readonly float[] Jag = { 0.5f, 0.62f, 0.3f, 0.78f, 0.42f, 0.2f, 0.55f, 0.3f, 0.7f, 0.36f, 0.6f, 0.18f, 0.52f, 0.74f, 0.44f, 0.66f, 0.5f };

        public HudArt()
        {
            // Empty places are white too, so edges stay clean when the shapes are drawn small.
            for (int i = 0; i < _pixels.Length; i++) _pixels[i] = new Color32(255, 255, 255, 0);
            Card = Panel(38f, 10f, 40);
            Button = Panel(24f, 7f, 34);
            Bar = Panel(9f, 3f, 24);
            Pill = Panel(0f, 30f, 0);
            Hair = Shape(16, 16, 200f, 6, (x, y) => Mathf.Clamp01(0.5f - Box(x, y, 8f, 8f, 0f, 5f)));

            Bolt = Picture(96, p => Inside(p, BoltTop) || Inside(p, BoltTip));
            Cloud = Picture(96, p => Puff(p, 0f));
            Eyes = Picture(96, p => Inside(p, LeftEye) || Inside(p, RightEye));
            Storm = Picture(96, p => Puff(p, 0.36f) && !(p.y < 0.1f && p.x > -0.36f && p.x < 0.38f) || Inside(p, SmallTop) || Inside(p, SmallTip));
            Arrow = Picture(128, p => Inside(p, Head) || Mathf.Abs(p.x) < 0.27f && p.y < 0.14f && p.y > -0.85f);
            Tick = Picture(64, p => Inside(p, TickShort) || Inside(p, TickLong));
            Tail = Picture(48, p => Inside(p, Point));

            Halo = Shape(128, 128, 100f, 0, (x, y) => { float far = Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y) / 63f); return far * far * (3f - 2f * far); });
            Fade = Shape(128, 8, 100f, 0, (x, y) => Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(x) / 63f), 1.4f));
            // A thread of lightning, to lie along the full bar.
            Arc = Shape(256, 40, 100f, 0, (x, y) =>
            {
                float along = (x + 128f) / 256f * (Jag.Length - 1);
                int i = Mathf.Clamp((int)along, 0, Jag.Length - 2);
                float middle = (Mathf.Lerp(Jag[i], Jag[i + 1], along - i) - 0.5f) * 40f, steep = (Jag[i + 1] - Jag[i]) * 40f / (256f / (Jag.Length - 1));
                float off = Mathf.Abs(y - middle) / Mathf.Sqrt(1f + steep * steep);
                return Mathf.Clamp01(Mathf.Clamp01(2.1f - off) + 0.35f * Mathf.Exp(-off * 0.35f)) * Mathf.Clamp01((128f - Mathf.Abs(x)) / 26f);
            });
            _sheet.SetPixels32(_pixels);
            _sheet.Apply(true, true);
            Mist = Clouded();
        }

        /// <summary>The distance to the edge of a box whose upper left and lower right corners are cut off. Below 0 is inside.</summary>
        private static float Box(float x, float y, float halfWide, float halfHigh, float cut, float round)
        {
            float qx = Mathf.Abs(x) - halfWide + round, qy = Mathf.Abs(y) - halfHigh + round;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            float box = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - round;
            return cut <= 0f ? box : Mathf.Max(box, (Mathf.Abs(y - x) - (halfWide + halfHigh - cut)) * 0.7071f);
        }

        /// <summary>Body, edge and glow of one kind of panel. Sizes are in the interface's own units.</summary>
        private Slab Panel(float cut, float round, int spill)
        {
            var slab = new Slab { Spill = spill };
            float corner = Mathf.Max(cut, round) + 3f, half = corner + 2f;
            int size = Mathf.CeilToInt(half * 4f);
            slab.Fill = Shape(size, size, 200f, corner * 2f, (x, y) => Mathf.Clamp01(0.5f - Box(x, y, half * 2f, half * 2f, cut * 2f, round * 2f)));
            slab.Line = Shape(size, size, 200f, corner * 2f, (x, y) =>
            {
                float d = Box(x, y, half * 2f, half * 2f, cut * 2f, round * 2f);
                return Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + 5.5f);       // two and a half units: a hair over one point on a phone
            });
            if (spill == 0) return slab;
            int wide = Mathf.CeilToInt((half + spill) * 2f);
            slab.Glow = Shape(wide, wide, 100f, corner + spill, (x, y) =>
            {
                float d = Box(x, y, half, half, cut, round), near = Mathf.Clamp01(1f - (d > 0f ? d / spill : -d / (spill * 0.6f)));
                return near * near * (d > 0f ? 0.9f : 0.45f);
            });
            return slab;
        }

        private Sprite Picture(int size, Func<Vector2, bool> inside)
        {
            Func<float, float, int, bool> at = (x, y, k) => inside(new Vector2((x + (k % 4 - 1.5f) / 4f) / size * 2f, (y + (k / 4 - 1.5f) / 4f) / size * 2f));
            return Shape(size, size, 100f, 0, (x, y) =>
            {
                // Most places are wholly inside or outside, and their corners tell.
                bool first = at(x, y, 0);
                if (at(x, y, 3) == first && at(x, y, 12) == first && at(x, y, 15) == first) return first ? 1f : 0f;
                int hit = 0;
                for (int k = 0; k < 16; k++) if (at(x, y, k)) hit++;
                return hit / 16f;
            });
        }

        /// <summary>Draws one shape into the sheet. The rule gets the distance from the middle, in pixels, and says how solid it is there.</summary>
        private Sprite Shape(int wide, int high, float perUnit, float border, Func<float, float, float> solid)
        {
            const int apart = 6;        // room, so that smaller versions of the sheet do not run into each other
            if (_x + wide + apart > Wide) { _x = 0; _y += _tallest + apart; _tallest = 0; }
            if (_y + high > High) throw new InvalidOperationException("The interface's sheet of shapes is full");
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++)
                    _pixels[(_y + y) * Wide + _x + x] = new Color32(255, 255, 255, (byte)(255f * solid(x + 0.5f - wide * 0.5f, y + 0.5f - high * 0.5f)));
            var sprite = Sprite.Create(_sheet, new Rect(_x, _y, wide, high), new Vector2(0.5f, 0.5f), perUnit, 0, SpriteMeshType.FullRect, Vector4.one * border);
            _x += wide + apart;
            _tallest = Mathf.Max(_tallest, high);
            return sprite;
        }

        /// <summary>Soft drifting mist with a little grain: what makes the panels look like frosted glass. Fades out before the edge.</summary>
        private static Sprite Clouded()
        {
            const int wide = 256, high = 192;
            var pixels = new Color32[wide * high];
            var grain = new System.Random(7);
            for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++)
                {
                    float u = x / (float)wide, v = y / (float)high;
                    float mist = 0.60f * Mathf.PerlinNoise(u * 3.1f + 5f, v * 4.2f + 9f) + 0.28f * Mathf.PerlinNoise(u * 7.3f + 31f, v * 9.1f + 3f) + 0.12f * Mathf.PerlinNoise(u * 17f + 2f, v * 19f + 41f);
                    mist = Mathf.Clamp01((mist - 0.30f) * 1.9f) * (0.45f + 0.55f * v) + 0.10f * (float)(grain.NextDouble() - 0.5);
                    float edge = Mathf.Clamp01(Mathf.Min(u, 1f - u) * 7f) * Mathf.Clamp01(Mathf.Min(v, 1f - v) * 6f);
                    pixels[y * wide + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(mist * edge)));
                }
            var texture = new Texture2D(wide, high, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, wide, high), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static bool Puff(Vector2 p, float up)
        {
            p.y -= up;
            return Near(p, 0f, 0.12f, 0.52f) || Near(p, -0.52f, -0.16f, 0.38f) || Near(p, 0.52f, -0.14f, 0.4f) || Mathf.Abs(p.x) < 0.55f && p.y < 0f && p.y > -0.53f;
        }

        private static bool Near(Vector2 p, float x, float y, float radius) { return (p.x - x) * (p.x - x) + (p.y - y) * (p.y - y) < radius * radius; }

        private static bool Inside(Vector2 p, float[] corners)
        {
            for (int i = 0; i < corners.Length; i += 2)
            {
                int j = (i + 2) % corners.Length;
                float dx = corners[j] - corners[i], dy = corners[j + 1] - corners[i + 1];
                if (dx * (p.y - corners[i + 1]) - dy * (p.x - corners[i]) > 0f) return false;
            }
            return true;
        }
    }

    /// <summary>Colours the top and bottom differently: of each letter, or of a whole shape.</summary>
    public sealed class TwoTone : BaseMeshEffect
    {
        public Color Top = Color.white, Bottom = Color.white;
        public bool Letters;

        public override void ModifyMesh(VertexHelper helper)
        {
            var v = new UIVertex();
            float low = float.MaxValue, high = float.MinValue;
            if (!Letters)
                for (int i = 0; i < helper.currentVertCount; i++)
                {
                    helper.PopulateUIVertex(ref v, i);
                    low = Mathf.Min(low, v.position.y);
                    high = Mathf.Max(high, v.position.y);
                }
            for (int i = 0; i < helper.currentVertCount; i++)
            {
                helper.PopulateUIVertex(ref v, i);
                // Each letter has four corners; the first two are the upper ones.
                Color c = Letters ? (i % 4 < 2 ? Top : Bottom) : Color.Lerp(Bottom, Top, (v.position.y - low) / Mathf.Max(0.001f, high - low));
                v.color = c * v.color;
                helper.SetUIVertex(v, i);
            }
        }
    }
}
