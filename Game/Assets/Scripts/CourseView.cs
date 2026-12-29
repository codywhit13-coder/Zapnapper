using System.Collections.Generic;
using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>Builds the visible course ahead of the runner and clears it away behind.</summary>
    public sealed class CourseView
    {
        // Top speed is 20 m/s, so this is over 7 seconds of warning. The haze hides the far end.
        private const double AheadMetres = 150;
        private const double BehindMetres = 14;
        private const float FloorThickness = 0.6f;
        private const float CliffHeight = 5f;

        private struct Piece
        {
            public double EndMetres;
            public GameObject Box;
            public Row Hazard;          // the row this is an obstacle of, or null
        }

        private struct SparkBox
        {
            public Row Row;
            public int Bit;
            public Transform Box;
        }

        private struct RingBoxes
        {
            public Ring Ring;
            public GameObject[] Boxes;
            public float Pop;           // seconds since it was collected
        }

        private const int RingSides = 10;
        private const float RingRadius = 1.3f;
        private const float SinkTime = 0.7f;

        private readonly Shapes _shapes;
        private readonly PathMap _path;
        private readonly float _lane;
        private readonly float _width;
        private readonly Queue<Piece> _pieces = new Queue<Piece>();
        private readonly List<SparkBox> _sparks = new List<SparkBox>();
        private readonly List<RingBoxes> _rings = new List<RingBoxes>();
        private float _sink = -1f;      // seconds since a landing stretch began to clear

        private Course _course;
        private int _nextRow;
        private double _floorDone;
        private double _nextStripe;

        public CourseView(Shapes shapes, PathMap path, Settings settings)
        {
            _shapes = shapes;
            _path = path;
            _lane = settings.LaneWidthMm / 1000f;
            _width = _lane * 3f;
        }

        public void Begin(Course course)
        {
            while (_pieces.Count > 0) _shapes.ReturnBox(_pieces.Dequeue().Box);
            _sparks.Clear();
            RemoveRings();
            _sink = -1f;
            _path.Clear();
            _course = course;
            _nextRow = 0;
            _floorDone = -BehindMetres;
            _nextStripe = 0;
            Show(0);
        }

        public void Show(double runnerMetres)
        {
            while (_course[_nextRow].StartMm / 1000.0 < runnerMetres + AheadMetres) Build(_course[_nextRow++]);
            while (_pieces.Count > 0 && _pieces.Peek().EndMetres < runnerMetres - BehindMetres)
                _shapes.ReturnBox(_pieces.Dequeue().Box);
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
            Quaternion spin = Quaternion.Euler(45f, time * 140f, 45f);
            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                SparkBox s = _sparks[i];
                bool gone = (s.Row.SparksTaken & (1 << s.Bit)) != 0;
                if (gone) s.Box.gameObject.SetActive(false);
                // Once behind the runner the box may be reused for something else, so let go of it.
                if (gone || s.Row.SparksMm[s.Bit] / 1000.0 < runnerMetres - 2) _sparks.RemoveAt(i);
                else s.Box.localRotation = spin;
            }

            for (int i = _rings.Count - 1; i >= 0; i--)
            {
                RingBoxes r = _rings[i];
                if (r.Ring.Taken)
                {
                    r.Pop += dt;
                    float grow = 0.16f * Mathf.Max(0f, 1f - r.Pop / 0.25f);
                    foreach (GameObject box in r.Boxes) box.transform.localScale = new Vector3(grow, 1.2f, grow);
                    _rings[i] = r;
                }
                if (r.Pop < 0.25f && r.Ring.Mm / 1000.0 > runnerMetres - 12) continue;
                foreach (GameObject box in r.Boxes) _shapes.ReturnBox(box);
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
                if (p.y < -2f) piece.Box.SetActive(false);
            }
            if (_sink >= 0f && (_sink += dt) > SinkTime) _sink = -1f;
        }

        private RingBoxes BuildRing(Ring ring)
        {
            var built = new RingBoxes { Ring = ring, Boxes = new GameObject[RingSides] };
            float yaw;
            Vector3 centre = _path.At(ring.Mm / 1000.0, (ring.Slot - 1) * _lane, false, out yaw);
            centre.y = ring.HeightMm / 1000f + 0.9f;
            Vector3 right = PathMap.Right(yaw);
            float side = 2f * RingRadius * Mathf.Tan(Mathf.PI / RingSides) + 0.08f;
            for (int i = 0; i < RingSides; i++)
            {
                float degrees = i * 360f / RingSides;
                float a = degrees * Mathf.Deg2Rad;
                Vector3 p = centre + (right * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * RingRadius;
                Quaternion q = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, degrees);
                built.Boxes[i] = _shapes.TakeBox(Shapes.Ring, p, q, new Vector3(0.16f, side, 0.16f));
            }
            return built;
        }

        private void RemoveRings()
        {
            foreach (RingBoxes r in _rings)
                foreach (GameObject box in r.Boxes) _shapes.ReturnBox(box);
            _rings.Clear();
        }

        private void Bridge(Row gap)
        {
            double start = gap.StartMm / 1000.0, end = gap.EndMm / 1000.0;
            for (double at = start + 0.4; at < end; at += 0.8)
                Box(Shapes.Bridge, at, 0f, -0.1f, new Vector3(_width + 0.2f, 0.2f, 0.66f), end);
        }

        private void Sparks(Row row)
        {
            float side = (row.SparkSlot - 1) * _lane;
            for (int i = 0; i < row.SparksMm.Length; i++)
            {
                double at = row.SparksMm[i] / 1000.0;
                GameObject box = Box(Shapes.Spark, at, side, 0.9f, Vector3.one * 0.42f, at);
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
                    EdgeStripe(start - 0.2);
                    EdgeStripe(end + 0.2);
                    if (row.Cleared) Bridge(row);
                    _floorDone = end;
                    _nextStripe = end + 5;
                    break;
                case RowKind.Corner:
                    FloorTo(start);
                    CornerPlatform(row);
                    _path.AddCorner(row);
                    _floorDone = end;
                    _nextStripe = end + 5;
                    break;
                default:
                    FloorTo(end);
                    if (!row.Cleared) for (int slot = 0; slot < 3; slot++) Obstacle(row, slot);
                    break;
            }
        }

        /// <summary>Box placed by distance along the course, sideways offset and height of its centre.</summary>
        private GameObject Box(Color color, double along, float side, float height, Vector3 size, double keepUntil, Row hazard = null)
        {
            float yaw;
            Vector3 p = _path.At(along, side, true, out yaw);
            p.y = height;
            return Add(color, p, Quaternion.Euler(0f, yaw, 0f), size, keepUntil, hazard);
        }

        private GameObject Add(Color color, Vector3 position, Quaternion rotation, Vector3 size, double keepUntil, Row hazard = null)
        {
            Piece piece;
            piece.EndMetres = keepUntil;
            piece.Hazard = hazard;
            piece.Box = _shapes.TakeBox(color, position, rotation, size);
            _pieces.Enqueue(piece);
            return piece.Box;
        }

        private void FloorTo(double to)
        {
            double from = _floorDone;
            if (to <= from) return;
            float length = (float)(to - from);
            double middle = (from + to) / 2;
            Box(Shapes.Floor, middle, 0f, -FloorThickness / 2f, new Vector3(_width + 0.6f, FloorThickness, length), to);
            Box(Shapes.Cliff, middle, 0f, -FloorThickness - CliffHeight / 2f, new Vector3(_width - 1.5f, CliffHeight, length - 0.4f), to);
            Box(Shapes.Stripe, middle, -_lane / 2f, 0.01f, new Vector3(0.08f, 0.02f, length), to);
            Box(Shapes.Stripe, middle, _lane / 2f, 0.01f, new Vector3(0.08f, 0.02f, length), to);

            // Regular cross lines and lamps give a sense of speed.
            for (; _nextStripe < to; _nextStripe += 5)
            {
                if (_nextStripe < from) continue;
                Box(Shapes.Stripe, _nextStripe, 0f, 0.01f, new Vector3(_width, 0.02f, 0.12f), _nextStripe);
                Box(Shapes.Lamp, _nextStripe, -_width / 2f - 0.15f, 0.35f, new Vector3(0.18f, 0.7f, 0.18f), _nextStripe);
                Box(Shapes.Lamp, _nextStripe, _width / 2f + 0.15f, 0.35f, new Vector3(0.18f, 0.7f, 0.18f), _nextStripe);
            }
            _floorDone = to;
        }

        private void EdgeStripe(double at)
        {
            Box(Shapes.Edge, at, 0f, 0.02f, new Vector3(_width + 0.6f, 0.04f, 0.4f), at);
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
                case Hazard.Low:
                    Box(Shapes.Low, middle, side, 0.45f, new Vector3(2.2f, 0.9f, seen), end, row);
                    break;
                case Hazard.High:
                    Box(Shapes.High, middle, side, 2.0f, new Vector3(2.4f, 1.6f, seen), end, row);
                    Box(Shapes.High, middle, side - 1.1f, 0.6f, new Vector3(0.16f, 1.2f, 0.16f), end, row);
                    Box(Shapes.High, middle, side + 1.1f, 0.6f, new Vector3(0.16f, 1.2f, 0.16f), end, row);
                    break;
                case Hazard.Block:
                    Box(Shapes.Block, middle, side, 1.2f, new Vector3(2.2f, 2.4f, seen), end, row);
                    break;
            }
        }

        private void CornerPlatform(Row corner)
        {
            double start = corner.StartMm / 1000.0;
            double end = corner.EndMm / 1000.0;
            double middle = start + _width / 2f;
            float size = _width + 0.6f;
            Box(Shapes.CornerFloor, middle, 0f, -FloorThickness / 2f + 0.005f, new Vector3(size, FloorThickness, _width), end);
            Box(Shapes.Cliff, middle, 0f, -FloorThickness - CliffHeight / 2f, new Vector3(_width - 1.5f, CliffHeight, _width - 1.5f), end);

            // Three big arrow heads on the far edge, pointing the way to turn.
            for (int i = -1; i <= 1; i++)
            {
                float yaw;
                Vector3 centre = _path.At(start + _width + 0.3, i * 2.2f, true, out yaw);
                Vector3 right = PathMap.Right(yaw);
                float tilt = 45f * corner.TurnDirection;
                for (int half = -1; half <= 1; half += 2)
                {
                    Vector3 p = centre + right * (corner.TurnDirection * 0.1f) + Vector3.up * (2.6f + half * 0.52f);
                    Quaternion q = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(0f, 0f, half * tilt);
                    Add(Shapes.Sign, p, q, new Vector3(0.42f, 1.7f, 0.25f), end);
                }
            }
        }
    }
}
