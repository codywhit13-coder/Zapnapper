using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// The storm cloud: vapour worked out beforehand (Art/make_clouds.py, drawn by Vapour.shader), with a face hollowed
    /// into it and lit by its own lightning. It chases, fumes when it is close, sulks when it is left behind and
    /// gloats when it wins. How near it looks follows the rules exactly: it is
    /// close after a stumble and falls back as the danger runs out.
    /// </summary>
    public sealed class CloudView
    {
        private enum Mood { Sulk, Fume, Gloat }

        private static readonly Color Calm = new Color(0.80f, 0.84f, 0.90f);
        private static readonly Color Angry = new Color(0.66f, 0.67f, 0.70f);
        private static readonly Color Smug = new Color(0.68f, 0.70f, 0.74f);

        private const float FarBack = 13f;

        private readonly Transform _cloud;
        private readonly Material _vapour;
        private readonly Effects _effects;

        private float _back;
        private float _height;
        private float _sway;
        private float _anger, _smug;
        private float _steam, _drip, _crackle;
        private float _blink = 2f;
        private float _size = 1f, _held = 1f, _fed;
        private float _front;       // 0 = behind you, 1 = ahead of you, to attack

        public CloudView(Shapes shapes, Transform root, Effects effects)
        {
            _effects = effects;
            _vapour = new Material(Resources.Load<Shader>("Vapour"));
            foreach (string name in new[] { "AngryA", "AngryB", "SmugA", "SmugB" }) _vapour.SetTexture("_" + name, Resources.Load<Texture2D>("Clouds/" + name));
            // The size of the block of air in make_clouds.py.
            const float side = 4.8f, low = -3.3f, high = 3.9f;
            var sheet = new Mesh
            {
                name = "cloud",
                vertices = new[] { new Vector3(-side, low), new Vector3(-side, high), new Vector3(side, high), new Vector3(side, low) },
                uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            sheet.RecalculateBounds();
            _cloud = shapes.Part(sheet, root, Vector3.zero, _vapour);
            _cloud.name = "Cloud";
            var r = _cloud.GetComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        public void Begin()
        {
            _back = 4.5f;       // starts on your heels, then you get away
            _height = 0.9f;
            _anger = 1f;
            _smug = _fed = _front = 0f;
            _size = _held = 1f;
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
            bool close = run.Gliding || danger > 0f || gettingAway > 0f || _front > 0.02f;

            // To attack, it climbs over your head and turns to face you.
            _front = Mathf.MoveTowards(_front, run.UnderAttack && !run.Gliding ? 1f : 0f, dt / (run.UnderAttack ? 1.5f : 1.1f));
            if (_front > 0f)
            {
                float up = Mathf.SmoothStep(0f, 1f, _front / 0.45f), over = Mathf.SmoothStep(0f, 1f, (_front - 0.25f) / 0.75f);
                Vector3 there = hero + PathMap.Forward(yaw) * 25f + PathMap.Right(yaw) * (Mathf.Sin(_sway * 1.3f) * 1.6f);
                float high = Mathf.Lerp(p.y, 8.6f + 0.35f * Mathf.Sin(_sway * 2.2f), up) + 5f * Mathf.Sin(over * Mathf.PI);
                p = Vector3.Lerp(p, there, over);
                p.y = high;
            }
            // In the air it is right behind you, so a little smaller, or it would hide the road.
            _held = Mathf.MoveTowards(_held, run.Gliding ? 0.74f : 1f, dt * 0.6f);
            _size = Mathf.Lerp(_held, 1.55f, _front);
            Pose(p, camera, close ? Mood.Fume : Mood.Sulk, dt);
        }

        /// <summary>On the title screen: looming behind the thief.</summary>
        public void Loom(Vector3 at, Vector3 camera, float dt)
        {
            _sway += dt;
            Pose(at + Vector3.up * (Mathf.Sin(_sway * 1.8f) * 0.2f) + Vector3.right * (Mathf.Sin(_sway * 0.9f) * 0.4f), camera, Mood.Fume, dt);
        }

        /// <summary>Where the bolt goes in.</summary>
        public Vector3 Mouth { get { return _cloud.localPosition + _cloud.localRotation * new Vector3(0f, -1.0f, -0.9f) * _size; } }

        public Vector3 Centre { get { return _cloud.localPosition; } }
        /// <summary>1 when it is ahead of the runner, attacking.</summary>
        public float Front { get { return _front; } }

        /// <summary>End of a run: swoops to the bolt, swallows it and enjoys the moment. fed 0 to 1 = how far the bolt has gone down.</summary>
        public void Snatch(Vector3 goal, Vector3 camera, float fed, float dt)
        {
            _sway += dt;
            _fed = fed;
            _size = Mathf.Lerp(_size, 0.66f, 1f - Mathf.Exp(-dt * 5f));     // far enough off to be seen whole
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


            _blink -= dt;
            if (_blink < -0.16f) _blink = 2.2f + 2.4f * Mathf.PerlinNoise(_sway, 0.7f);
            float lids = _blink < 0f ? Mathf.Abs(_blink + 0.08f) / 0.08f : 1f;
            // Lightning brewing inside: slow swells, never a flash.
            float swell = calm ? 0f : 0.6f * Mathf.Sin(_sway * 2.6f) + 0.4f * Mathf.Sin(_sway * 4.3f + 1f);
            _vapour.color = skin;
            _vapour.SetFloat("_Smug", _smug);
            _vapour.SetFloat("_Open", Mathf.Lerp(0.12f, 1f, lids) * Mathf.Lerp(1f, 0.38f, sulk));
            _vapour.SetFloat("_Fire", Mathf.Lerp(1f, 0.45f, sulk) * (1f + 0.16f * swell));
            _vapour.SetFloat("_Brew", 0.3f + _anger * (0.75f + 0.35f * swell) + 0.12f * _smug + 1.0f * _fed * (1f + 0.3f * swell));
            _vapour.SetFloat("_Roll", calm ? 0.35f : 1f);

            // It heaves as it breathes, and shakes when it laughs.
            float heave = calm ? 0f : 0.022f * Mathf.Sin(_sway * 3.1f) * _anger + 0.03f * _smug * Mathf.Sin(_sway * 8f);
            heave += 0.10f * Mathf.Sin(_fed * Mathf.PI);      // the gulp
            _cloud.localScale = new Vector3(_size * (1f + heave), _size * (1f - heave), _size);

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
                    if (_front > 0.5f) edge *= _size;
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
            else if (mood == Mood.Gloat)
            {
                // Mist rolls off it over the road, so that it stands in the scene.
                _steam -= dt;
                if (_steam <= 0f)
                {
                    _steam = 0.10f;
                    Vector3 low = c + right * _effects.Random(-3f, 3f);
                    low.y = _effects.Random(0.4f, 1.9f);
                    _effects.Throw(low, right * _effects.Random(-0.5f, 0.5f) + Vector3.up * 0.1f, 1.7f, 0.9f, new Color(0.075f, 0.09f, 0.11f, 0.26f), 0f, 0.55f);
                }
                // The bolt goes on crackling inside it.
                _crackle -= dt;
                if (_fed >= 1f && _crackle <= 0f && !Choices.Calm)
                {
                    _crackle = _effects.Random(0.12f, 0.35f);
                    float side = _effects.Random(0f, 1f) < 0.5f ? -1f : 1f;
                    Vector3 up = _cloud.localRotation * Vector3.up, near = _cloud.localRotation * Vector3.back * 1.4f;
                    Vector3 at = c + near + (right * (side * _effects.Random(0.9f, 1.9f)) + up * _effects.Random(-0.9f, 0.5f)) * _size;
                    Vector3 way = right * (side * 0.22f) - up * _effects.Random(0f, 0.2f);
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 to = at + way + right * _effects.Random(-0.14f, 0.14f) + up * _effects.Random(-0.16f, 0.16f);
                        _effects.Throw((at + to) * 0.5f, Vector3.zero, 0.14f, 0.10f, new Color(0.35f, 0.7f, 1.4f, 0f));
                        _effects.Streak(at, to, 0.028f, new Color(0.9f, 1.7f, 3.2f, 0f));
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
