using UnityEngine;

namespace Runner.Game
{
    /// <summary>The stolen bolt. It wriggles, glances about, gets cheekier as it charges, and sulks when caught.</summary>
    public sealed class BoltView
    {
        public readonly Transform Whole;
        private readonly Transform _shape, _leftPupil, _rightPupil, _leftLid, _rightLid, _mouth;
        private readonly Material _skin;
        private float _time, _blink = 2f;

        public BoltView(Shapes shapes, Transform parent)
        {
            Whole = new GameObject("Bolt").transform;
            Whole.SetParent(parent, false);
            _shape = new GameObject("Shape").transform;
            _shape.SetParent(Whole, false);
            _skin = shapes.OwnMaterial();

            var s = new Sculpt();
            s.Paint(Color.white, 0.35f);
            s.Slab(new[] { new Vector2(0.00f, 0.62f), new Vector2(0.32f, 0.62f), new Vector2(0.13f, 0.02f), new Vector2(-0.25f, 0.02f) }, 0f, 0.17f);
            s.Slab(new[] { new Vector2(-0.05f, 0.15f), new Vector2(0.31f, 0.15f), new Vector2(-0.19f, -0.64f) }, 0f, 0.168f);
            shapes.Part(s.Done("bolt"), _shape, Vector3.zero, _skin);

            // The face looks back, at the player and at the cloud.
            var white = new Sculpt().Paint(Color.white, 0.85f).Ball(0f, 0f, 0f, 0.082f, 0.095f, 0.05f, 10).Done("eye");
            var pupil = new Sculpt().Paint(Shapes.Ink).Ball(0f, 0f, 0f, 0.038f, 0.048f, 0.02f, 8).Done("pupil");
            var lid = new Sculpt().Paint(Color.white, 0.35f).Box(0f, 0.05f, 0f, 0.18f, 0.1f, 0.075f, 0.02f).Done("lid");
            shapes.Part(white, _shape, new Vector3(-0.045f, 0.36f, -0.09f));
            shapes.Part(white, _shape, new Vector3(0.13f, 0.38f, -0.09f));
            _leftPupil = shapes.Part(pupil, _shape, Vector3.zero);
            _rightPupil = shapes.Part(pupil, _shape, Vector3.zero);
            _leftLid = shapes.Part(lid, _shape, Vector3.zero, _skin);
            _rightLid = shapes.Part(lid, _shape, Vector3.zero, _skin);
            _mouth = shapes.Part(new Sculpt().Paint(Shapes.Ink).Ball(0f, 0f, 0f, 0.05f, 0.05f, 0.025f, 8).Done("mouth"), _shape, new Vector3(0.0f, 0.2f, -0.09f));
        }

        /// <summary>charge 0 to 1. gloom 1 = caught and unhappy about it.</summary>
        public void Animate(float charge, float gloom, float dt, bool calm)
        {
            float lively = Mathf.Lerp(5f, calm ? 9f : 17f, charge);
            _time += dt * lively;
            Color skin = charge < 0.5f ? Color.Lerp(Shapes.DullBolt, Shapes.Bolt, charge * 2f) : Color.Lerp(Shapes.Bolt, Shapes.FullBolt, charge * 2f - 1f);
            _skin.color = skin;
            _skin.SetFloat("_Glow", Mathf.Lerp(0.15f, 0.65f, charge));

            float size = Mathf.Lerp(0.92f, 1.35f, charge);
            float squash = 1f + Mathf.Sin(_time * 1.9f) * Mathf.Lerp(0.03f, 0.09f, charge);
            _shape.localScale = new Vector3(size / squash, size * squash, size);
            _shape.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_time) * Mathf.Lerp(5f, 15f, charge) - 10f);

            _blink -= dt;
            if (_blink < -0.12f) _blink = 1.6f + 1.8f * Mathf.PerlinNoise(_time, 0.3f);
            float shut = _blink < 0f ? 1f : Mathf.Max(gloom * 0.5f, 0.12f * (1f - charge));
            float glance = Mathf.Sin(_time * 0.23f) * 0.03f, down = -0.02f * gloom;
            _leftPupil.localPosition = new Vector3(-0.045f + glance, 0.36f + down, -0.135f);
            _rightPupil.localPosition = new Vector3(0.13f + glance, 0.38f + down, -0.135f);
            Lid(_leftLid, -0.045f, 0.36f, shut, gloom * 16f);
            Lid(_rightLid, 0.13f, 0.38f, shut, gloom * -16f);
            // A small smile that becomes an excited "oh!".
            _mouth.localScale = Vector3.Lerp(new Vector3(1.1f, 0.35f, 1f), new Vector3(0.95f, 1.15f, 1f), charge * (1f - gloom));
        }

        private static void Lid(Transform lid, float x, float y, float shut, float tilt)
        {
            lid.gameObject.SetActive(shut > 0.02f);
            lid.localPosition = new Vector3(x, y + Mathf.Lerp(0.1f, -0.05f, shut), -0.115f);
            lid.localRotation = Quaternion.Euler(0f, 0f, tilt);
            lid.localScale = new Vector3(1f, 1f + shut, 1f);
        }
    }
}
