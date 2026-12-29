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

        private static readonly Color Calm = Shapes.Cloud;
        private static readonly Color Angry = new Color(0.55f, 0.33f, 0.50f);
        private static readonly Color Smug = new Color(0.80f, 0.77f, 0.90f);
        private static readonly Color Ink = new Color(0.12f, 0.07f, 0.20f);

        private const float FarBack = 13f;

        private readonly Transform _cloud;
        private readonly Material _skin;
        private readonly Transform _leftBrow, _rightBrow, _mouth, _lip, _leftPupil, _rightPupil;

        private float _back;
        private float _height;
        private float _sway;
        private float _anger, _smug;

        public CloudView(Shapes shapes, Transform root)
        {
            _cloud = new GameObject("Cloud").transform;
            _cloud.SetParent(root, false);
            _skin = shapes.OwnMaterial(Calm);

            Puff(shapes, 0f, 0f, 0.15f, 2.5f, 1.75f, 1.7f);
            Puff(shapes, -1.25f, -0.25f, 0.25f, 1.7f, 1.2f, 1.4f);
            Puff(shapes, 1.25f, -0.2f, 0.25f, 1.8f, 1.3f, 1.4f);
            Puff(shapes, -0.6f, 0.6f, 0.35f, 1.4f, 1.1f, 1.2f);
            Puff(shapes, 0.65f, 0.55f, 0.35f, 1.3f, 1.0f, 1.2f);

            // The face is on the side the camera sees.
            Eye(shapes, -0.42f, out _leftPupil);
            Eye(shapes, 0.42f, out _rightPupil);
            _leftBrow = shapes.Part(PrimitiveType.Cube, Ink, _cloud, Vector3.zero, new Vector3(0.52f, 0.12f, 0.12f));
            _rightBrow = shapes.Part(PrimitiveType.Cube, Ink, _cloud, Vector3.zero, new Vector3(0.52f, 0.12f, 0.12f));
            _mouth = shapes.Part(PrimitiveType.Sphere, Ink, _cloud, new Vector3(0f, -0.38f, -0.72f), Vector3.one * 0.3f);
            // Overlaps the top of the mouth, which turns an "oh" into a grin.
            _lip = shapes.Part(PrimitiveType.Sphere, Calm, _cloud, Vector3.zero, Vector3.one);
            _lip.GetComponent<MeshRenderer>().sharedMaterial = _skin;
        }

        private void Puff(Shapes shapes, float x, float y, float z, float w, float h, float d)
        {
            Transform t = shapes.Part(PrimitiveType.Sphere, Calm, _cloud, new Vector3(x, y, z), new Vector3(w, h, d));
            t.GetComponent<MeshRenderer>().sharedMaterial = _skin;
        }

        private void Eye(Shapes shapes, float x, out Transform pupil)
        {
            shapes.Part(PrimitiveType.Sphere, Color.white, _cloud, new Vector3(x, 0.16f, -0.62f), new Vector3(0.46f, 0.52f, 0.3f));
            pupil = shapes.Part(PrimitiveType.Sphere, Ink, _cloud, new Vector3(x, 0.14f, -0.76f), new Vector3(0.2f, 0.24f, 0.12f));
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

        /// <summary>Where it holds its bolt: beside its face, on the side the camera sees.</summary>
        public Vector3 Grip { get { return _cloud.localPosition + _cloud.localRotation * new Vector3(1.35f, -0.75f, -1.1f); } }

        /// <summary>End of a run: swoops to the bolt, collects it and enjoys the moment.</summary>
        public void Snatch(Vector3 goal, Vector3 camera, float dt)
        {
            _sway += dt;
            Vector3 p = Vector3.Lerp(_cloud.localPosition, goal, 1f - Mathf.Exp(-dt * 7f));
            Pose(p, camera, Mood.Gloat, dt);
        }

        private void Pose(Vector3 position, Vector3 camera, Mood mood, float dt)
        {
            _cloud.localPosition = position;
            Vector3 away = position - camera;
            if (away.sqrMagnitude > 0.01f) _cloud.localRotation = Quaternion.LookRotation(away, Vector3.up);

            float follow = 1f - Mathf.Exp(-dt * 6f);
            _anger = Mathf.Lerp(_anger, mood == Mood.Fume ? 1f : 0f, follow);
            _smug = Mathf.Lerp(_smug, mood == Mood.Gloat ? 1f : 0f, follow);
            _skin.color = Color.Lerp(Color.Lerp(Calm, Angry, _anger), Smug, _smug);

            // Brows: inner ends down = furious, inner ends up = sulking, raised and level = smug.
            float tilt = Mathf.Lerp(Mathf.Lerp(20f, -28f, _anger), 8f, _smug);
            float lift = 0.52f + 0.16f * _smug - 0.08f * _anger;
            _leftBrow.localPosition = new Vector3(-0.44f, lift, -0.74f);
            _rightBrow.localPosition = new Vector3(0.44f, lift, -0.74f);
            _leftBrow.localRotation = Quaternion.Euler(0f, 0f, tilt);
            _rightBrow.localRotation = Quaternion.Euler(0f, 0f, -tilt);

            // Small pout, wide snarl, or a big open grin.
            float shout = 0.5f + 0.5f * Mathf.Sin(_sway * 9f);
            Vector3 pout = new Vector3(0.26f, 0.1f, 0.12f);
            Vector3 snarl = new Vector3(0.8f, 0.14f + 0.16f * shout, 0.14f);
            Vector3 grin = new Vector3(1.05f, 0.56f, 0.14f);
            _mouth.localScale = Vector3.Lerp(Vector3.Lerp(pout, snarl, _anger), grin, _smug);
            _mouth.localPosition = new Vector3(0f, Mathf.Lerp(-0.38f, -0.42f, _smug), -0.74f);
            _lip.gameObject.SetActive(_smug > 0.05f);
            _lip.localPosition = new Vector3(0f, -0.25f, -0.76f);
            _lip.localScale = new Vector3(1.2f * _smug, 0.42f, 0.2f);

            float glance = Mathf.Sin(_sway * 1.7f) * 0.07f;
            _leftPupil.localPosition = new Vector3(-0.42f + glance, 0.14f, -0.76f);
            _rightPupil.localPosition = new Vector3(0.42f + glance, 0.14f, -0.76f);

            float shake = 1f + 0.03f * _anger * Mathf.Sin(_sway * 21f) + 0.05f * _smug * Mathf.Sin(_sway * 8f);
            _cloud.localScale = new Vector3(1.25f * shake, 1.25f / shake, 1.25f);
        }
    }
}
