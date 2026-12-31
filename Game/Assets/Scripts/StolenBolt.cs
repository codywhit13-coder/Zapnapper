using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// The stolen lightning, on the prefab Resources/StolenBolt. A jagged line that never
    /// sits still, small arcs that leap off it, a flickering blue light, sparks and ozone smoke.
    /// It knows nothing about the rules: whoever owns it says how charged it is.
    /// </summary>
    public sealed class StolenBolt : MonoBehaviour
    {
        private const int Points = 19, ArcPoints = 7;

        [SerializeField] private LineRenderer _line;
        [SerializeField] private LineRenderer[] _arcs;
        [SerializeField] private Light _light;
        [SerializeField] private float _brightness = 9f;
        [SerializeField] private float _reach = 8f;

        // The shape everyone knows as lightning, from top to tip. The jitter plays around it.
        private static readonly Vector2[] Zigzag =
        {
            new Vector2(0.13f, 0.72f), new Vector2(-0.09f, 0.20f), new Vector2(0.12f, 0.12f), new Vector2(-0.07f, -0.24f), new Vector2(0.08f, -0.31f), new Vector2(-0.10f, -0.76f)
        };

        private readonly Vector3[] _rest = new Vector3[Points], _goal = new Vector3[Points], _now = new Vector3[Points];
        private readonly Vector3[] _arc = new Vector3[ArcPoints];
        private readonly System.Random _dice = new System.Random(9);
        private Material _glow;

        /// <summary>1 = gone down the cloud's throat: only its light is left.</summary>
        public float Swallowed { get; set; }
        private float _time, _jolt, _spark, _smoke;
        private float[] _arcLeft;

        /// <summary>Used once, when the prefab is made.</summary>
        public void Assemble(LineRenderer line, LineRenderer[] arcs, Light light) { _line = line; _arcs = arcs; _light = light; }

        private void Awake()
        {
            int parts = Zigzag.Length - 1;
            for (int i = 0; i < Points; i++)
            {
                float at = i / (float)(Points - 1) * parts;
                int k = Mathf.Min((int)at, parts - 1);
                _rest[i] = _now[i] = _goal[i] = Vector2.Lerp(Zigzag[k], Zigzag[k + 1], at - k);
            }
            _glow = new Material(_line.sharedMaterial);     // its own, because its power changes
            _line.sharedMaterial = _glow;
            _line.positionCount = Points;
            _arcLeft = new float[_arcs.Length];
            foreach (LineRenderer arc in _arcs)
            {
                arc.sharedMaterial = _glow;
                arc.positionCount = ArcPoints;
                arc.enabled = false;
            }
        }

        /// <summary>Its colour: glow is what surrounds the white core, light is what falls on the road.</summary>
        public void Wear(Color glow, Color light)
        {
            Color g = glow.linear;
            // Every colour is about as bright as the blue it was made in.
            g *= 0.93f / Mathf.Max(0.05f, 0.2126f * g.r + 0.7152f * g.g + 0.0722f * g.b);
            float most = Mathf.Max(g.r, Mathf.Max(g.g, g.b));
            if (most > 3.4f) g *= 3.4f / most;
            _glow.SetColor("_Sheath", new Color(g.r, g.g, g.b, 1f));
            _glow.SetColor("_Core", new Color(7f + 1.2f * g.r, 7.6f + 0.6f * g.g, 7f + 1f * g.b, 1f));
            float shine = 0.70f / (0.2126f * light.r + 0.7152f * light.g + 0.0722f * light.b);
            _light.color = new Color(light.r * shine, light.g * shine, light.b * shine, 1f);
            _sparkle = new Color(0.7f + g.r * 1.1f, 1.0f + g.g * 0.9f, 1.0f + g.b, 0f);
        }

        private Color _sparkle = new Color(0.9f, 2.0f, 4.2f, 0f);

        private float Dice(float from, float to) { return from + (float)_dice.NextDouble() * (to - from); }

        private Vector3 Scatter(float by) { return new Vector3(Dice(-by, by), Dice(-by, by), Dice(-by, by)); }

        /// <summary>charge 0 to 1, or up to 2 when held past full. gloom 1 = back in the cloud's grip, and dimmer for it. calm = Reduced motion.</summary>
        public void Animate(float charge, float gloom, float dt, bool calm)
        {
            _time += dt;
            float power = Mathf.Lerp(0.55f, 1.15f, charge) * Mathf.Lerp(1f, 0.75f, gloom);

            // Thirty new shapes a second; far fewer, and gliding from one to the next, when calm.
            _jolt -= dt;
            if (_jolt <= 0f)
            {
                _jolt = calm ? 0.16f : 0.033f;
                float wild = Mathf.Lerp(0.028f, 0.075f, charge) * (calm ? 0.6f : 1f);
                for (int i = 0; i < Points; i++) _goal[i] = _rest[i] + Scatter(i == 0 || i == Points - 1 ? wild * 0.5f : wild);
                for (int i = 0; i < _arcs.Length; i++) Leap(i, charge, calm);
            }
            float follow = 1f - Mathf.Exp(-dt * (calm ? 9f : 70f));
            for (int i = 0; i < Points; i++) _now[i] = Vector3.Lerp(_now[i], _goal[i], follow);
            _line.SetPositions(_now);
            float extra = Mathf.Clamp01(charge - 1f);       // held on to past full
            _line.widthMultiplier = Mathf.Lerp(0.26f, 0.40f, charge) * (1f + 0.3f * extra);
            _line.widthMultiplier *= 1f - Swallowed;
            _line.enabled = Swallowed < 1f;
            _glow.SetFloat("_Power", power * (1f - 0.6f * Swallowed));
            transform.localScale = (1f - 0.9f * Swallowed) * Vector3.one * Mathf.Lerp(0.86f, 1.12f, charge) * (1f + 0.16f * extra);

            for (int i = 0; i < _arcs.Length; i++)
            {
                _arcLeft[i] -= dt;
                if (_arcLeft[i] <= 0f || Swallowed > 0.5f) _arcs[i].enabled = false;
            }

            // Small, smooth flicker. The light covers a good part of the screen, so it must never strobe.
            float flicker = (Mathf.PerlinNoise(_time * (calm ? 1.5f : 9f), 0.3f) - 0.5f) * (calm ? 0.06f : 0.26f);
            _light.intensity = _brightness * power * (1f - 0.45f * Swallowed) * (1f + flicker);
            _light.range = _reach * Mathf.Lerp(0.8f, 1f, charge) * (1f + flicker * 0.3f);
        }

        /// <summary>Now and then an arc jumps from the bolt into the air around it.</summary>
        private void Leap(int which, float charge, bool calm)
        {
            if (_arcLeft[which] > 0f || Dice(0f, 1f) > (calm ? 0.05f : Mathf.Lerp(0.07f, 0.24f, charge))) return;
            _arcLeft[which] = calm ? 0.25f : Dice(0.05f, 0.13f);
            Vector3 from = _rest[_dice.Next(1, Points - 1)];
            Vector3 to = from + new Vector3(Dice(-1f, 1f), Dice(-0.7f, 0.7f), Dice(-0.6f, 0.6f)).normalized * Dice(0.25f, Mathf.Lerp(0.4f, 0.75f, charge));
            for (int i = 0; i < ArcPoints; i++)
            {
                float t = i / (float)(ArcPoints - 1);
                _arc[i] = Vector3.Lerp(from, to, t) + Scatter(0.07f * Mathf.Sin(t * Mathf.PI));
            }
            _arcs[which].SetPositions(_arc);
            _arcs[which].widthMultiplier = Dice(0.07f, 0.13f);
            _arcs[which].enabled = true;
        }

        /// <summary>Sparks and a wisp of ozone smoke, drawn by the game's pooled effects.</summary>
        public void Trail(Effects effects, Vector3 origin, Vector3 forward, float speed, float charge, float dt, bool calm)
        {
            Vector3 at = transform.position - origin;
            _spark -= dt * Mathf.Lerp(0.35f, 1f, charge);
            while (_spark <= 0f)
            {
                _spark += calm ? 0.16f : 0.05f;
                Vector3 from = at + transform.rotation * (_rest[_dice.Next(Points)] * transform.localScale.x);
                effects.Throw(from, Scatter(1.8f) + Vector3.up * 0.9f + forward * (speed * 0.45f), Dice(0.2f, 0.45f), 0.016f, _sparkle, 7f, 0f, true);
            }
            _smoke -= dt;
            if (_smoke > 0f) return;
            _smoke = 0.075f;
            effects.Throw(at + Vector3.up * Dice(-0.3f, 0.5f), forward * (speed * 0.35f) + Vector3.up * 0.5f + Scatter(0.25f), 0.7f, 0.12f,
                new Color(0.10f, 0.15f, 0.22f, 0.16f), 0f, 0.55f);
        }
    }
}
