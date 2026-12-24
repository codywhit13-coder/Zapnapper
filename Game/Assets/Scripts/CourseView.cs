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
        }

        private readonly Shapes _shapes;
        private readonly PathMap _path;
        private readonly float _lane;
        private readonly float _width;
        private readonly Queue<Piece> _pieces = new Queue<Piece>();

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

        private void Build(Row row)
        {
            double start = row.StartMm / 1000.0;
            double end = row.EndMm / 1000.0;
            switch (row.Kind)
            {
                case RowKind.Gap:
                    FloorTo(start);
                    EdgeStripe(start - 0.2);
                    EdgeStripe(end + 0.2);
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
                    for (int slot = 0; slot < 3; slot++) Obstacle(row, slot);
                    break;
            }
        }

        /// <summary>Box placed by distance along the course, sideways offset and height of its centre.</summary>
        private void Box(Color color, double along, float side, float height, Vector3 size, double keepUntil)
        {
            float yaw;
            Vector3 p = _path.At(along, side, true, out yaw);
            p.y = height;
            Add(color, p, Quaternion.Euler(0f, yaw, 0f), size, keepUntil);
        }

        private void Add(Color color, Vector3 position, Quaternion rotation, Vector3 size, double keepUntil)
        {
            Piece piece;
            piece.EndMetres = keepUntil;
            piece.Box = _shapes.TakeBox(color, position, rotation, size);
            _pieces.Enqueue(piece);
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
                    Box(Shapes.Low, middle, side, 0.45f, new Vector3(2.2f, 0.9f, seen), end);
                    break;
                case Hazard.High:
                    Box(Shapes.High, middle, side, 2.0f, new Vector3(2.4f, 1.6f, seen), end);
                    Box(Shapes.High, middle, side - 1.1f, 0.6f, new Vector3(0.16f, 1.2f, 0.16f), end);
                    Box(Shapes.High, middle, side + 1.1f, 0.6f, new Vector3(0.16f, 1.2f, 0.16f), end);
                    break;
                case Hazard.Block:
                    Box(Shapes.Block, middle, side, 1.2f, new Vector3(2.2f, 2.4f, seen), end);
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
