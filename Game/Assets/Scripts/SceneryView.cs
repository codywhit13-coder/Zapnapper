using System.Collections.Generic;
using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// Villages, windmills, balloons and kites floating beside the course.
    /// Only for looks: it never comes near the path and the rules know nothing about it.
    /// </summary>
    public sealed class SceneryView
    {
        private enum Kind { Village, Cliff, Mill, Beacon, Trees, Rocks, Balloon, Kite, Wreck, Spire, Hulk, Prow, Mast }

        private struct Prop
        {
            public Kind Kind;
            public double At;
            public Transform Whole, Turning;
            public Vector3 Rest;
            public float Yaw, Phase;
        }

        private const double Ahead = 150, Behind = 30;
        private const double Every = 9;
        // The biggest islands are the costliest things to draw, so only so many stand at once.
        private const int MostCliffs = 2, MostVillages = 5, MostWrecks = 4, MostHulks = 3, MostProws = 3;

        private readonly Shapes _shapes;
        private readonly PathMap _path;
        private readonly Effects _effects;
        private readonly List<Prop> _props = new List<Prop>();

        private Settings _settings;
        private Course _course;
        private uint _seed;
        private int _nextCorner;        // row number of the corner that ends the current leg
        private double _next, _legStart, _legEnd;
        private int _turnBefore, _turnAfter;
        private int _count;

        public SceneryView(Shapes shapes, PathMap path, Effects effects)
        {
            _shapes = shapes;
            _path = path;
            _effects = effects;
        }

        public void Begin(Course course, ulong seed, Settings settings)
        {
            _settings = settings;
            foreach (Prop p in _props) Remove(p);
            _props.Clear();
            _course = course;
            _seed = (uint)(seed ^ (seed >> 32));
            _nextCorner = -1;
            _legEnd = -40;
            _count = 0;
            _turnAfter = 0;
            NextLeg();
            _legStart = -1000;
        }

        private void NextLeg()
        {
            _turnBefore = _turnAfter;
            _legStart = _legEnd;
            _next = _legStart + 4;
            do _nextCorner++; while (_course[_nextCorner].Kind != RowKind.Corner);
            _legEnd = _course[_nextCorner].StartMm / 1000.0;
            _turnAfter = _course[_nextCorner].TurnDirection;
        }

        /// <summary>"known" is how far the path has been laid out.</summary>
        public void Show(double runnerMetres, double known)
        {
            double to = System.Math.Min(runnerMetres + Ahead, known);
            while (_next < to)
            {
                if (_next < _legEnd) { Place(_next); _next += Every; continue; }
                double after = _course[_nextCorner].EndMm / 1000.0;
                if (after > to) break;
                Backdrop();
                _legEnd = after;
                NextLeg();
            }
            for (int i = _props.Count - 1; i >= 0; i--)
            {
                if (_props[i].At > runnerMetres - Behind) continue;
                Remove(_props[i]);
                _props.RemoveAt(i);
            }
        }

        private void Remove(Prop p)
        {
            _shapes.Return(p.Whole.gameObject);
            if (p.Turning != null) _shapes.Return(p.Turning.gameObject);
        }

        private float Dice(int salt)
        {
            unchecked
            {
                uint h = _seed * 2654435761u ^ (uint)_count * 374761393u ^ (uint)salt * 668265263u;
                h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; h *= 3266489917u; h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        private void Place(double at)
        {
            _count++;
            int side = _count % 2 == 0 ? 1 : -1;
            double toCorner = _legEnd - at, fromCorner = at - _legStart;
            // The next stretch of path crosses this side soon, so keep it open to look at.
            bool inner = side == _turnAfter && toCorner < 75;
            if (side == _turnAfter && toCorner < 24) return;
            if (side == _turnBefore && fromCorner < 24) return;

            float pick = Dice(1);
            float across, up;
            Kind kind;
            if (inner)
            {
                int place = _settings.PlaceAt((long)(at * 1000.0));
                kind = place == 2 && pick < 0.6f ? Kind.Wreck : pick < 0.5f || place == 3 ? Kind.Rocks : Kind.Trees;
                across = Mathf.Lerp(12f, 20f, Dice(2));
                up = Mathf.Lerp(-11f, -8f, Dice(3));
                if (kind == Kind.Wreck) across = Mathf.Lerp(14f, 18f, Dice(2));
            }
            else if (Elsewhere(_settings.PlaceAt((long)(at * 1000.0)), pick, out kind, out across, out up)) { }
            else if (pick < 0.30f) { kind = Kind.Village; across = Mathf.Lerp(19f, 30f, Dice(2)); up = Mathf.Lerp(-8f, -2.5f, Dice(3)); }
            else if (pick < 0.42f) { kind = Kind.Cliff; across = Mathf.Lerp(30f, 42f, Dice(2)); up = Mathf.Lerp(-12f, -6f, Dice(3)); }
            else if (pick < 0.56f) { kind = Kind.Mill; across = Mathf.Lerp(13f, 19f, Dice(2)); up = Mathf.Lerp(-4.5f, -1.5f, Dice(3)); }
            else if (pick < 0.62f) { kind = Kind.Beacon; across = Mathf.Lerp(14f, 24f, Dice(2)); up = Mathf.Lerp(-6f, -2f, Dice(3)); }
            else if (pick < 0.74f) { kind = Kind.Trees; across = Mathf.Lerp(10f, 16f, Dice(2)); up = Mathf.Lerp(-6f, -1.5f, Dice(3)); }
            else if (pick < 0.82f) { kind = Kind.Rocks; across = Mathf.Lerp(8.5f, 15f, Dice(2)); up = Mathf.Lerp(-6f, 1f, Dice(3)); }
            else if (pick < 0.92f) { kind = Kind.Balloon; across = Mathf.Lerp(13f, 28f, Dice(2)); up = Mathf.Lerp(3f, 11f, Dice(3)); }
            else { kind = Kind.Kite; across = Mathf.Lerp(8f, 13f, Dice(2)); up = Mathf.Lerp(4.5f, 8f, Dice(3)); }
            Put(kind, at, side * across, up);
        }

        /// <summary>What stands beside the road in the later places. False = the usual villages and cliffs.</summary>
        private bool Elsewhere(int place, float pick, out Kind kind, out float across, out float up)
        {
            float a = Dice(2), b = Dice(3);
            if (place == 1)
            {
                // Windmills, wide open.
                if (pick < 0.50f) { kind = Kind.Mill; across = Mathf.Lerp(12f, 26f, a); up = Mathf.Lerp(-5f, -1f, b); }
                else if (pick < 0.66f) { kind = Kind.Trees; across = Mathf.Lerp(10f, 16f, a); up = Mathf.Lerp(-6f, -1.5f, b); }
                else if (pick < 0.84f) { kind = Kind.Kite; across = Mathf.Lerp(8f, 14f, a); up = Mathf.Lerp(4.5f, 9f, b); }
                else { kind = Kind.Village; across = Mathf.Lerp(22f, 32f, a); up = Mathf.Lerp(-8f, -4f, b); }
                return true;
            }
            if (place == 2)
            {
                // A graveyard of airships.
                if (pick < 0.26f) { kind = Kind.Wreck; across = Mathf.Lerp(13.5f, 17f, a); up = Mathf.Lerp(-4.5f, -1.5f, b); }
                else if (pick < 0.46f) { kind = Kind.Mast; across = Mathf.Lerp(9.5f, 15f, a); up = Mathf.Lerp(-5f, -1.5f, b); }
                else if (pick < 0.64f) { kind = Kind.Prow; across = Mathf.Lerp(12.5f, 18f, a); up = Mathf.Lerp(-5.5f, -2f, b); }
                else if (pick < 0.84f) { kind = Kind.Hulk; across = Mathf.Lerp(15f, 25f, a); up = Mathf.Lerp(8f, 14f, b); }
                else if (pick < 0.93f) { kind = Kind.Rocks; across = Mathf.Lerp(8.5f, 15f, a); up = Mathf.Lerp(-5f, 2f, b); }
                else { kind = Kind.Trees; across = Mathf.Lerp(10f, 16f, a); up = Mathf.Lerp(-6f, -1.5f, b); }
                return true;
            }
            if (place == 3)
            {
                // Nobody lives in the heart of the storm.
                if (pick < 0.62f) { kind = Kind.Spire; across = Mathf.Lerp(11f, 28f, a); up = Mathf.Lerp(-5f, 1f, b); }
                else { kind = Kind.Rocks; across = Mathf.Lerp(8f, 17f, a); up = Mathf.Lerp(-5f, 5f, b); }
                return true;
            }
            kind = Kind.Village; across = up = 0f;
            return false;
        }

        /// <summary>Something to look at straight ahead, beyond the bend.</summary>
        private void Backdrop()
        {
            _count++;
            double corner = _legEnd;
            float to = -_turnAfter * Mathf.Lerp(4f, 12f, Dice(2));
            int place = _settings.PlaceAt((long)(corner * 1000.0));
            if (place > 0) { Put(place == 1 ? Kind.Mill : place == 2 ? (Dice(1) < 0.5f ? Kind.Wreck : Kind.Prow) : Kind.Spire, corner - 0.01, to, place == 3 ? -2f : place == 2 ? 0.5f : -4f, place == 1 ? 24f : 30f); return; }
            Put(Dice(1) < 0.5f ? Kind.Cliff : Kind.Village, corner - 0.01, to, Dice(1) < 0.5f ? -14f : -6f, 40f);
        }

        private int Standing(Kind kind)
        {
            int n = 0;
            foreach (Prop p in _props) if (p.Kind == kind) n++;
            return n;
        }

        private void Put(Kind kind, double at, float across, float up, float beyond = 0f)
        {
            if (kind == Kind.Cliff && Standing(Kind.Cliff) >= MostCliffs) kind = Kind.Village;
            if (kind == Kind.Village && Standing(Kind.Village) >= MostVillages) kind = Kind.Beacon;
            if (kind == Kind.Wreck && Standing(Kind.Wreck) >= MostWrecks) kind = Kind.Mast;
            if (kind == Kind.Prow && Standing(Kind.Prow) >= MostProws) kind = Kind.Mast;
            if (kind == Kind.Hulk && Standing(Kind.Hulk) >= MostHulks) { kind = Kind.Rocks; up -= 11f; }
            float yaw;
            Vector3 place = _path.At(at, across, true, out yaw);
            place += PathMap.Forward(yaw) * beyond;
            place.y = up;
            Models m = _shapes.Models;
            Mesh mesh;
            float turn = Dice(4) * 360f, size = Mathf.Lerp(0.9f, 1.15f, Dice(5));
            switch (kind)
            {
                case Kind.Village: mesh = m.Villages[(int)(Dice(6) * 2.99f)]; break;
                case Kind.Cliff: mesh = m.Cliff; break;
                case Kind.Mill: mesh = m.Mill; turn = yaw + Mathf.Sign(across) * 28f; break;
                case Kind.Beacon: mesh = m.Lighthouse; break;
                case Kind.Trees: mesh = m.Tree; break;
                case Kind.Rocks: mesh = m.Islet; break;
                case Kind.Balloon: mesh = m.Balloon; break;
                case Kind.Wreck: mesh = m.Wreck; size *= 1.15f; turn = yaw + Mathf.Sign(across) * Mathf.Lerp(48f, 74f, Dice(8)); break;
                case Kind.Hulk: mesh = m.Hulk; turn = yaw + (Dice(8) < 0.5f ? 0f : 180f) + Mathf.Lerp(-22f, 22f, Dice(9)); break;
                case Kind.Prow: mesh = m.Prow; break;
                case Kind.Mast: mesh = m.Mast; break;
                case Kind.Spire: mesh = m.Spire; size *= 1f + 0.5f * Dice(8); break;
                default: mesh = m.Kite; turn = yaw + Mathf.Sign(across) * 20f; break;
            }
            var p = new Prop { Kind = kind, At = at, Rest = place, Yaw = turn, Phase = Dice(7) * 6.28f };
            p.Whole = _shapes.Take(mesh, place, Quaternion.Euler(0f, turn, 0f), Vector3.one * size).transform;
            if (kind == Kind.Mill)
            {
                Vector3 hub = place + Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 5.4f, -1.85f) * size;
                p.Turning = _shapes.Take(m.Sails, hub, Quaternion.Euler(0f, turn, 0f), Vector3.one * size).transform;
            }
            _props.Add(p);
        }

        public void Animate(float time)
        {
            foreach (Prop p in _props)
            {
                float t = time + p.Phase;
                switch (p.Kind)
                {
                    case Kind.Mill:
                        p.Turning.localRotation = Quaternion.Euler(0f, p.Yaw, 0f) * Quaternion.Euler(0f, 0f, t * 38f);
                        _effects.Glow(p.Rest + Vector3.up * 2.5f, 5f, Shapes.Warm, 0.16f);
                        break;
                    case Kind.Balloon:
                        p.Whole.localPosition = p.Rest + new Vector3(Mathf.Sin(t * 0.4f) * 0.8f, Mathf.Sin(t * 0.7f) * 0.7f, 0f);
                        _effects.Glow(p.Whole.localPosition + Vector3.down * 2.2f, 3.2f, Shapes.Warm, 0.3f + 0.08f * Mathf.Sin(t * 3f));
                        break;
                    case Kind.Kite:
                        p.Whole.localPosition = p.Rest + new Vector3(Mathf.Sin(t * 1.1f) * 0.7f, Mathf.Sin(t * 1.9f) * 0.4f, 0f);
                        p.Whole.localRotation = Quaternion.Euler(0f, p.Yaw, 0f) * Quaternion.Euler(14f, 0f, Mathf.Sin(t * 1.5f) * 18f);
                        break;
                    case Kind.Village:
                        _effects.Glow(p.Rest + Vector3.up * 1.5f, 11f, Shapes.Warm, 0.2f);
                        break;
                    case Kind.Cliff:
                        _effects.Glow(p.Rest + Vector3.up * 5f, 14f, Shapes.Warm, 0.16f);
                        break;
                    case Kind.Wreck:
                        _effects.Glow(p.Rest + Vector3.up * 1.2f, 4.5f, Shapes.Warm, 0.18f);
                        break;
                    case Kind.Hulk:
                        // Still afloat, rolling slowly with nobody at the wheel.
                        p.Whole.localPosition = p.Rest + Vector3.up * (Mathf.Sin(t * 0.45f) * 0.6f);
                        p.Whole.localRotation = Quaternion.Euler(0f, p.Yaw, 0f) * Quaternion.Euler(5f + 1.5f * Mathf.Sin(t * 0.33f), 0f, 4f * Mathf.Sin(t * 0.5f));
                        _effects.Glow(p.Whole.localPosition + Vector3.down * 4f, 3.6f, Shapes.Warm, 0.22f);
                        break;
                    case Kind.Prow:
                        _effects.Glow(p.Rest + Vector3.up * 2f, 4f, Shapes.Warm, 0.12f);
                        break;
                    case Kind.Mast:
                        // The lamp still burns; it leans 3.5 degrees, so the light is a little to one side.
                        float tall = p.Whole.localScale.y;
                        _effects.Glow(p.Rest + p.Whole.localRotation * new Vector3(-0.79f, 12.9f, 0f) * tall, 2.6f + 0.3f * Mathf.Sin(t * 1.7f), Shapes.Warm, 0.5f);
                        break;
                    case Kind.Spire:
                        // Now and then the mast draws a little lightning out of the air.
                        float tip = p.Whole.localScale.y * 13.3f;
                        Vector3 top = p.Rest + Vector3.up * tip;
                        float wait = Mathf.Repeat(t * 0.37f, 1f);
                        _effects.Glow(top, 1.6f, Shapes.Storm, 0.35f);
                        if (Choices.Calm || wait > 0.22f) break;
                        int shape = (int)(time * 15f);
                        Vector3 last = top;
                        for (int k = 1; k <= 5; k++)
                        {
                            Vector3 to = top + new Vector3((Mathf.PerlinNoise(shape * 3.1f + p.Phase, k * 1.7f) - 0.5f) * 1.1f * k, 1.7f * k, (Mathf.PerlinNoise(shape * 2.3f + p.Phase, k * 2.1f) - 0.5f) * k);
                            _effects.Streak(last, to, 0.13f, new Color(2.0f, 1.5f, 4.6f, 0f));
                            last = to;
                        }
                        break;
                    case Kind.Beacon:
                        _effects.Glow(p.Rest + Vector3.up * 8.2f, 4f + 0.5f * Mathf.Sin(t * 2f), Shapes.Warm, 0.55f);
                        break;
                }
            }
        }
    }
}
