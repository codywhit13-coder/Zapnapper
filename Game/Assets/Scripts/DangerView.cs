using System.Collections.Generic;
using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// Draws the dangers that move: lightning that strikes a lane, walls of lightning, windmill sails that swing
    /// down and cargo that drifts in. Everything here only shows what the course already decided: each one is in its
    /// final place, and marked, well before the runner gets there.
    /// </summary>
    public sealed class DangerView
    {
        private struct Blow { public Row Row; public Vector3 At, Forward, Right; public bool Heard; }

        private struct Mover { public Row Row; public Transform Box, Balloon; public Vector3 Rest, Away; public float Yaw, Swing; public int Side; }

        private readonly Effects _effects;
        private readonly Shapes _shapes;
        private readonly float _lane;
        private readonly List<Blow> _blows = new List<Blow>();
        private readonly List<Mover> _movers = new List<Mover>();

        private static readonly Color Mark = new Color(3.6f, 1.15f, 0.25f, 0f), MarkCore = new Color(3.2f, 2.8f, 2.4f, 0f);
        private static readonly Color Zap = new Color(1.6f, 2.8f, 5.2f, 0f), ZapCore = new Color(4.5f, 5.2f, 6.5f, 0f);
        private static readonly Color LowWall = new Color(4.2f, 2.9f, 0.45f, 0f), HighWall = new Color(0.8f, 2.4f, 4.6f, 0f);

        /// <summary>Metres a second, to know how soon the runner arrives.</summary>
        public float Speed = 12.5f;
        /// <summary>Where the cloud's lightning comes from while it attacks.</summary>
        public Vector3 Source;
        /// <summary>High in the air nothing strikes.</summary>
        public bool Flying;

        /// <summary>A blow has just landed, for its thunder. Read once.</summary>
        public bool Thunder { get { bool was = _thunder; _thunder = false; return was; } }
        private bool _thunder;

        public DangerView(Shapes shapes, Effects effects, float lane)
        {
            _shapes = shapes;
            _effects = effects;
            _lane = lane;
        }

        public void Clear()
        {
            for (int i = 0; i < _movers.Count; i++) if (_movers[i].Balloon != null) _shapes.Return(_movers[i].Balloon.gameObject);
            _movers.Clear();
            _blows.Clear();
            _thunder = false;
        }

        public void AddBlow(Row row, Vector3 at, float yaw)
        {
            _blows.Add(new Blow { Row = row, At = at, Forward = PathMap.Forward(yaw), Right = PathMap.Right(yaw) });
        }

        /// <summary>A sail on a post beside the road. side -1 = the post stands on the left.</summary>
        public void AddSail(Row row, Transform arm, float yaw, int side)
        {
            _movers.Add(new Mover { Row = row, Box = arm, Rest = arm.localPosition, Yaw = yaw, Side = side });
        }

        public void AddCargo(Row row, Transform crate, float yaw, int slot)
        {
            Vector3 rest = crate.localPosition;
            // It comes from outside, so it never crosses the free lane; for the middle lane it comes from above.
            Vector3 away = slot == 1 ? Vector3.up * 5.5f : PathMap.Right(yaw) * ((slot - 1) * 5f) + Vector3.up * 2.2f;
            Transform balloon = _shapes.Take(_shapes.Models.CargoBalloon, rest, Quaternion.Euler(0f, yaw, 0f), Vector3.one).transform;
            _movers.Add(new Mover { Row = row, Box = crate, Balloon = balloon, Rest = rest, Away = away, Yaw = yaw });
        }

#if UNITY_STANDALONE || UNITY_EDITOR
        /// <summary>For the PC check: does lightning, or a sail, stand for what is in this lane?</summary>
        public bool Shows(Row row, int slot)
        {
            // Lightning is the only danger in a struck lane. Anything to jump or slide past needs a shape of its own.
            foreach (Blow b in _blows) if (b.Row == row) return row.Danger == Danger.Gust || row.Hazards[slot] == Hazard.Block;
            foreach (Mover m in _movers) if (m.Row == row && m.Balloon == null) return true;
            return false;
        }
#endif

        public void Animate(double runnerMetres, float time, float dt)
        {
            float pace = Mathf.Max(Speed, 1f);
            for (int i = _movers.Count - 1; i >= 0; i--)
            {
                Mover m = _movers[i];
                float left = (float)(m.Row.StartMm / 1000.0 - runnerMetres) / pace;
                bool over = m.Row.EndMm / 1000.0 < runnerMetres - 0.6 || m.Row.Cleared || !m.Box.gameObject.activeSelf;
                if (over)
                {
                    if (m.Balloon != null)
                    {
                        // Let go of its load, it shoots up.
                        m.Swing += dt;
                        m.Balloon.localPosition += Vector3.up * (dt * (6f + 10f * m.Swing));
                        _movers[i] = m;
                        if (m.Swing < 0.6f) continue;
                        _shapes.Return(m.Balloon.gameObject);
                    }
                    _movers.RemoveAt(i);
                    continue;
                }
                // Settled more than a second before you arrive.
                float t = Mathf.Clamp01((3.0f - left) / 1.6f), on = 1f - (1f - t) * (1f - t) * (1f + 1.2f * Mathf.Sin(t * 6.28f) * t);
                if (m.Balloon == null)
                {
                    m.Box.localRotation = Quaternion.Euler(0f, m.Yaw, 0f) * Quaternion.Euler(0f, 0f, m.Side * -(78f * (1f - on)));
                    continue;
                }
                float bob = Choices.Calm ? 0f : 0.05f * Mathf.Sin(time * 2.6f + m.Rest.x);
                Vector3 p = m.Rest + m.Away * (1f - on) + Vector3.up * Mathf.Max(0f, bob);
                m.Box.localPosition = p;
                m.Balloon.localPosition = p;
                m.Balloon.localRotation = Quaternion.Euler(Mathf.Sin(time * 1.7f) * 3f, m.Yaw, (1f - on) * 14f + Mathf.Sin(time * 2.1f) * 3f);
                if (on < 0.98f) _effects.Shade(new Vector3(m.Rest.x, 0.03f, m.Rest.z) + PathMap.Right(m.Yaw) * -1.1f, new Vector3(m.Rest.x, 0.03f, m.Rest.z) + PathMap.Right(m.Yaw) * 1.1f, 1.1f, 0.8f * t);
            }

            for (int i = _blows.Count - 1; i >= 0; i--)
            {
                Blow b = _blows[i];
                float left = (float)(b.Row.StartMm / 1000.0 - runnerMetres) / pace;
                if (left < -0.35f || b.Row.Cleared) { _blows.RemoveAt(i); continue; }
                if (left > 3.4f) continue;
                if (!b.Heard && left < 0.45f)
                {
                    b.Heard = true;
                    _blows[i] = b;
                    if (!Flying) _thunder = true;
                }
                float on = Mathf.Clamp01((3.4f - left) / 0.5f);
                if (b.Row.Danger == Danger.Strike)
                {
                    for (int slot = 0; slot < 3; slot++)
                        if (b.Row.Hazards[slot] == Hazard.Block) Strike(b, b.At + b.Right * ((slot - 1) * _lane), left, on, time, i * 3 + slot);
                }
                else Wall(b, left, on, time, i);
            }
        }

        private static float Wild(float a, float b) { return Mathf.PerlinNoise(a * 0.731f + 3.1f, b * 1.93f + 7.7f) - 0.5f; }

        /// <summary>A burning cross in a ring on the stones, and then the lightning.</summary>
        private void Strike(Blow b, Vector3 at, float left, float on, float time, int salt)
        {
            at.y = 0.06f;
            float near = Mathf.Clamp01(1f - left / 2.6f);
            float beat = Choices.Calm ? 0.85f : 0.72f + 0.28f * Mathf.Sin(time * Mathf.Lerp(5f, 13f, near));
            float strong = on * beat * Mathf.Clamp01(1f + left * 6f);
            const int around = 12;
            float radius = Mathf.Lerp(1.35f, 1.02f, near);
            Vector3 last = at + b.Right * radius;
            for (int k = 1; k <= around; k++)
            {
                float a = k * Mathf.PI * 2f / around;
                Vector3 p = at + b.Right * (Mathf.Cos(a) * radius) + b.Forward * (Mathf.Sin(a) * radius);
                _effects.Join(last, p, 0.075f, Mark * strong);
                last = p;
            }
            Vector3 one = (b.Right + b.Forward) * 0.6f, two = (b.Right - b.Forward) * 0.6f;
            _effects.Streak(at - one, at + one, 0.13f, MarkCore * strong);
            _effects.Streak(at - two, at + two, 0.13f, MarkCore * strong);
            _effects.Ground(at, 1.9f, Shapes.Block, 0.75f * strong, true);
            // A thin line up to the sky, so the lane can be told from far away.
            _effects.Streak(at, at + Vector3.up * 5f, 0.05f, Mark * (0.45f * strong));

            if (Flying || left > 0.42f || left < -0.12f) return;
            float hot = Mathf.Clamp01((0.42f - left) / 0.05f) * Mathf.Clamp01((left + 0.12f) / 0.12f);     // gone before it passes the camera
            Vector3 from = b.Row.Attack ? Source : at + Vector3.up * 16f + b.Forward * 3f;
            int shape = Choices.Calm ? 0 : (int)(time * 9f);
            last = at;
            const int parts = 11;
            Vector3 way = from - at;
            Vector3 side = Vector3.Cross(way, Vector3.up).normalized;
            for (int k = 1; k <= parts; k++)
            {
                float t = k / (float)parts, wide = 1.5f * Mathf.Sin(Mathf.Min(t * 1.6f, 1f) * Mathf.PI * 0.5f) * (1f - 0.5f * t);
                Vector3 p = at + way * t + side * (Wild(shape * 5.3f + salt, k) * wide * 1.6f) + Vector3.up * (Wild(shape * 3.1f + salt, k + 40) * wide);
                _effects.Join(last, p, 0.30f, Zap * (0.5f * hot));
                _effects.Join(last, p, 0.10f, ZapCore * hot);
                if (k == 4 || k == 7)
                {
                    Vector3 fork = p + new Vector3(Wild(shape + salt, k + 80) * 3f, -1.4f, Wild(shape + salt, k + 90) * 2f);
                    _effects.Streak(p, fork, 0.07f, Zap * (0.8f * hot));
                }
                last = p;
            }
            _effects.Glow(at + Vector3.up * 0.3f, 1.7f, Shapes.Bolt, 0.9f * hot);
            _effects.Ground(at, 2.6f, Shapes.Bolt, 0.8f * hot, true);
        }

        /// <summary>A wall of lightning the cloud throws down the road. Yellow and low: jump. Blue and high: slide.</summary>
        private void Wall(Blow b, float left, float on, float time, int salt)
        {
            bool low = b.Row.Hazards[0] == Hazard.Low;
            float gone = Mathf.Clamp01(1f + left * 5f);
            // It rushes to meet you and is in its true place just before you get there.
            Vector3 at = b.At + b.Forward * (Mathf.Max(0f, left - 0.35f) * 5f);
            float strong = on * gone * (Flying ? 0.25f : 1f);
            if (strong <= 0f) return;
            Vector3 across = b.Right * 3.9f;
            int shape = Choices.Calm ? 0 : (int)(time * 7f);
            Color color = low ? LowWall : HighWall;
            // The vapour that carries it, dark, so that the lightning stands out from the road.
            for (int k = -3; k <= 3; k++)
            {
                Vector3 p = at + across * (k / 3.2f);
                p.y = low ? 0.40f : 2.15f + 0.10f * Mathf.Sin(time * 3f + k);
                _effects.Puff(p, low ? 0.72f : 1.05f, new Color(0.05f, 0.06f, 0.085f), 0.62f * strong);
            }
            for (int line = 0; line < (low ? 2 : 3); line++)
            {
                float height = low ? 0.28f + 0.46f * line : 1.42f + 0.55f * line;
                Vector3 last = at - across + Vector3.up * height;
                for (int k = 1; k <= 8; k++)
                {
                    float wild = k == 8 ? 0f : Wild(shape * 2.7f + line * 11f + salt, k) * 0.34f;
                    Vector3 p = at + across * (k / 4f - 1f) + Vector3.up * (height + wild);
                    _effects.Join(last, p, 0.10f, color * strong);
                    last = p;
                }
            }
            // The same marks as on every barricade and sailcloth: up, or down.
            float mark = low ? 0.62f : 1.95f, tip = low ? 0.42f : -0.42f;
            for (int k = -1; k <= 1; k++)
            {
                Vector3 p = at + b.Right * (k * _lane) + Vector3.up * mark - b.Forward * 0.25f, point = p + Vector3.up * (tip * 0.5f), foot = p - Vector3.up * (tip * 0.5f);
                _effects.Join(foot - b.Right * 0.36f, point, 0.085f, MarkCore * strong);
                _effects.Join(foot + b.Right * 0.36f, point, 0.085f, MarkCore * strong);
            }
            for (int end = -1; end <= 1; end += 2) _effects.Glow(at + across * end + Vector3.up * (low ? 0.5f : 1.95f), 0.9f, low ? Shapes.Spark : Shapes.Bolt, 0.8f * strong);
            at.y = 0.03f;
            _effects.Ground(at - b.Right * _lane, 2.4f, low ? Shapes.Spark : Shapes.Bolt, 0.4f * strong, true);
            _effects.Ground(at + b.Right * _lane, 2.4f, low ? Shapes.Spark : Shapes.Bolt, 0.4f * strong, true);
        }
    }
}
