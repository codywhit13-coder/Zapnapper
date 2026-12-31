using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Runner.Game
{
    /// <summary>
    /// Glows, shadows, smoke, sparkles, rain and trails. Everything is redrawn
    /// each frame into one mesh, so it costs a single draw call.
    /// </summary>
    public sealed class Effects
    {
        private const int Most = 900;

        private struct Dot { public Vector3 A, B; public float Size; public Color Color; public byte Kind; }

        private struct Bit
        {
            public Vector3 Position, Speed;
            public float Age, Life, Size, Grow, Fall;
            public Color Color;
            public bool Streak;
        }

        private readonly List<Dot> _dots = new List<Dot>(Most);
        private readonly List<Bit> _bits = new List<Bit>(256);
        private readonly Mesh _mesh;
        private readonly Vector3[] _points = new Vector3[Most * 4];
        private readonly Color[] _colors = new Color[Most * 4];
        private readonly Camera _camera;
        private readonly System.Random _dice = new System.Random(5);

        public Effects(Transform root, Camera camera)
        {
            _camera = camera;
            const int size = 64;
            var dot = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float r = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31f;
                    float a = Mathf.Clamp01(1f - r);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
                }
            dot.SetPixels32(pixels);
            dot.Apply(true, true);

            var go = new GameObject("Effects");
            go.transform.SetParent(root, false);
            _mesh = new Mesh { name = "effects" };
            _mesh.MarkDynamic();
            var uv = new Vector2[Most * 4];
            var triangles = new int[Most * 6];
            for (int i = 0; i < Most; i++)
            {
                uv[i * 4] = new Vector2(0f, 0f);
                uv[i * 4 + 1] = new Vector2(0f, 1f);
                uv[i * 4 + 2] = new Vector2(1f, 1f);
                uv[i * 4 + 3] = new Vector2(1f, 0f);
                int t = i * 6, v = i * 4;
                triangles[t] = v; triangles[t + 1] = v + 1; triangles[t + 2] = v + 2;
                triangles[t + 3] = v; triangles[t + 4] = v + 2; triangles[t + 5] = v + 3;
            }
            _mesh.vertices = _points;
            _mesh.colors = _colors;
            _mesh.uv = uv;
            _mesh.triangles = triangles;
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var r2 = go.AddComponent<MeshRenderer>();
            var material = new Material(Resources.Load<Shader>("Sprites"));
            material.mainTexture = dot;
            r2.sharedMaterial = material;
            r2.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r2.receiveShadows = false;
            RenderPipelineManager.beginCameraRendering += Upload;
        }

        public float Random(float from, float to) { return from + (float)_dice.NextDouble() * (to - from); }

        public void Clear()
        {
            _dots.Clear();
            _bits.Clear();
        }

        /// <summary>Starts a new frame and moves the loose bits along.</summary>
        public void Begin(float dt)
        {
            _dots.Clear();
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                Bit b = _bits[i];
                b.Age += dt;
                if (b.Age >= b.Life)
                {
                    _bits[i] = _bits[_bits.Count - 1];
                    _bits.RemoveAt(_bits.Count - 1);
                    continue;
                }
                b.Speed.y -= b.Fall * dt;
                b.Position += b.Speed * dt;
                _bits[i] = b;
                float left = 1f - b.Age / b.Life;
                float size = b.Size + b.Grow * b.Age;
                if (b.Streak) Streak(b.Position, b.Position - b.Speed * 0.05f, size, b.Color * left);
                else Add(b.Position, b.Position, size, b.Color * left, 0);
            }
        }

        private void Add(Vector3 a, Vector3 b, float size, Color color, byte kind)
        {
            if (_dots.Count < Most) _dots.Add(new Dot { A = a, B = b, Size = size, Color = color, Kind = kind });
        }

        /// <summary>Light. "color" is how much is added.</summary>
        public void Glow(Vector3 at, float radius, Color color, float strength)
        {
            Add(at, at, radius, new Color(color.r * strength, color.g * strength, color.b * strength, 0f), 0);
        }

        /// <summary>A soft cover, such as smoke. Strength 1 hides what is behind.</summary>
        public void Puff(Vector3 at, float radius, Color color, float strength)
        {
            Add(at, at, radius, new Color(color.r * strength, color.g * strength, color.b * strength, strength), 0);
        }

        /// <summary>A soft spot lying on the ground: shadow or light.</summary>
        public void Ground(Vector3 at, float radius, Color color, float strength, bool light)
        {
            Add(at, at, radius, new Color(color.r * strength, color.g * strength, color.b * strength, light ? 0f : strength), 1);
        }

        /// <summary>A lamp mirrored in wet stone: a long smear on the ground, pointing at the camera.</summary>
        public void Shine(Vector3 at, float length, float width, Color color, float strength)
        {
            Vector3 toCamera = _camera.transform.localPosition - at;
            toCamera.y = 0f;
            strength *= Mathf.Clamp01((toCamera.magnitude - 6f) / 9f);      // gone before it can smear across the lens
            if (strength <= 0f) return;
            Add(at - toCamera.normalized * (length * 0.2f), at + toCamera.normalized * length, width, new Color(color.r * strength, color.g * strength, color.b * strength, 0f), 3);
        }

        /// <summary>Soft shade on the ground along a line, where something touches it.</summary>
        public void Shade(Vector3 a, Vector3 b, float width, float strength)
        {
            Add(a, b, width, new Color(0.012f * strength, 0.015f * strength, 0.022f * strength, strength), 3);
        }

        public void Streak(Vector3 a, Vector3 b, float width, Color color) { Add(a, b, width, color, 2); }

        /// <summary>A streak that is meant to be joined to others: it fades into its neighbours instead of ending in a point.</summary>
        public void Join(Vector3 a, Vector3 b, float width, Color color)
        {
            Vector3 more = (b - a) * 0.5f;
            Add(a - more, b + more, width, color, 2);
        }

        /// <summary>A loose bit that flies off and fades. Colour alpha 0 = light, 1 = smoke.</summary>
        public void Throw(Vector3 at, Vector3 speed, float life, float size, Color color, float fall = 0f, float grow = 0f, bool streak = false)
        {
            if (_bits.Count >= 220) return;
            _bits.Add(new Bit { Position = at, Speed = speed, Life = life, Size = size, Grow = grow, Color = color, Fall = fall, Streak = streak });
        }

        public void Burst(Vector3 at, int count, float speed, float size, Color color, float life = 0.45f)
        {
            for (int i = 0; i < count; i++)
                Throw(at, new Vector3(Random(-1f, 1f), Random(-0.4f, 1.2f), Random(-1f, 1f)) * speed, life * Random(0.6f, 1.2f), size * Random(0.6f, 1.2f), color, 6f, 0f, true);
        }

        /// <summary>Colours are chosen as they look on screen; the storm is lit in linear.</summary>
        private static Color Linear(Color c)
        {
            if (c.a <= 0f) return new Color(c.r * Mathf.Sqrt(c.r) * 0.8f, c.g * Mathf.Sqrt(c.g) * 0.8f, c.b * Mathf.Sqrt(c.b) * 0.8f, 0f);
            float by = 1f / c.a;
            return new Color(c.r * c.r * by, c.g * c.g * by, c.b * c.b * by, c.a);
        }

        /// <summary>Fills the mesh just before the camera draws.</summary>
        private void Upload(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _camera) return;
            Vector3 right = camera.transform.right, up = camera.transform.up, eye = camera.transform.position;
            Shader.SetGlobalVector("_StormEye", eye);
            for (int i = 0; i < Most; i++)
            {
                int v = i * 4;
                if (i >= _dots.Count)
                {
                    _points[v] = _points[v + 1] = _points[v + 2] = _points[v + 3] = eye;
                    continue;
                }
                Dot d = _dots[i];
                Vector3 x = right * d.Size, y = up * d.Size;
                if (d.Kind == 1) { x = Vector3.right * d.Size; y = Vector3.forward * d.Size; }
                if (d.Kind == 2)
                {
                    Vector3 along = d.A - d.B;
                    x = Vector3.Cross(along, eye - d.A).normalized * d.Size;
                    y = along * 0.5f;
                }
                if (d.Kind == 3)
                {
                    Vector3 along = d.B - d.A;
                    x = Vector3.Cross(Vector3.up, along).normalized * d.Size;
                    y = along * 0.5f;
                }
                Vector3 m = (d.A + d.B) * 0.5f;
                _points[v] = m - x - y;
                _points[v + 1] = m - x + y;
                _points[v + 2] = m + x + y;
                _points[v + 3] = m + x - y;
                _colors[v] = _colors[v + 1] = _colors[v + 2] = _colors[v + 3] = Linear(d.Color);
            }
            _mesh.vertices = _points;
            _mesh.colors = _colors;
            _mesh.bounds = new Bounds(eye, Vector3.one * 1000f);
        }
    }
}
