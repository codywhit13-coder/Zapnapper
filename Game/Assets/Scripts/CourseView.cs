using System.Collections.Generic;
using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>Builds the visible course ahead of the runner and clears it away behind.</summary>
    public sealed class CourseView
    {
        // Top speed is 23 m/s, so this is over 6 seconds of warning. The haze hides the far end.
        private const double AheadMetres = 150;
        private const double BehindMetres = 14;

        private struct Piece
        {
            public double EndMetres;
            public GameObject Box;
            public Row Hazard;          // the row this is an obstacle of, or null
            public Hazard Kind;
            public float HalfLength;    // of an obstacle
        }

        private struct SparkBox
        {
            public Row Row;
            public int Bit;
            public Transform Box;
        }

        private struct RingHoop
        {
            public Ring Ring;
            public Transform Hoop;
            public float Pop;           // seconds since it was collected
        }

        private struct Lamp
        {
            public double At;
            public Vector3 Light, Pool, Foot;
            public Color Color;
            public bool Post;           // a street lamp, which lights the stones around it
        }

        private const float PopTime = 0.3f;
        private const float SinkTime = 0.7f;

        private readonly Shapes _shapes;
        private readonly PathMap _path;
        private readonly Settings _settings;
        private readonly float _lane;
        private readonly float _width;
        private readonly Queue<Piece> _pieces = new Queue<Piece>();
        private readonly List<SparkBox> _sparks = new List<SparkBox>();
        private readonly List<RingHoop> _rings = new List<RingHoop>();
        private readonly Queue<Lamp> _lamps = new Queue<Lamp>();
        private readonly Effects _effects;
        private readonly Models _models;
        private readonly SceneryView _scenery;
        public readonly DangerView Dangers;
        private float _sink = -1f;      // seconds since a landing stretch began to clear

        private Course _course;
        private int _nextRow;
        private double _floorDone;
        private int _tile;

        public CourseView(Shapes shapes, PathMap path, Settings settings, Effects effects)
        {
            _shapes = shapes;
            _models = shapes.Models;
            _effects = effects;
            _scenery = new SceneryView(shapes, path, effects);
            _path = path;
            _settings = settings;
            _lane = settings.LaneWidthMm / 1000f;
            Dangers = new DangerView(shapes, effects, _lane);
            _width = _lane * 3f;
        }

        /// <summary>On while the title is shown. A spark near its camera would fill the screen, so they wait, then grow.</summary>
        public bool Posing;
        private float _awake = 1f;

        public void Begin(Course course, ulong seed, bool title)
        {
            MarkBest(0);
            Posing = title;
            _awake = title ? 0f : 1f;
            while (_pieces.Count > 0) _shapes.Return(_pieces.Dequeue().Box);
            _lamps.Clear();
            Dangers.Clear();
            _sparks.Clear();
            RemoveRings();
            _sink = -1f;
            _path.Clear();
            _course = course;
            _nextRow = 0;
            _floorDone = -BehindMetres;
            _tile = 0;
            _scenery.Begin(course, seed, _settings);
            Show(0);
        }

        public void Show(double runnerMetres)
        {
            while (_course[_nextRow].StartMm / 1000.0 < runnerMetres + AheadMetres) Build(_course[_nextRow++]);
            while (_pieces.Count > 0 && _pieces.Peek().EndMetres < runnerMetres - BehindMetres)
                _shapes.Return(_pieces.Dequeue().Box);
            while (_lamps.Count > 0 && _lamps.Peek().At < runnerMetres - 9) _lamps.Dequeue();
            _scenery.Show(runnerMetres, _floorDone);
        }

        /// <summary>Puts up the rings and clears the landing stretch.</summary>
        public void GlideStarted(Glide glide)
        {
            RemoveRings();
            foreach (Ring ring in glide.Rings) _rings.Add(BuildRing(ring));
            for (int i = _nextRow - 1; i >= 0 && _course[i].EndMm > glide.StartMm; i--)
                if (_course[i].Cleared && _course[i].Kind == RowKind.Gap) Bridge(_course[i]);
            _sink = 0f;
        }

        /// <summary>Moves the small things: spinning sparks, popping rings, sinking obstacles.</summary>
        public void Animate(double runnerMetres, float time, float dt)
        {
            _scenery.Animate(time);
            DrawBest(runnerMetres);
            ShadeObstacles(runnerMetres);
            Dangers.Animate(runnerMetres, time, dt);
            int lit = 0;
            foreach (Lamp lamp in _lamps)
            {
                float flicker = 0.9f + 0.1f * Mathf.Sin(time * 7f + (float)lamp.At);
                if (lamp.Post && lamp.At < runnerMetres + 70)
                {
                    _effects.Shade(lamp.Foot + Vector3.left * 0.45f, lamp.Foot + Vector3.right * 0.45f, 0.45f, 0.75f);
                    if (lit < 8)
                    {
                        // Fades in far ahead and out behind the camera, so no lamp switches on or off in view.
                        float on = Mathf.Clamp01((float)(runnerMetres + 70 - lamp.At) / 20f) * Mathf.Clamp01((float)(lamp.At - runnerMetres + 9) / 2.5f);
                        int four = lit / 4, one = lit % 4;
                        _lampX[four][one] = lamp.Light.x;
                        _lampY[four][one] = lamp.Light.y;
                        _lampZ[four][one] = lamp.Light.z;
                        _lampOn[four][one] = LampStrength * flicker * on;
                        lit++;
                    }
                }
                _effects.Glow(lamp.Light, 1.25f, lamp.Color, 0.5f * flicker);
                _effects.Ground(lamp.Pool, 2.3f, lamp.Color, 0.30f * flicker, true);
                _effects.Shine(lamp.Pool, 3.0f, 0.24f, lamp.Color, 0.55f * flicker);
            }

            for (; lit < 8; lit++) _lampOn[lit / 4][lit % 4] = 0f;
            Shader.SetGlobalVectorArray("_LampX", _lampX);
            Shader.SetGlobalVectorArray("_LampY", _lampY);
            Shader.SetGlobalVectorArray("_LampZ", _lampZ);
            Shader.SetGlobalVectorArray("_LampOn", _lampOn);

            _awake = Posing ? 0f : Mathf.MoveTowards(_awake, 1f, dt / 0.5f);
            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                SparkBox s = _sparks[i];
                bool gone = (s.Row.SparksTaken & (1 << s.Bit)) != 0;
                if (gone) s.Box.gameObject.SetActive(false);
                // Once behind the runner the box may be reused for something else, so let go of it.
                if (gone || s.Row.SparksMm[s.Bit] / 1000.0 < runnerMetres - 2) _sparks.RemoveAt(i);
                else
                {
                    float phase = time * 3f + s.Bit * 0.7f;
                    s.Box.localRotation = Quaternion.Euler(0f, time * 170f + s.Bit * 40f, 0f);
                    Vector3 at = s.Box.localPosition;
                    SparkKind kind = s.Row.SparkKind;
                    at.y = (kind == SparkKind.Big ? 1.25f : 0.95f) + 0.1f * Mathf.Sin(phase);
                    s.Box.localPosition = at;
                    s.Box.localScale = Vector3.one * _awake;
                    if (_awake <= 0f) continue;
                    if (kind == SparkKind.Plain) _effects.Glow(at, 0.62f * _awake, Shapes.Spark, 0.55f);
                    else if (kind == SparkKind.Storm)
                    {
                        _effects.Glow(at, 0.95f * _awake, Shapes.Storm, 0.7f);
                        if (s.Row.SparksMm[s.Bit] / 1000.0 < runnerMetres + 60) Halo(at, 0.42f, time, s.Bit, new Color(2.4f, 1.3f, 4.2f, 0f));
                    }
                    else
                    {
                        _effects.Glow(at, 2.0f * _awake, Shapes.Spark, 0.7f);
                        _effects.Ground(new Vector3(at.x, 0.03f, at.z), 2.6f, Shapes.Spark, 0.45f, true);
                        if (s.Row.SparksMm[0] / 1000.0 < runnerMetres + 70) Halo(at, 0.95f, time, 0, new Color(4.2f, 2.9f, 0.9f, 0f));
                    }
                }
            }

            for (int i = _rings.Count - 1; i >= 0; i--)
            {
                RingHoop r = _rings[i];
                if (r.Ring.Taken)
                {
                    r.Pop += dt;
                    float t = r.Pop / PopTime;
                    r.Hoop.localScale = new Vector3(1f + t * 0.8f, 1f + t * 0.8f, Mathf.Max(0.01f, 1f - t));
                    _effects.Glow(r.Hoop.localPosition, 1.5f + 1.5f * t, Shapes.Ring, 0.8f * Mathf.Max(0f, 1f - t));
                    _rings[i] = r;
                }
                else
                {
                    r.Hoop.localRotation = Quaternion.Euler(0f, r.Hoop.localEulerAngles.y, time * 40f);
                    _effects.Glow(r.Hoop.localPosition, 2.1f, Shapes.Ring, 0.12f);
                    if (r.Ring.Mm / 1000.0 < runnerMetres + 45) Crackle(r.Hoop, time);
                }
                if (r.Pop < PopTime && r.Ring.Mm / 1000.0 > runnerMetres - 12) continue;
                _shapes.Return(r.Hoop.gameObject);
                _rings.RemoveAt(i);
            }

            foreach (Piece piece in _pieces)
            {
                if (piece.Hazard == null || !piece.Box.activeSelf) continue;
                // Obstacles drop away once passed, so they never stand between the camera and the runner.
                bool passed = piece.Hazard.EndMm / 1000.0 < runnerMetres - 0.6;
                if (!passed && !(piece.Hazard.Cleared && _sink >= 0f)) continue;
                Vector3 p = piece.Box.transform.localPosition;
                p.y -= dt * (passed ? 16f : 7f);
                piece.Box.transform.localPosition = p;
                if (p.y < -3.2f) piece.Box.SetActive(false);
            }
            if (_sink >= 0f && (_sink += dt) > SinkTime) _sink = -1f;
        }

        private const float LampStrength = 5f;
        private readonly Vector4[] _lampX = new Vector4[2], _lampY = new Vector4[2], _lampZ = new Vector4[2], _lampOn = new Vector4[2];

        /// <summary>Soft dark ground where obstacles stand on it, so that they do not seem to float.</summary>
        private void ShadeObstacles(double runnerMetres)
        {
            foreach (Piece piece in _pieces)
            {
                if (piece.Kind == Hazard.None || piece.EndMetres > runnerMetres + 85 || !piece.Box.activeSelf) continue;
                Transform box = piece.Box.transform;
                Vector3 p = box.localPosition;
                float strength = Mathf.Clamp01(1f + p.y);        // gone once it has dropped away
                if (strength <= 0f) continue;
                p.y = 0.025f;
                Vector3 right = box.localRotation * Vector3.right, on = box.localRotation * Vector3.forward * piece.HalfLength;
                if (piece.Kind == Hazard.Block)
                {
                    _effects.Shade(p - on - right * 1.75f, p - on + right * 1.75f, 0.75f, 0.92f * strength);
                    for (int side = -1; side <= 1; side += 2)
                        _effects.Shade(p + right * (side * 1.08f) - on * 1.4f, p + right * (side * 1.08f) + on * 1.4f, 0.6f, 0.85f * strength);
                }
                else if (piece.Kind == Hazard.Low) _effects.Shade(p - right * 1.7f, p + right * 1.7f, 0.95f, 0.85f * strength);
                else
                    for (int side = -1; side <= 1; side += 2)
                        _effects.Shade(p + right * (side * 1.16f - 0.6f), p + right * (side * 1.16f + 0.6f), 0.7f, 0.8f * strength);
            }
        }

        /// <summary>A few short arcs that circle a special spark.</summary>
        private void Halo(Vector3 centre, float radius, float time, int salt, Color color)
        {
            int beat = Choices.Calm ? 0 : (int)(time * 10f);
            for (int arc = 0; arc < 3; arc++)
            {
                float from = arc * 2.094f + time * (Choices.Calm ? 0.6f : 2.2f) + salt;
                Vector3 last = Vector3.zero;
                for (int k = 0; k <= 3; k++)
                {
                    float a = from + k * 0.34f, wild = k == 0 || k == 3 ? 0f : Mathf.PerlinNoise(beat * 3.7f + arc * 9f + salt, k * 1.9f) - 0.5f;
                    Vector3 p = centre + new Vector3(Mathf.Cos(a), 0.55f * Mathf.Sin(a + arc), Mathf.Sin(a)) * (radius * (1f + wild * 0.5f));
                    if (k > 0) _effects.Streak(last, p, 0.045f, color);
                    last = p;
                }
            }
        }

        /// <summary>Marks where the best run on this course ended: a glowing line and a flag on each side. 0 = nowhere.</summary>
        public void MarkBest(double metres)
        {
            _best = metres;
            _bestUp = false;
        }

        private double _best;
        private bool _bestUp;
        private Vector3 _bestLeft, _bestRight;

        private void DrawBest(double runnerMetres)
        {
            if (_best <= 0 || _best > _floorDone || _best < runnerMetres - BehindMetres) return;
            if (!_bestUp)
            {
                float yaw, edge = _width / 2f;
                _bestUp = true;
                _bestLeft = _path.At(_best, -edge, true, out yaw) + Vector3.up * 0.05f;
                _bestRight = _path.At(_best, edge, true, out yaw) + Vector3.up * 0.05f;
            }
            Color light = new Color(1.6f, 2.6f, 3.4f, 0f);
            _effects.Streak(_bestLeft, _bestRight, 0.13f, light);
            for (int side = 0; side < 2; side++)
            {
                Vector3 foot = side == 0 ? _bestLeft : _bestRight;
                _effects.Streak(foot, foot + Vector3.up * 2.6f, 0.07f, light);
                _effects.Glow(foot + Vector3.up * 2.6f, 0.7f, Shapes.Bolt, 0.8f);
            }
        }

        /// <summary>Little arcs that creep round a ring.</summary>
        private void Crackle(Transform hoop, float time)
        {
            Vector3 centre = hoop.localPosition, across = Quaternion.Euler(0f, hoop.localEulerAngles.y, 0f) * Vector3.right;
            int beat = Choices.Calm ? 0 : (int)(time * 11f);
            for (int arc = 0; arc < 3; arc++)
            {
                float from = arc * 2.094f + time * 0.9f;
                Vector3 last = Vector3.zero;
                for (int k = 0; k <= 5; k++)
                {
                    float a = from + k * 0.17f, wild = k == 0 || k == 5 ? 0f : Mathf.PerlinNoise(beat * 3.7f + arc * 9f, k * 1.9f) - 0.5f;
                    Vector3 p = centre + (across * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * (1.3f + wild * 0.55f);
                    if (k > 0) _effects.Streak(last, p, 0.06f, new Color(1.6f, 3.2f, 2.7f, 0f));
                    last = p;
                }
            }
        }

        private RingHoop BuildRing(Ring ring)
        {
            float yaw;
            Vector3 centre = _path.At(ring.Mm / 1000.0, (ring.Slot - 1) * _lane, false, out yaw);
            centre.y = ring.HeightMm / 1000f + 0.9f;
            GameObject hoop = _shapes.Take(_models.Ring, centre, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
            return new RingHoop { Ring = ring, Hoop = hoop.transform };
        }

        private void RemoveRings()
        {
            foreach (RingHoop r in _rings) _shapes.Return(r.Hoop.gameObject);
            _rings.Clear();
        }

        private void Bridge(Row gap)
        {
            double start = gap.StartMm / 1000.0, end = gap.EndMm / 1000.0;
            Put(_models.Bridge, (start + end) / 2, 0f, 0f, new Vector3(1f, 1f, (float)(end - start) + 0.3f), end);
        }

        private void Sparks(Row row)
        {
            float side = (row.SparkSlot - 1) * _lane;
            for (int i = 0; i < row.SparksMm.Length; i++)
            {
                double at = row.SparksMm[i] / 1000.0;
                GameObject box = Put(row.SparkKind == SparkKind.Big ? _models.BigSpark : row.SparkKind == SparkKind.Storm ? _models.StormSpark : _models.Spark, at, side, 0.95f, Vector3.one, at);
                _sparks.Add(new SparkBox { Row = row, Bit = i, Box = box.transform });
            }
        }

        private void Build(Row row)
        {
            Sparks(row);
            double start = row.StartMm / 1000.0;
            double end = row.EndMm / 1000.0;
            switch (row.Kind)
            {
                case RowKind.Gap:
                    FloorTo(start);
                    Lip(start - 0.2);
                    Lip(end + 0.2);
                    if (row.Cleared) Bridge(row);
                    _floorDone = end;
                    break;
                case RowKind.Corner:
                    FloorTo(start);
                    CornerPlatform(row);
                    _path.AddCorner(row);
                    _floorDone = end;
                    break;
                default:
                    FloorTo(end);
                    if (!row.Cleared) Obstacles(row);
                    break;
            }
        }

        /// <summary>A model placed by distance along the course, sideways offset and height.</summary>
        private GameObject Put(Mesh model, double along, float side, float height, Vector3 size, double keepUntil, Row hazard = null, float turn = 0f, Hazard kind = Hazard.None)
        {
            float yaw;
            Vector3 p = _path.At(along, side, true, out yaw);
            p.y = height;
            Piece piece;
            piece.EndMetres = keepUntil;
            piece.Hazard = hazard;
            piece.Kind = kind;
            piece.HalfLength = size.z * (kind == Hazard.Block ? 0.5f : 0.4f);
            piece.Box = _shapes.Take(model, p, Quaternion.Euler(0f, yaw + turn, 0f), size);
            _pieces.Enqueue(piece);
            return piece.Box;
        }

        private void FloorTo(double to)
        {
            double from = _floorDone;
            if (to - from < 0.01) return;
            int count = Mathf.Max(1, Mathf.RoundToInt((float)(to - from) / Models.TileLength));
            double each = (to - from) / count;
            for (int i = 0; i < count; i++)
            {
                double start = from + i * each, middle = start + each / 2;
                _tile++;
                Put(_models.Tiles[_tile % 2 + (_tile / 2 + _tile / 8) % 2 * 2], middle, 0f, 0f, new Vector3(1f, 1f, (float)each / Models.TileLength), start + each);
                Beside(middle, start + each);
            }
            _floorDone = to;
        }

        /// <summary>Lanterns, bushes and flags along the edge. They also give a sense of speed.</summary>
        private void Beside(double at, double end)
        {
            float edge = _width / 2f + 0.32f;
            for (int side = -1; side <= 1; side += 2)
            {
                int kind = (_tile * 2 + (side + 1) / 2 * 3) % 8;
                if (kind == 0 || kind == 5)
                {
                    GameObject post = Put(_models.Lantern, at, side * edge, 0f, Vector3.one, end, null, side < 0 ? 0f : 180f);
                    Vector3 p = post.transform.localPosition;
                    Vector3 light = p + post.transform.localRotation * new Vector3(0.3f, 1.22f, 0f);
                    _lamps.Enqueue(new Lamp { At = at, Light = light, Pool = new Vector3(light.x, 0.03f, light.z), Foot = new Vector3(p.x, 0.045f, p.z), Color = Shapes.Warm, Post = true });
                }
                else if (kind == 3 || kind == 2) Put(_models.Bush, at, side * edge, 0f, Vector3.one, end, null, _tile * 70f);
                else if (kind == 7) Put(_models.Flag, at, side * edge, 0f, Vector3.one, end, null, side < 0 ? 180f : 0f);
            }
        }

        private void Lip(double at) { Put(_models.Lip, at, 0f, 0f, Vector3.one, at); }

        private void Obstacles(Row row)
        {
            double start = row.StartMm / 1000.0, end = row.EndMm / 1000.0, middle = (start + end) / 2;
            float yaw;
            Vector3 at = _path.At(middle, 0f, true, out yaw);
            if (row.Danger == Danger.Strike || row.Danger == Danger.Gust)
            {
                Dangers.AddBlow(row, at, yaw);
                // Lightning may strike one lane while another has something to jump or slide past.
                for (int slot = 0; row.Danger == Danger.Strike && slot < 3; slot++)
                    if (row.Hazards[slot] != Hazard.Block) Obstacle(row, slot);
                return;
            }
            if (row.Danger == Danger.Sail)
            {
                bool low = row.Hazards[0] == Hazard.Low;
                int side = row.Index % 2 * 2 - 1;
                float edge = side * (_width / 2f + 0.75f);
                Put(_models.SailPost, middle, edge, 0f, Vector3.one, end, row);
                GameObject arm = Put(low ? _models.SailLow : _models.SailHigh, middle, edge, low ? 0.50f : 2.02f, Vector3.one, end, row, side > 0 ? 180f : 0f);
                Dangers.AddSail(row, arm.transform, yaw + (side > 0 ? 180f : 0f), -1);
                return;
            }
            for (int slot = 0; slot < 3; slot++) Obstacle(row, slot);
        }

        private void Obstacle(Row row, int slot)
        {
            Hazard hazard = row.Hazards[slot];
            if (hazard == Hazard.None) return;
            float side = (slot - 1) * _lane;
            float length = row.LengthsMm[slot] / 1000f;
            double middle = row.StartMm / 1000.0 + length / 2f;
            double end = row.EndMm / 1000.0;

            // Drawn slightly larger than the size the rules use, so near misses go the player's way.
            float seen = length + 0.2f;
            switch (hazard)
            {
                case Hazard.Low: Put(_models.Low, middle, side, 0f, new Vector3(1f, 1f, seen / 0.8f), end, row, 0f, hazard); break;
                case Hazard.High: Put(_models.High, middle, side, 0f, new Vector3(1f, 1f, seen / 0.8f), end, row, 0f, hazard); break;
                case Hazard.Block:
                    if (row.Danger == Danger.Cargo)
                    {
                        float yaw;
                        _path.At(middle, side, true, out yaw);
                        Dangers.AddCargo(row, Put(_models.Cargo, middle, side, 0f, new Vector3(1f, 1f, seen), end, row, 0f, hazard).transform, yaw, slot);
                        break;
                    }
                    Put(_models.Block, middle, side, 0f, new Vector3(1.03f, 1f, seen), end, row, 0f, hazard); break;
            }
        }

#if UNITY_STANDALONE || UNITY_EDITOR
        /// <summary>For the PC check: is what can hit you in this lane really drawn there?</summary>
        public bool Shows(Row row, int slot)
        {
            Hazard hazard = row.Hazards[slot];
            if (hazard == Hazard.None || Dangers.Shows(row, slot)) return true;
            float yaw;
            Vector3 at = _path.At((row.StartMm + row.LengthsMm[slot] / 2) / 1000.0, (slot - 1) * _lane, true, out yaw);
            foreach (Piece piece in _pieces)
            {
                if (piece.Hazard != row || piece.Kind != hazard || !piece.Box.activeInHierarchy) continue;
                Vector3 off = piece.Box.transform.localPosition - at;
                if (off.x * off.x + off.z * off.z < 0.25f) return true;
            }
            return false;
        }
#endif

        private void CornerPlatform(Row corner)
        {
            double start = corner.StartMm / 1000.0, end = corner.EndMm / 1000.0;
            Put(_models.Corner, start + _width / 2f, 0f, 0f, Vector3.one, end);
            // Three big arrow heads on the far edge, pointing the way to turn.
            GameObject sign = Put(corner.TurnDirection > 0 ? _models.SignRight : _models.SignLeft, start + _width + 0.35, 0f, 0f, Vector3.one, end);
            _lamps.Enqueue(new Lamp
            {
                At = end, Light = sign.transform.localPosition + Vector3.up * 2.6f,
                Pool = sign.transform.localPosition + Vector3.up * 0.04f, Color = new Color(1f, 0.9f, 0.7f)
            });
        }
    }
}
