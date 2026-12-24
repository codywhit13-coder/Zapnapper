using System.Collections.Generic;
using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// Turns "distance run" into a place in the 3D world. The rules only know
    /// distance; this is where the course gets its left and right bends.
    /// </summary>
    public sealed class PathMap
    {
        private struct Leg
        {
            public double Start;        // metres
            public Vector3 Origin;
            public int Heading;         // quarter turns, 0 = forward, 1 = right
            public bool HasCorner;
            public double CornerStart;
            public double CornerEnd;
            public int Turn;
        }

        private readonly List<Leg> _legs = new List<Leg>();
        private readonly float _radius;

        public PathMap(Settings settings)
        {
            _radius = settings.LaneWidthMm * 1.5f / 1000f;
            Clear();
        }

        public void Clear()
        {
            _legs.Clear();
            _legs.Add(new Leg());
        }

        public static Vector3 Forward(float yaw)
        {
            float r = yaw * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(r), 0f, Mathf.Cos(r));
        }

        public static Vector3 Right(float yaw)
        {
            float r = yaw * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(r), 0f, -Mathf.Sin(r));
        }

        public void AddCorner(Row corner)
        {
            Leg last = _legs[_legs.Count - 1];
            last.HasCorner = true;
            last.CornerStart = corner.StartMm / 1000.0;
            last.CornerEnd = corner.EndMm / 1000.0;
            last.Turn = corner.TurnDirection;
            _legs[_legs.Count - 1] = last;

            float yaw = last.Heading * 90f;
            var next = new Leg();
            next.Start = last.CornerEnd;
            next.Heading = last.Heading + last.Turn;
            next.Origin = last.Origin
                + Forward(yaw) * ((float)(last.CornerStart - last.Start) + _radius)
                + Right(yaw) * (last.Turn * _radius);
            _legs.Add(next);
        }

        /// <summary>
        /// Position and facing at a distance along the course.
        /// ignoreCorner = keep going straight on, as when a turn is missed.
        /// </summary>
        public Vector3 At(double metres, float side, bool ignoreCorner, out float yaw)
        {
            int i = _legs.Count - 1;
            while (i > 0 && _legs[i].Start > metres) i--;
            Leg leg = _legs[i];
            yaw = leg.Heading * 90f;

            if (ignoreCorner || !leg.HasCorner || metres <= leg.CornerStart)
                return leg.Origin + Forward(yaw) * (float)(metres - leg.Start) + Right(yaw) * side;

            float t = Mathf.Clamp01((float)((metres - leg.CornerStart) / (leg.CornerEnd - leg.CornerStart)));
            Vector3 centre = leg.Origin
                + Forward(yaw) * (float)(leg.CornerStart - leg.Start)
                + Right(yaw) * (leg.Turn * _radius);
            yaw += 90f * leg.Turn * t;
            return centre - Right(yaw) * (leg.Turn * _radius) + Right(yaw) * side;
        }
    }
}
