using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// The cloud: chases, fumes when it is close, sulks when it is left behind and
    /// gloats when it wins. How near it looks follows the rules exactly: it is
    /// close after a stumble and falls back as the danger runs out.
    /// </summary>
    public sealed class CloudView
    {
        private enum Mood { Sulk, Fume, Gloat }

        private static readonly Color Calm = new Color(0.60f, 0.64f, 0.70f);
        private static readonly Color Angry = new Color(0.50f, 0.53f, 0.60f);
        private static readonly Color Smug = new Color(0.72f, 0.77f, 0.84f);

        private const float FarBack = 13f;

        private readonly Transform _cloud, _face;
        private readonly Material _skin;
        private readonly Transform _leftBrow, _rightBrow, _mouth, _lip, _tongue, _leftPupil, _rightPupil, _leftLid, _rightLid, _leftHand, _rightHand;
        private readonly Effects _effects;

        private float _back;
        private float _height;
        private float _sway;
        private float _anger, _smug;
        private float _steam, _drip, _crackle;

        public CloudView(Shapes shapes, Transform root, Effects effects)
        {
            _effects = effects;
            _cloud = new GameObject("Cloud").transform;
            _cloud.SetParent(root, false);
            _skin = shapes.OwnMaterial();

            var body = new Sculpt();
            float[] puffs =
            {
                // x, y, z, width, height, depth
                0f, 0f, 0.15f, 2.6f, 1.85f, 1.75f,     -1.28f, -0.22f, 0.25f, 1.75f, 1.3f, 1.4f,    1.28f, -0.18f, 0.25f, 1.85f, 1.35f, 1.4f,
                -0.62f, 0.62f, 0.35f, 1.5f, 1.2f, 1.25f, 0.68f, 0.58f, 0.35f, 1.4f, 1.1f, 1.25f,    0.05f, 0.86f, 0.4f, 1.1f, 0.85f, 1.0f,
                -1.95f, -0.38f, 0.35f, 0.95f, 0.75f, 0.9f, 1.98f, -0.34f, 0.35f, 1.0f, 0.78f, 0.9f, -0.72f, -0.62f, 0.2f, 1.3f, 0.8f, 1.2f,
                0.74f, -0.62f, 0.2f, 1.35f, 0.8f, 1.2f,  -1.2f, 0.32f, 0.35f, 1.0f, 0.85f, 1.0f,     1.28f, 0.34f, 0.35f, 1.0f, 0.85f, 1.0f
            };
            body.Paint(Color.white);
            for (int i = 0; i < puffs.Length; i += 6) body.Ball(puffs[i], puffs[i + 1], puffs[i + 2], puffs[i + 3] / 2f, puffs[i + 4] / 2f, puffs[i + 5] / 2f, 14);
            body.Fade(0, -1.0f, 0.75f, new Color(0.38f, 0.42f, 0.50f));
            body.Merge(new Vector3(0f, -0.1f, 0.4f), 0.55f);
            shapes.Part(body.Done("cloud"), _cloud, Vector3.zero, _skin);

            _face = new GameObject("Face").transform;
            _face.SetParent(_cloud, false);
            // The face is on the side the camera sees.
            Mesh white = new Sculpt().Paint(Color.white, 0.4f).Ball(0f, 0f, 0f, 0.25f, 0.285f, 0.15f, 14).Done("eye");
            Mesh pupil = new Sculpt().Paint(Shapes.Ink).Ball(0f, 0f, 0f, 0.115f, 0.135f, 0.06f, 10).Paint(Color.white, 0.5f).Ball(-0.035f, 0.05f, -0.05f, 0.03f, 0.03f, 0.02f, 6).Done("pupil");
            Mesh lid = new Sculpt().Paint(new Color(0.70f, 0.74f, 0.80f)).Ball(0f, 0f, 0f, 0.275f, 0.31f, 0.17f, 12).Done("lid");
            Mesh brow = new Sculpt().Paint(Shapes.Ink).Slab(new[] { new Vector2(-0.3f, -0.04f), new Vector2(-0.24f, 0.07f), new Vector2(0.27f, 0.09f), new Vector2(0.31f, -0.06f) }, 0f, 0.12f).Done("brow");
            shapes.Part(white, _face, new Vector3(-0.42f, 0.16f, -0.64f));
            shapes.Part(white, _face, new Vector3(0.42f, 0.16f, -0.64f));
            _leftPupil = shapes.Part(pupil, _face, Vector3.zero);
            _rightPupil = shapes.Part(pupil, _face, Vector3.zero);
            _leftLid = shapes.Part(lid, _face, Vector3.zero, _skin);
            _rightLid = shapes.Part(lid, _face, Vector3.zero, _skin);
            _leftBrow = shapes.Part(brow, _face, Vector3.zero);
            _rightBrow = shapes.Part(brow, _face, Vector3.zero);
            _mouth = shapes.Part(new Sculpt().Paint(new Color(0.07f, 0.17f, 0.34f), 0.45f).Ball(0f, 0f, 0f, 0.5f, 0.5f, 0.5f, 16).Done("mouth"), _face, Vector3.zero);
            _tongue = shapes.Part(new Sculpt().Paint(new Color(0.90f, 0.42f, 0.55f)).Ball(0f, 0f, 0f, 0.5f, 0.5f, 0.5f, 12).Done("tongue"), _face, Vector3.zero);
            // Overlaps the top of the mouth, which turns an "oh" into a grin. It shows a row of teeth.
            _lip = shapes.Part(new Sculpt().Paint(Color.white, 0.2f).Box(0f, 0f, 0f, 0.78f, 0.14f, 0.1f, 0.04f).Done("teeth"), _face, Vector3.zero);

            var hand = new Sculpt();
            hand.Paint(Color.white).Ball(0f, 0f, 0f, 0.27f, 0.25f, 0.25f, 12).Ball(-0.17f, 0.2f, -0.06f, 0.12f, 0.14f, 0.12f, 8).Ball(0.02f, 0.25f, -0.06f, 0.12f, 0.15f, 0.12f, 8).Ball(0.2f, 0.17f, -0.06f, 0.12f, 0.13f, 0.12f, 8);
            hand.Fade(0, -0.25f, 0.3f, new Color(0.58f, 0.62f, 0.70f));
            Mesh grabber = hand.Done("hand");
            _leftHand = shapes.Part(grabber, _cloud, Vector3.zero, _skin);
            _rightHand = shapes.Part(grabber, _cloud, Vector3.zero, _skin);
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
            _skin.color = Color.Lerp(Color.Lerp(Calm, Angry, _anger), Smug, _smug);
            float sulk = Mathf.Clamp01(1f - _anger - _smug);

            // Brows: inner ends down = furious, inner ends up = sulking, raised and level = smug.
            float tilt = Mathf.Lerp(Mathf.Lerp(20f, -28f, _anger), 8f, _smug);
            float lift = 0.52f + 0.18f * _smug - 0.08f * _anger;
            _leftBrow.localPosition = new Vector3(-0.44f, lift, -0.78f);
            _rightBrow.localPosition = new Vector3(0.44f, lift + 0.1f * _smug, -0.78f);
            _leftBrow.localRotation = Quaternion.Euler(0f, 0f, tilt);
            _rightBrow.localRotation = Quaternion.Euler(0f, 180f, tilt);

            // Small pout, wide snarl, or a big open grin.
            float shout = 0.5f + 0.5f * Mathf.Sin(_sway * 9f), laugh = 0.5f + 0.5f * Mathf.Sin(_sway * 13f);
            Vector3 pout = new Vector3(0.30f, 0.1f, 0.14f);
            Vector3 snarl = new Vector3(0.86f, 0.18f + 0.16f * shout, 0.16f);
            Vector3 grin = new Vector3(1.05f, 0.46f + 0.12f * laugh, 0.16f);
            _mouth.localScale = Vector3.Lerp(Vector3.Lerp(pout, snarl, _anger), grin, _smug);
            _mouth.localPosition = new Vector3(0f, -0.40f, -0.76f);
            _lip.gameObject.SetActive(_smug > 0.15f);
            _lip.localPosition = new Vector3(0f, -0.27f, -0.83f);
            _lip.localScale = new Vector3(_smug, _smug, 1f);
            _tongue.gameObject.SetActive(_smug > 0.15f);
            _tongue.localPosition = new Vector3(0.05f, -0.55f, -0.81f);
            _tongue.localScale = new Vector3(0.5f, 0.2f, 0.12f) * _smug;

            float glance = Mathf.Sin(_sway * 1.7f) * 0.07f;
            _leftPupil.localPosition = new Vector3(-0.42f + glance, 0.14f, -0.78f);
            _rightPupil.localPosition = new Vector3(0.42f + glance, 0.14f, -0.78f);

            // Heavy lids when sulking or smug.
            float heavy = Mathf.Max(0.55f * sulk, 0.42f * _smug);
            _leftLid.gameObject.SetActive(heavy > 0.16f);
            _rightLid.gameObject.SetActive(heavy > 0.16f);
            _leftLid.localPosition = new Vector3(-0.42f, 0.16f + Mathf.Lerp(0.5f, 0.24f, heavy / 0.55f), -0.71f);
            _rightLid.localPosition = new Vector3(0.42f, 0.16f + Mathf.Lerp(0.5f, 0.24f, heavy / 0.55f), -0.71f);

            _leftLid.localScale = _rightLid.localScale = Vector3.one * Mathf.Clamp01((heavy - 0.16f) * 4f);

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
                // Lightning brewing inside it: a slow swell, never a flash.
                float swell = 0.5f + 0.5f * Mathf.Sin(_sway * 2.6f);
                _effects.Glow(c + Vector3.down * 0.5f, 2.1f, Shapes.Bolt, 0.10f + 0.12f * swell);
                _steam -= dt;
                if (_steam <= 0f)
                {
                    _steam = 0.11f;
                    float side = _effects.Random(0f, 1f) < 0.5f ? -1f : 1f;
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
