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

        public SkyView(Camera camera)
        {
            Shader.SetGlobalColor("_RunnerZenith", Shapes.Zenith);
            Shader.SetGlobalColor("_RunnerMid", Shapes.Sky);
            Shader.SetGlobalColor("_RunnerHorizon", Shapes.Horizon);
            Shader.SetGlobalColor("_RunnerDeep", Shapes.Deep);
            Shader.SetGlobalVector("_RunnerHaze", new Vector4(62f, 145f, 0f, 0f));
            var material = new Material(Resources.Load<Shader>("StormSky"));
            material.SetTexture("_Clouds", CloudTexture());
            RenderSettings.skybox = material;
            RenderSettings.fog = false;
            camera.clearFlags = CameraClearFlags.Skybox;
            Light(0f);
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
            var pixels = new Color32[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte v = (byte)Mathf.Clamp(values[i] / 1.06f * 255f, 0f, 255f);
                pixels[i] = new Color32(v, v, v, 255);
            }
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear };
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        /// <summary>The light comes over the camera's left shoulder, whichever way the path turns.</summary>
        private static void Light(float yaw)
        {
            Vector3 light = Quaternion.Euler(0f, yaw, 0f) * new Vector3(-0.5f, 0.78f, -0.38f);
            Shader.SetGlobalVector("_RunnerLight", light.normalized);
        }

        public void Animate(float cameraYaw, float dt, bool calm)
        {
            Light(cameraYaw);
            _time += dt;
            Shader.SetGlobalFloat("_RunnerDrift", _time * 0.004f);

            // One slow, soft glow behind the clouds every so often. Never a flash of the whole screen.
            _nextFlash -= dt;
            if (_nextFlash <= 0f && !calm)
            {
                _nextFlash = 6f + 5f * Mathf.PerlinNoise(_time, 0.5f);
                _flash = 1f;
                _flashAt = Quaternion.Euler(-9f, cameraYaw + Mathf.Lerp(-28f, 28f, Mathf.PerlinNoise(_time * 3f, 0.1f)), 0f) * Vector3.forward;
            }
            _flash = Mathf.MoveTowards(_flash, 0f, dt / 0.9f);
            float shown = Mathf.Sin(_flash * Mathf.PI) * 0.7f;
            Shader.SetGlobalVector("_RunnerFlash", new Vector4(_flashAt.x, _flashAt.y, _flashAt.z, shown));
        }
    }
}
