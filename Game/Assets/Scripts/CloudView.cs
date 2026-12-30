using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// The storm cloud: real vapour (Art/make_models.py and Vapour.shader) with a face
    /// burnt into it by its own lightning. It chases, fumes when it is close, sulks when it is left behind and
    /// gloats when it wins. How near it looks follows the rules exactly: it is
    /// close after a stumble and falls back as the danger runs out.
    /// </summary>
    public sealed class CloudView
    {
        private enum Mood { Sulk, Fume, Gloat }

        private static readonly Color Calm = new Color(0.80f, 0.84f, 0.90f);
        private static readonly Color Angry = new Color(0.66f, 0.67f, 0.70f);
        private static readonly Color Smug = new Color(0.80f, 0.83f, 0.88f);

        private const float FarBack = 13f;

        private readonly Transform _cloud, _leftHand, _rightHand;
        private readonly Material[] _skins;         // heart and shell of the body, then of the hands
        private readonly Effects _effects;

        private float _back;
        private float _height;
        private float _sway;
        private float _anger, _smug;
        private float _steam, _drip, _crackle;
        private float _blink = 2f;

        public CloudView(Shapes shapes, Transform root, Effects effects)
        {
            _effects = effects;
            _cloud = new GameObject("Cloud").transform;
            _cloud.SetParent(root, false);
            _skins = new[] { Shapes.Vapour(false, true), Shapes.Vapour(true, true), Shapes.Vapour(false, false), Shapes.Vapour(true, false) };
            Mesh body = ModelFile.Read("cloud", false, false), fist = ModelFile.Read("fist", false, false);
            Mist(shapes, body, _cloud, 0);
            _leftHand = Mist(shapes, fist, _cloud, 2);
            _rightHand = Mist(shapes, fist, _cloud, 2);
        }

        private Transform Mist(Shapes shapes, Mesh mesh, Transform parent, int skin)
        {
            Transform heart = shapes.Part(mesh, parent, Vector3.zero, _skins[skin]);
            Transform shell = shapes.Part(mesh, heart, Vector3.zero, _skins[skin + 1]);
            foreach (Transform t in new[] { heart, shell })
                t.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return heart;
        }

        public void Begin()
        {
            _back = 4.5f;       // starts on your heels, then you get away
            _height = 0.9f;
            _anger = 1f;
            _smug = 0f;
        }

        public void Chase(Run run, Settings settings, Vector3 hero, float yaw, Vector3 camera, float dt)
        {
            float danger = run.StumbleStepsLeft / (float)settings.StumbleSteps;
            float gettingAway = 1f - Mathf.Clamp01(run.StepNumber / 150f);

            float back = FarBack, height = -0.9f;     // low, so it slips out of view as it falls behind
            if (gettingAway > 0f) { back = Mathf.Lerp(FarBack, 4.5f, gettingAway); height = 0.9f; }
            if (danger > 0f) { back = Mathf.Lerp(6.5f, 2.9f, danger); height = 0.55f; }
            if (run.Gliding)
            {
                // Right behind you in the air, then drops away so the landing is easy to see.
                bool landing = run.GlideTick > settings.GlideSteps - 75;
                back = 3.4f;
                height = landing ? -1.6f : Mathf.Max(0.7f, hero.y - 2.1f);
            }
            // Surges in fast, falls back slowly.
            _back = Mathf.MoveTowards(_back, back, dt * (back < _back ? 26f : 7f));
            _height = Mathf.Lerp(_height, height, 1f - Mathf.Exp(-dt * 7f));
            _sway += dt;

            Vector3 p = hero - PathMap.Forward(yaw) * _back + PathMap.Right(yaw) * (Mathf.Sin(_sway * 2.3f) * 0.35f);
            p.y = _height + Mathf.Sin(_sway * 6f) * 0.12f;
            bool close = run.Gliding || danger > 0f || gettingAway > 0f;
            Pose(p, camera, close ? Mood.Fume : Mood.Sulk, dt);
        }

        /// <summary>On the title screen: looming behind the thief.</summary>
        public void Loom(Vector3 at, Vector3 camera, float dt)
        {
            _sway += dt;
            Pose(at + Vector3.up * (Mathf.Sin(_sway * 1.8f) * 0.2f) + Vector3.right * (Mathf.Sin(_sway * 0.9f) * 0.4f), camera, Mood.Fume, dt);
        }

        /// <summary>Where it holds its bolt: beside its face, on the side the camera sees.</summary>
        public Vector3 Grip { get { return _cloud.localPosition + _cloud.localRotation * new Vector3(1.35f, -0.75f, -1.1f); } }

        public Vector3 Centre { get { return _cloud.localPosition; } }

        /// <summary>End of a run: swoops to the bolt, collects it and enjoys the moment.</summary>
        public void Snatch(Vector3 goal, Vector3 camera, float dt)
        {
            _sway += dt;
            Vector3 p = Vector3.Lerp(_cloud.localPosition, goal, 1f - Mathf.Exp(-dt * 7f));
            Pose(p, camera, Mood.Gloat, dt);
        }

        private void Pose(Vector3 position, Vector3 camera, Mood mood, float dt)
        {
            bool calm = Choices.Calm;
            _cloud.localPosition = position;
            Vector3 away = position - camera;
            if (away.sqrMagnitude > 0.01f) _cloud.localRotation = Quaternion.LookRotation(away, Vector3.up);

            float follow = 1f - Mathf.Exp(-dt * 6f);
            _anger = Mathf.Lerp(_anger, mood == Mood.Fume ? 1f : 0f, follow);
            _smug = Mathf.Lerp(_smug, mood == Mood.Gloat ? 1f : 0f, follow);
            float sulk = Mathf.Clamp01(1f - _anger - _smug);
            Color skin = Color.Lerp(Color.Lerp(Calm, Angry, _anger), Smug, _smug);
            float shout = 0.5f + 0.5f * Mathf.Sin(_sway * 9f), laugh = 0.5f + 0.5f * Mathf.Sin(_sway * 13f);

            // Eyes: wide and slanting when furious, drooping when sulking, squeezed by a grin when it wins.
            _blink -= dt;
            if (_blink < -0.13f) _blink = 1.8f + 2f * Mathf.PerlinNoise(_sway, 0.7f);
            float open = Mathf.Lerp(Mathf.Lerp(0.42f, 0.86f, _anger), 0.92f, _smug) * (_blink < 0f ? 0.25f : 1f);
            float slant = Mathf.Lerp(Mathf.Lerp(-0.42f, 0.62f, _anger), 0.12f, _smug);
            var eyes = new Vector4(open, slant, Mathf.Sin(_sway * 1.7f) * 0.06f, _smug * 0.55f);

            // Mouth: a small sad line, a jagged snarl, or a huge grin.
            var pout = new Vector4(0.24f, 0.035f, -0.10f, 0f);
            var snarl = new Vector4(0.52f, 0.10f + 0.06f * shout, -0.13f, 1f);
            var grin = new Vector4(0.62f, 0.17f + 0.05f * laugh, 0.27f, 0.75f);
            Vector4 mouth = Vector4.Lerp(Vector4.Lerp(pout, snarl, _anger), grin, _smug);

            // Lightning brewing inside: a slow swell, never a flash.
            float brew = 0.25f + _anger * (0.55f + (calm ? 0f : 0.25f * Mathf.Sin(_sway * 2.6f))) + 0.35f * _smug - 0.1f * sulk;
            foreach (Material m in _skins)
            {
                m.color = skin;
                m.SetFloat("_Brew", brew);
                m.SetVector("_Eyes", eyes);
                m.SetVector("_Mouth", mouth);
            }

            // Grabby hands when angry, folded away when sulking, one holding the bolt when it wins.
            float grab = Mathf.Sin(_sway * 8f) * 0.18f * _anger;
            Vector3 l = Vector3.Lerp(new Vector3(-1.5f, -0.75f, -0.5f), new Vector3(-1.55f, 0.25f + grab, -0.95f), _anger);
            Vector3 r = Vector3.Lerp(new Vector3(1.5f, -0.75f, -0.5f), new Vector3(1.55f, 0.25f - grab, -0.95f), _anger);
            _leftHand.localPosition = Vector3.Lerp(l, new Vector3(-1.45f, -0.35f + 0.1f * laugh, -0.85f), _smug);
            _rightHand.localPosition = Vector3.Lerp(r, new Vector3(1.12f, -0.82f, -0.72f), _smug);
            _leftHand.localRotation = Quaternion.Euler(0f, 0f, 18f + 14f * grab);
            _rightHand.localRotation = Quaternion.Euler(0f, 0f, -18f + 14f * grab);

            float shiver = calm ? 0f : 0.03f * _anger * Mathf.Sin(_sway * 21f);
            float shake = 1f + shiver + 0.05f * _smug * Mathf.Sin(_sway * 8f);
            _cloud.localScale = new Vector3(1.25f * shake, 1.25f / shake, 1.25f);

            Weather(mood, dt);
        }

        /// <summary>Steam when furious, drizzle when sulking, a warm glow of triumph when it wins.</summary>
        private void Weather(Mood mood, float dt)
        {
            Vector3 c = _cloud.localPosition;
            Vector3 right = _cloud.localRotation * Vector3.right;
            if (mood == Mood.Fume)
            {
                _steam -= dt;
                if (_steam <= 0f)
                {
                    _steam = 0.11f;
                    float side = _effects.Random(0f, 1f) < 0.5f ? -1f : 1f;
                    // Shreds of vapour torn off all round, which also hide where the cloud ends.
                    float a = _effects.Random(0f, 6.28f);
                    Vector3 edge = right * (Mathf.Cos(a) * 2.5f) + Vector3.up * (Mathf.Sin(a) * 1.2f);
                    _effects.Throw(c + edge, edge * 0.35f, 0.9f, 0.45f, new Color(0.055f, 0.065f, 0.08f, 0.22f), 0f, 0.7f);
                    _effects.Throw(c + right * (side * 1.9f) + Vector3.up * 0.9f, right * (side * 1.6f) + Vector3.up * 1.6f, 0.6f, 0.28f, new Color(0.17f, 0.19f, 0.23f, 0.45f), 0f, 0.9f);
                }
                _crackle -= dt;
                if (_crackle <= 0f && !Choices.Calm)
                {
                    _crackle = _effects.Random(0.35f, 0.8f);
                    Vector3 at = c + right * _effects.Random(-1.4f, 1.4f) + Vector3.down * 0.95f;
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 to = at + new Vector3(_effects.Random(-0.35f, 0.35f), -0.32f, _effects.Random(-0.2f, 0.2f));
                        _effects.Streak(at, to, 0.05f, new Color(1.2f, 2.2f, 4f, 0f));
                        at = to;
                    }
                }
            }
            else if (mood == Mood.Sulk)
            {
                _drip -= dt;
                if (_drip <= 0f)
                {
                    _drip = 0.07f;
                    _effects.Throw(c + right * _effects.Random(-1.6f, 1.6f) + Vector3.down * 0.9f, Vector3.down * 5f, 0.35f, 0.035f, new Color(0.4f, 0.5f, 0.62f, 0f), 9f, 0f, true);
                }
            }
        }
    }
}
