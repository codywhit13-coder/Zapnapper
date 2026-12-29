using System.Collections.Generic;

namespace Runner.Rules
{
    public enum Hazard
    {
        None = 0,
        /// <summary>Jump over it.</summary>
        Low = 1,
        /// <summary>Slide under it.</summary>
        High = 2,
        /// <summary>Go around it.</summary>
        Block = 3
    }

    public enum RowKind { Obstacles, Gap, Corner }

    /// <summary>One thing to deal with: a row of obstacles, a gap, or a corner.</summary>
    public sealed class Row
    {
        public int Index;
        public RowKind Kind;
        public long StartMm;
        public long EndMm;

        /// <summary>Corner only: -1 = left, +1 = right.</summary>
        public int TurnDirection;

        /// <summary>Obstacles only, by lane slot: 0 = left, 1 = middle, 2 = right.</summary>
        public readonly Hazard[] Hazards = new Hazard[3];
        public readonly int[] LengthsMm = new int[3];

        /// <summary>Swept away to make a safe landing: obstacles are gone and a gap is bridged.</summary>
        public bool Cleared;

        /// <summary>Sparks in the clear space before this row. All in one lane.</summary>
        public long[] SparksMm = NoSparks;
        public int SparkSlot;
        /// <summary>One bit for each spark already collected.</summary>
        public int SparksTaken;

        private static readonly long[] NoSparks = new long[0];
    }

    /// <summary>Small random-number maker that gives identical results on every device.</summary>
    public sealed class Dice
    {
        private ulong _state;

        public Dice(ulong seed) { _state = seed; }

        public ulong Next()
        {
            unchecked
            {
                _state += 0x9E3779B97F4A7C15UL;
                ulong z = _state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        /// <summary>Whole number from min to max, both included.</summary>
        public int Range(int min, int max)
        {
            return min + (int)(Next() % (ulong)(max - min + 1));
        }
    }

    /// <summary>
    /// Endless course built from one seed. The same seed and settings always
    /// give the same course.
    /// </summary>
    public sealed class Course
    {
        private readonly Settings _s;
        private readonly Dice _dice;
        private readonly Dice _sparkDice;       // separate, so changing sparks never moves an obstacle
        private readonly List<Row> _rows = new List<Row>();
        private long _cursorMm;
        private long _nextCornerMm;
        private int _heading;
        private int _safeSlot = 1;
        private bool _afterCorner;

        public Course(ulong seed, Settings settings)
        {
            _s = settings;
            _dice = new Dice(seed);
            _sparkDice = new Dice(seed ^ 0x5BA2C5BA2C5BA2C5UL);
            _nextCornerMm = LegLength();
        }

        /// <summary>Row by number, building more course if needed.</summary>
        public Row this[int index]
        {
            get
            {
                while (_rows.Count <= index) _rows.Add(Build(_rows.Count));
                return _rows[index];
            }
        }

        private long LegLength()
        {
            return _dice.Range(_s.MinLegMetres, _s.MaxLegMetres) * 1000L;
        }

        /// <summary>
        /// Distance covered in at least the given time from this point. Uses the
        /// speed further ahead, so speeding up never makes the time shorter.
        /// </summary>
        private long DistanceFor(int ms, long fromMm) { return DistanceFor(_s, ms, fromMm); }

        internal static long DistanceFor(Settings s, int ms, long fromMm)
        {
            long guess = (long)s.TopSpeed * ms / 1000;
            return (long)s.SpeedAt(fromMm + guess) * ms / 1000 + 1;
        }

        private int SpacingMs(long mm)
        {
            long full = (long)_s.TopSpeedAtMetres * 1000;
            if (mm > full) mm = full;
            return _s.RowSpacingStartMs + (int)((_s.RowSpacingTopMs - _s.RowSpacingStartMs) * mm / full);
        }

        private Row Build(int index)
        {
            long clearFrom = _cursorMm;
            Row row = BuildRow(index);
            AddSparks(row, clearFrom);
            return row;
        }

        private void AddSparks(Row row, long clearFrom)
        {
            // Always roll the same dice, so one line of sparks never changes the next.
            bool wanted = _sparkDice.Range(1, 100) <= _s.SparkLinePercent;
            int slot = _sparkDice.Range(0, 2);
            int place = _sparkDice.Range(0, 100);
            if (!wanted) return;

            long length = (long)(_s.SparksInLine - 1) * _s.SparkSpacingMm;
            long first = clearFrom + 1000;
            long last = row.StartMm - DistanceFor(_s.SparkClearMs, clearFrom);
            if (last - first < length) return;

            first += (last - first - length) * place / 100;
            row.SparkSlot = slot;
            row.SparksMm = new long[_s.SparksInLine];
            for (int i = 0; i < row.SparksMm.Length; i++) row.SparksMm[i] = first + (long)i * _s.SparkSpacingMm;
        }

        private Row BuildRow(int index)
        {
            int wait = index == 0 ? _s.FirstObstacleMs
                     : _afterCorner ? _s.ClearAfterCornerMs
                     : SpacingMs(_cursorMm);
            long start = _cursorMm + DistanceFor(wait, _cursorMm);

            var row = new Row();
            row.Index = index;

            // The corner is due before another row could fit, so place it now.
            long roomNeeded = start + _s.BlockMaxLengthMm + DistanceFor(_s.ClearBeforeCornerMs, start);
            if (!_afterCorner && index > 0 && roomNeeded >= _nextCornerMm)
            {
                BuildCorner(row);
                return row;
            }

            row.StartMm = start;
            if (index > 0 && _dice.Range(1, 100) <= _s.GapPercent)
            {
                row.Kind = RowKind.Gap;
                row.EndMm = start + (long)_s.SpeedAt(start) * _s.GapMs / 1000;
            }
            else
            {
                BuildObstacles(row);
            }

            _cursorMm = row.EndMm;
            _afterCorner = false;
            return row;
        }

        private void BuildCorner(Row row)
        {
            long earliest = _cursorMm + DistanceFor(_s.ClearBeforeCornerMs, _cursorMm);
            row.Kind = RowKind.Corner;
            row.StartMm = _nextCornerMm > earliest ? _nextCornerMm : earliest;
            row.EndMm = row.StartMm + _s.CornerLengthMm;

            // Never face backwards, so the course can never cross over itself.
            row.TurnDirection = _heading == 0 ? (_dice.Range(0, 1) == 0 ? -1 : 1) : -_heading;
            _heading += row.TurnDirection;

            _cursorMm = row.EndMm;
            _nextCornerMm = row.EndMm + LegLength();
            _afterCorner = true;
        }

        private void BuildObstacles(Row row)
        {
            row.Kind = RowKind.Obstacles;

            // One lane is always passable, at most one lane from the last safe one.
            _safeSlot += _dice.Range(-1, 1);
            if (_safeSlot < 0) _safeSlot = 0;
            if (_safeSlot > 2) _safeSlot = 2;

            int safeEmpty = _s.Harder(_s.SafeLaneEmptyStartPercent, _s.SafeLaneEmptyTopPercent, row.StartMm);
            int otherEmpty = _s.Harder(_s.OtherLaneEmptyStartPercent, _s.OtherLaneEmptyTopPercent, row.StartMm);
            bool empty = true;
            for (int slot = 0; slot < 3; slot++)
            {
                int roll = _dice.Range(1, 100);
                Hazard hazard;
                if (slot == _safeSlot)
                    hazard = roll <= safeEmpty ? Hazard.None
                           : roll <= safeEmpty + (100 - safeEmpty) / 2 ? Hazard.Low : Hazard.High;
                else
                    hazard = roll <= otherEmpty ? Hazard.None
                           : roll <= otherEmpty + (100 - otherEmpty) * 53 / 100 ? Hazard.Block
                           : roll <= otherEmpty + (100 - otherEmpty) * 77 / 100 ? Hazard.Low : Hazard.High;
                row.Hazards[slot] = hazard;
                if (hazard != Hazard.None) empty = false;
            }
            if (empty) row.Hazards[(_safeSlot + 1) % 3] = Hazard.Block;

            int longest = 0;
            for (int slot = 0; slot < 3; slot++)
            {
                if (row.Hazards[slot] == Hazard.None) continue;
                int length = row.Hazards[slot] == Hazard.Block
                    ? _dice.Range(_s.BlockMinLengthMm, _s.BlockMaxLengthMm)
                    : _s.ThinObstacleLengthMm;
                row.LengthsMm[slot] = length;
                if (length > longest) longest = length;
            }
            row.EndMm = row.StartMm + longest;
        }
    }
}
