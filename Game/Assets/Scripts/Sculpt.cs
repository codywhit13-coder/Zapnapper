using System;
using System.Collections.Generic;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// Builds one coloured mesh out of simple solids. Every model in the game is
    /// made with this, apart from the thief and the cloud (see Art/make_models.py).
    /// </summary>
    public sealed class Sculpt
    {
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _triangles = new List<int>();

        private Matrix4x4 _place = Matrix4x4.identity;
        private Color _color = Color.white;
        private readonly List<Vector3> _uvs = new List<Vector3>();
        private Of _stuff;
        private float _slide;

        /// <summary>What a surface is made of. The numbers match "Stuff" in Painted.shader.</summary>
        public enum Of { Plain, Stone, Boards, Slates, Plaster, Rock, Canvas, Planks, Cloth, Iron, Road, Boulder, Sail }

        /// <summary>Material of what comes next.</summary>
        public Sculpt Stuff(Of stuff) { _stuff = stuff; return this; }

        /// <summary>Where along the pattern of the road what comes next begins, in metres.</summary>
        public Sculpt Slide(float metres) { _slide = metres; return this; }

        /// <summary>Colour of what comes next. Glow 1 = shines by itself.</summary>
        public Sculpt Paint(Color color, float glow = 0f)
        {
            _color = new Color(color.r, color.g, color.b, glow);
            return this;
        }

        /// <summary>Where the next solids go, relative to the model's origin.</summary>
        public Sculpt At(float x, float y, float z, float turnX = 0f, float turnY = 0f, float turnZ = 0f, float scale = 1f)
        {
            _place = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(turnX, turnY, turnZ), Vector3.one * scale);
            return this;
        }

        public Matrix4x4 Place { get { return _place; } set { _place = value; } }

        // ------------------------------------------------------------ faces

        /// <summary>One flat triangle that faces away from "inside".</summary>
        private void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            Vector3 face = Vector3.Cross(b - a, c - a).normalized;
            Vector3 ua = Lie(a, face), ub = Lie(b, face), uc = Lie(c, face);
            a = _place.MultiplyPoint3x4(a);
            b = _place.MultiplyPoint3x4(b);
            c = _place.MultiplyPoint3x4(c);
            inside = _place.MultiplyPoint3x4(inside);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            if (Vector3.Dot(n, (a + b + c) / 3f - inside) < 0f) { Vector3 t = b; b = c; c = t; t = ub; ub = uc; uc = t; n = -n; }
            n.Normalize();
            int first = _points.Count;
            _points.Add(a); _points.Add(b); _points.Add(c);
            _uvs.Add(ua); _uvs.Add(ub); _uvs.Add(uc);
            for (int i = 0; i < 3; i++)
            {
                _normals.Add(n);
                _colors.Add(_color);
                _triangles.Add(first + i);
            }
        }

        /// <summary>Where a point lies on its own surface, in metres across and up.</summary>
        private Vector3 Lie(Vector3 p, Vector3 face)
        {
            if (_stuff == Of.Plain) return Vector3.zero;
            float x = Mathf.Abs(face.x), y = Mathf.Abs(face.y), z = Mathf.Abs(face.z), kind = (float)_stuff;
            if (y > 0.85f) return new Vector3(p.x, p.z + _slide, kind);
            float up = p.y / Mathf.Sqrt(Mathf.Max(0.05f, 1f - y * y));
            return new Vector3(x > z ? p.z : p.x, up, kind);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 inside)
        {
            Triangle(a, b, c, inside);
            Triangle(a, c, d, inside);
        }

        // ------------------------------------------------------------ solids

        /// <summary>A stack of outlines joined together, flat on top and bottom.</summary>
        public Sculpt Loft(Vector2[][] outlines, float[] heights, bool smooth = false)
        {
            int first = _points.Count;
            for (int k = 0; k + 1 < outlines.Length; k++)
            {
                Vector2[] low = outlines[k], high = outlines[k + 1];
                for (int i = 0; i < low.Length; i++)
                {
                    int j = (i + 1) % low.Length;
                    Vector3 a = P(low[i], heights[k]), b = P(low[j], heights[k]);
                    Vector3 c = P(high[j], heights[k + 1]), d = P(high[i], heights[k + 1]);
                    Quad(a, b, c, d, new Vector3(Middle(low).x, (heights[k] + heights[k + 1]) / 2f, Middle(low).y));
                }
            }
            if (smooth) Smooth(first);
            Cap(outlines[0], heights[0], -1f);
            Cap(outlines[outlines.Length - 1], heights[heights.Length - 1], 1f);
            return this;
        }

        private void Cap(Vector2[] outline, float height, float up)
        {
            Vector2 m = Middle(outline);
            Vector3 inside = new Vector3(m.x, height - up, m.y);
            for (int i = 1; i + 1 < outline.Length; i++)
                Triangle(P(outline[0], height), P(outline[i], height), P(outline[i + 1], height), inside);
        }

        private static Vector3 P(Vector2 p, float y) { return new Vector3(p.x, y, p.y); }

        private static Vector2 Middle(Vector2[] outline)
        {
            Vector2 sum = Vector2.zero;
            foreach (Vector2 p in outline) sum += p;
            return sum / outline.Length;
        }

        public static Vector2[] Circle(int sides, float x, float z, float turn = 0f, float moveX = 0f, float moveZ = 0f)
        {
            var p = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float a = (i + turn) * Mathf.PI * 2f / sides;
                p[i] = new Vector2(Mathf.Cos(a) * x + moveX, Mathf.Sin(a) * z + moveZ);
            }
            return p;
        }

        public static Vector2[] Rect(float halfX, float halfZ, float corner = 0f)
        {
            if (corner <= 0f)
                return new[] { new Vector2(-halfX, -halfZ), new Vector2(halfX, -halfZ), new Vector2(halfX, halfZ), new Vector2(-halfX, halfZ) };
            float x = halfX - corner, z = halfZ - corner;
            return new[]
            {
                new Vector2(-x, -halfZ), new Vector2(x, -halfZ), new Vector2(halfX, -z), new Vector2(halfX, z),
                new Vector2(x, halfZ), new Vector2(-x, halfZ), new Vector2(-halfX, z), new Vector2(-halfX, -z)
            };
        }

        /// <summary>A box, centred, with its edges cut off if "soft" is above 0.</summary>
        public Sculpt Box(float x, float y, float z, float width, float height, float depth, float soft = 0f)
        {
            Matrix4x4 was = _place;
            _place = was * Matrix4x4.Translate(new Vector3(x, y, z));
            float w = width / 2f, h = height / 2f, d = depth / 2f;
            if (soft <= 0f) Loft(new[] { Rect(w, d), Rect(w, d) }, new[] { -h, h });
            else Loft(new[] { Rect(w - soft, d - soft, soft / 2f), Rect(w, d, soft), Rect(w, d, soft), Rect(w - soft, d - soft, soft / 2f) },
                new[] { -h, -h + soft, h - soft, h });
            _place = was;
            return this;
        }

        /// <summary>
        /// A curved sheet, like hanging cloth. "at" gives a point for (0-1 across, 0-1 along); "front" says roughly
        /// which way it faces there, and only that side is made.
        /// </summary>
        public Sculpt Sheet(int across, int along, Func<float, float, Vector3> at, Func<float, float, Vector3> front)
        {
            int first = _points.Count;
            for (int i = 0; i < across; i++)
                for (int k = 0; k < along; k++)
                {
                    float a = i / (float)across, b = (i + 1f) / across, c = k / (float)along, d = (k + 1f) / along;
                    Vector3 p = at(a, c), q = at(b, c), r = at(b, d), t = at(a, d);
                    Quad(p, q, r, t, (p + q + r + t) / 4f - front((a + b) / 2f, (c + d) / 2f));
                }
            Smooth(first);
            return this;
        }

        /// <summary>A blade of grass standing on the origin.</summary>
        public Sculpt Blade(float wide, float tall)
        {
            Vector3 tip = new Vector3(0f, tall, tall * 0.25f), a = new Vector3(-wide, 0f, 0f), b = new Vector3(wide, 0f, 0f), c = new Vector3(0f, 0f, wide);
            Triangle(a, b, tip, c);
            Triangle(a, c, tip, b);
            Triangle(b, c, tip, a);
            return this;
        }

        /// <summary>Moves everything made since "first".</summary>
        public Sculpt Shift(int first, Vector3 by)
        {
            for (int i = first; i < _points.Count; i++) _points[i] += by;
            return this;
        }

        /// <summary>A single flat rectangle facing -z: a sixth of the work of a box, for detail lying on a wall.</summary>
        public Sculpt Panel(float x, float y, float z, float width, float height)
        {
            float w = width / 2f, h = height / 2f;
            Quad(new Vector3(x - w, y - h, z), new Vector3(x + w, y - h, z), new Vector3(x + w, y + h, z), new Vector3(x - w, y + h, z), new Vector3(x, y, z + 1f));
            return this;
        }

        /// <summary>
        /// Worn, pale edges round a board or wall facing -z: thin strips of uneven width, as where paint has rubbed off.
        /// They catch the eye like a rounded edge does, for a fraction of the corners. Bottom edges stay dark.
        /// </summary>
        public Sculpt Wear(float x, float y, float z, float width, float height, float thick, int salt)
        {
            float w = width / 2f, h = height / 2f;
            Strip(new Vector3(x - w, y + h, z), Vector3.right * width, Vector3.down * thick, salt);
            Strip(new Vector3(x - w, y - h, z), Vector3.up * height, Vector3.right * thick, salt + 7);
            Strip(new Vector3(x + w, y - h, z), Vector3.up * height, Vector3.left * thick, salt + 13);
            return this;
        }

        public Sculpt Strip(Vector3 from, Vector3 along, Vector3 inwards, int salt)
        {
            int parts = Mathf.Clamp(Mathf.RoundToInt(along.magnitude / 0.15f), 1, 15);
            Vector3 behind = from + along * 0.5f + Vector3.forward;
            for (int i = 0; i < parts; i++)
            {
                float a = i / (float)parts, b = (i + 1f) / parts;
                float thickA = Rub(i, salt), thickB = Rub(i + 1, salt);
                if (thickA + thickB < 0.5f) continue;       // the paint is still whole here
                Quad(from + along * a, from + along * b, from + along * b + inwards * thickB, from + along * a + inwards * thickA, behind);
            }
            return this;
        }

        private static float Rub(int i, int salt) { return Mathf.Max(0.06f, 2.1f * Noise(new Vector3Int(i, salt, 3), 5) - 0.55f); }

        /// <summary>A pillar standing on (x, y, z), or a cone if the top radius is 0.</summary>
        public Sculpt Pillar(float x, float y, float z, float bottom, float top, float height, int sides = 8, bool smooth = false)
        {
            Matrix4x4 was = _place;
            _place = was * Matrix4x4.Translate(new Vector3(x, y, z));
            Loft(new[] { Circle(sides, bottom, bottom, 0.5f), Circle(sides, top, top, 0.5f) }, new[] { 0f, height }, smooth);
            _place = was;
            return this;
        }

        public Sculpt Ball(float x, float y, float z, float rx, float ry, float rz, int sides = 12, bool smooth = true)
        {
            int layers = Mathf.Max(4, sides / 2);
            var outlines = new Vector2[layers + 1][];
            var heights = new float[layers + 1];
            for (int k = 0; k <= layers; k++)
            {
                float a = Mathf.PI * k / layers;
                outlines[k] = Circle(sides, Mathf.Sin(a) * rx, Mathf.Sin(a) * rz, (k & 1) * 0.5f);
                heights[k] = -Mathf.Cos(a) * ry;
            }
            Matrix4x4 was = _place;
            _place = was * Matrix4x4.Translate(new Vector3(x, y, z));
            Loft(outlines, heights, smooth);
            _place = was;
            return this;
        }

        /// <summary>A flat shape with thickness. The outline must not cave in; it lies in x and y.</summary>
        public Sculpt Slab(Vector2[] outline, float z, float thick)
        {
            Vector2 m = Middle(outline);
            Vector3 inside = new Vector3(m.x, m.y, z);
            float near = z - thick / 2f, far = z + thick / 2f;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
                Quad(new Vector3(a.x, a.y, near), new Vector3(b.x, b.y, near), new Vector3(b.x, b.y, far), new Vector3(a.x, a.y, far), inside);
                if (i == 0 || i == outline.Length - 1) continue;
                Triangle(new Vector3(outline[0].x, outline[0].y, near), new Vector3(a.x, a.y, near), new Vector3(b.x, b.y, near), inside);
                Triangle(new Vector3(outline[0].x, outline[0].y, far), new Vector3(a.x, a.y, far), new Vector3(b.x, b.y, far), inside);
            }
            return this;
        }

        /// <summary>A straight bar between two points in x and y, for arrows and crosses.</summary>
        public Sculpt Bar(float x1, float y1, float x2, float y2, float width, float z, float thick)
        {
            Vector2 a = new Vector2(x1, y1), b = new Vector2(x2, y2);
            Vector2 along = (b - a).normalized * width / 2f, across = new Vector2(-along.y, along.x);
            return Slab(new[] { a - along - across, a - along + across, b + along + across, b + along - across }, z, thick);
        }

        /// <summary>A hoop standing up, facing along z.</summary>
        public Sculpt Hoop(float radius, float tube, int around = 28, int sides = 6)
        {
            int first = _points.Count;
            for (int i = 0; i < around; i++)
                for (int k = 0; k < sides; k++)
                {
                    float a = i * Mathf.PI * 2f / around, b = (i + 1) * Mathf.PI * 2f / around;
                    float s = k * Mathf.PI * 2f / sides, t = (k + 1) * Mathf.PI * 2f / sides;
                    float mid = (a + b) / 2f;
                    Quad(OnHoop(radius, tube, a, s), OnHoop(radius, tube, b, s), OnHoop(radius, tube, b, t), OnHoop(radius, tube, a, t),
                        new Vector3(Mathf.Cos(mid), Mathf.Sin(mid), 0f) * radius);
                }
            Smooth(first);
            return this;
        }

        private static Vector3 OnHoop(float radius, float tube, float a, float s)
        {
            float r = radius + Mathf.Cos(s) * tube;
            return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, Mathf.Sin(s) * tube);
        }

        // ------------------------------------------------------------ finishing

        /// <summary>Shares normals between touching faces, so a shape looks round.</summary>
        /// <summary>Rounds off the shading of everything made since "first".</summary>
        public Sculpt Rounded(int first) { Smooth(first); return this; }

        private void Smooth(int first)
        {
            var sums = new Dictionary<Vector3Int, Vector3>();
            for (int i = first; i < _points.Count; i++)
            {
                Vector3Int key = Key(_points[i]);
                Vector3 sum;
                sums.TryGetValue(key, out sum);
                sums[key] = sum + _normals[i];
            }
            for (int i = first; i < _points.Count; i++) _normals[i] = sums[Key(_points[i])].normalized;
        }

        private static Vector3Int Key(Vector3 p)
        {
            return new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
        }

        public int Count { get { return _points.Count; } }

        /// <summary>Moves corners about a little, the same way every time, so rock looks like rock.</summary>
        public Sculpt Roughen(int first, float amount, float belowY)
        {
            for (int i = first; i < _points.Count; i++)
            {
                Vector3 p = _points[i];
                if (p.y > belowY) continue;
                Vector3Int k = Key(p);
                p += new Vector3(Noise(k, 1) - 0.5f, (Noise(k, 2) - 0.5f) * 0.7f, Noise(k, 3) - 0.5f) * (amount * 2f);
                _points[i] = p;
            }
            for (int i = first; i + 2 < _points.Count; i += 3)
            {
                Vector3 n = Vector3.Cross(_points[i + 1] - _points[i], _points[i + 2] - _points[i]).normalized;
                _normals[i] = _normals[i + 1] = _normals[i + 2] = n;
            }
            return this;
        }

        private static float Noise(Vector3Int k, int salt)
        {
            unchecked
            {
                uint h = (uint)(k.x * 73856093 ^ k.y * 19349663 ^ k.z * 83492791 ^ salt * 961748941);
                h ^= h >> 13; h *= 1274126177u; h ^= h >> 16;
                return (h & 0xFFFF) / 65535f;
            }
        }

        /// <summary>Darkens towards the bottom, or tints: a cheap stand-in for soft shadows.</summary>
        public Sculpt Fade(int first, float fromY, float toY, Color bottom)
        {
            for (int i = first; i < _points.Count; i++)
            {
                float t = Mathf.InverseLerp(fromY, toY, _points[i].y);
                Color c = _colors[i], d = Color.Lerp(bottom, Color.white, t);
                _colors[i] = new Color(c.r * d.r, c.g * d.g, c.b * d.b, c.a);
            }
            return this;
        }

        /// <summary>Lights everything made since "first" from below, as a flame does inside a balloon.</summary>
        public Sculpt LitFrom(int first, float fromY, float toY, Color flame, float glow, float glowTop)
        {
            for (int i = first; i < _points.Count; i++)
            {
                float t = Mathf.InverseLerp(fromY, toY, _points[i].y), near = (1f - t) * (1f - t);
                Color c = Color.Lerp(_colors[i], new Color(_colors[i].r * flame.r * 1.25f, _colors[i].g * flame.g * 1.25f, _colors[i].b * flame.b * 1.25f), near);
                _colors[i] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Lerp(glowTop, glow, near));
            }
            return this;
        }

        /// <summary>Bends normals outwards from a centre, so a heap of balls reads as one soft body.</summary>
        public Sculpt Merge(Vector3 centre, float amount)
        {
            for (int i = 0; i < _points.Count; i++)
                _normals[i] = Vector3.Normalize(_normals[i] + (_points[i] - centre).normalized * amount);
            return this;
        }

        public Mesh Done(string name)
        {
            // Join corners that are identical, which roughly halves the work for the phone.
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color32>();
            var uvs = new List<Vector3>();
            var seen = new Dictionary<ValueTuple<Vector3Int, Vector3Int, Color32, Vector3Int>, int>();
            for (int i = 0; i < _triangles.Count; i++)
            {
                int from = _triangles[i];
                Color32 c = _colors[from];
                var key = new ValueTuple<Vector3Int, Vector3Int, Color32, Vector3Int>(Key(_points[from]), Key(_normals[from] * 0.05f), c, Key(_uvs[from]));
                int at;
                if (!seen.TryGetValue(key, out at))
                {
                    at = points.Count;
                    seen.Add(key, at);
                    points.Add(_points[from]);
                    normals.Add(_normals[from]);
                    colors.Add(c);
                    uvs.Add(_uvs[from]);
                }
                _triangles[i] = at;
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
