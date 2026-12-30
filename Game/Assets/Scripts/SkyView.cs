using UnityEngine;

namespace Runner.Game
{
    /// <summary>The storm sky and its slow, far-off lightning.</summary>
    public sealed class SkyView
    {
        private const int Size = 256;

        private float _time;
        private float _nextFlash = 5f;
        private float _flash;
        private Vector3 _flashAt = Vector3.forward;

        /// <summary>Off draws the world flat, for comparing.</summary>
        public static bool Curved = true;
        private const float CurveStrength = 0.0013f, CurveFrom = 14f;

        private readonly Light _moon;

        public SkyView(Camera camera)
        {
            Shader.SetGlobalColor("_StormZenith", Shapes.Zenith.linear);
            Shader.SetGlobalColor("_StormMid", Shapes.Sky.linear);
            Shader.SetGlobalVector("_StormCurve", new Vector4(Curved ? CurveStrength : 0f, CurveFrom, 0f, 0f));
            Shader.SetGlobalTexture("_StormNoise", CloudTexture());
            Shader.SetGlobalTexture("_StormPath", Resources.Load<Texture2D>("Clouds/Path"));
            Shader.SetGlobalTexture("_StormFront", Resources.Load<Texture2D>("Clouds/Front"));
            RenderSettings.skybox = new Material(Resources.Load<Shader>("StormSky"));
            camera.clearFlags = CameraClearFlags.Skybox;
            _moon = RenderSettings.sun;
            Shine(0f);
        }

        /// <summary>Soft noise that repeats without a seam.</summary>
        private static Texture2D CloudTexture()
        {
            var values = new float[Size * Size];
            float strength = 0.5f;
            for (int cells = 4; cells <= 64; cells *= 2, strength *= 0.55f)
            {
                var dice = new System.Random(cells);
                var grid = new float[cells * cells];
                for (int i = 0; i < grid.Length; i++) grid[i] = (float)dice.NextDouble();
                for (int y = 0; y < Size; y++)
                {
                    float fy = y * cells / (float)Size;
                    int y0 = (int)fy, y1 = (y0 + 1) % cells;
                    float ty = Mathf.SmoothStep(0f, 1f, fy - y0);
                    for (int x = 0; x < Size; x++)
                    {
                        float fx = x * cells / (float)Size;
                        int x0 = (int)fx, x1 = (x0 + 1) % cells;
                        float tx = fx - x0;
                        tx = tx * tx * (3f - 2f * tx);
                        float low = grid[y0 * cells + x0] + (grid[y0 * cells + x1] - grid[y0 * cells + x0]) * tx;
                        float high = grid[y1 * cells + x0] + (grid[y1 * cells + x1] - grid[y1 * cells + x0]) * tx;
                        values[y * Size + x] += (low + (high - low) * ty) * strength;
                    }
                }
            }
            // Red is the noise; green and blue are how steeply it rises, which the shaders use as bumps in the water.
            var pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int row = y * Size;
                    float dx = values[row + (x + 1) % Size] - values[row + (x + Size - 1) % Size];
                    float dy = values[(y + 1) % Size * Size + x] - values[(y + Size - 1) % Size * Size + x];
                    pixels[row + x] = new Color(values[row + x] / 1.06f, 0.5f + dx * 5f, 0.5f + dy * 5f, 1f);
                }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>
        /// Cold light from ahead and to one side, whichever way the path turns: it draws
        /// bright edges round everything and long reflections on the wet stone.
        /// </summary>
        private void Shine(float yaw)
        {
            if (_moon == null) return;
            _moon.transform.rotation = Quaternion.Euler(42f, yaw + 180f + 38f, 0f);
            Shader.SetGlobalVector("_StormMoon", -_moon.transform.forward);
            Shader.SetGlobalColor("_StormMoonColor", _moon.color.linear * _moon.intensity);
        }

        public void Animate(float cameraYaw, float dt, bool calm)
        {
            Shine(cameraYaw);
            _time += dt;
            Shader.SetGlobalFloat("_StormDrift", _time * 0.004f);

            // One slow, soft glow behind the clouds every so often. Never a flash of the whole screen.
            _nextFlash -= dt;
            if (_nextFlash <= 0f && !calm)
            {
                _nextFlash = 6f + 5f * Mathf.PerlinNoise(_time, 0.5f);
                _flash = 1f;
                _flashAt = Quaternion.Euler(-9f, cameraYaw + Mathf.Lerp(-28f, 28f, Mathf.PerlinNoise(_time * 3f, 0.1f)), 0f) * Vector3.forward;
            }
            _flash = Mathf.MoveTowards(_flash, 0f, dt / 0.9f);
            float shown = Mathf.Sin(_flash * Mathf.PI) * 0.32f;
            Shader.SetGlobalVector("_StormFlash", new Vector4(_flashAt.x, _flashAt.y, _flashAt.z, shown));
        }
    }
}
