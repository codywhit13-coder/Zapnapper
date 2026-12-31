using System.Collections.Generic;

namespace Runner.Rules
{
    /// <summary>
    /// The first run: a short, fixed stretch of road that asks for one move at a time. At each gate the game waits for
    /// the right swipe, so the lesson cannot be lost. After it the road goes on as an ordinary practice course.
    /// </summary>
    public sealed class Lesson
    {
        public enum Step { DodgeRight, DodgeLeft, Jump, Slide, Gap, Turn, Strike, Fly }

        public struct Gate
        {
            public Step Step;
            public Swipe Swipe;
            /// <summary>Where the swipe is made. The game waits here until it comes.</summary>
            public long AtMm;
        }

        /// <summary>From this far before a gate its advice is on show, and a swipe counts.</summary>
        public const long AdviceMm = 13000;

        public readonly List<Gate> Gates = new List<Gate>();
        public readonly List<Row> Rows = new List<Row>();
        private readonly Settings _s;
        private int _next;
        private bool _swiped;

        public Lesson(Settings settings)
        {
            _s = settings;
            const Hazard no = Hazard.None, low = Hazard.Low, high = Hazard.High, block = Hazard.Block;
            Add(Step.DodgeRight, Swipe.Right, Obstacles(34, block, block, no), 11000);
            Add(Step.DodgeLeft, Swipe.Left, Obstacles(58, no, no, block), 11000);
            Row jump = Obstacles(83, low, low, low);
            Add(Step.Jump, Swipe.Up, jump, Metres(jump.StartMm, _s.JumpSteps / 2));
            Row slide = Obstacles(109, high, high, high);
            Add(Step.Slide, Swipe.Down, slide, Metres(slide.StartMm, _s.SlideSteps / 3));

            var gap = new Row { Kind = RowKind.Gap, StartMm = 135000 };
            int over = _s.GapMs * Settings.StepsPerSecond / 1000;
            gap.EndMm = gap.StartMm + Metres(gap.StartMm, over);
            Add(Step.Gap, Swipe.Up, gap, Metres(gap.StartMm, (_s.JumpSteps - over) / 2));

            var corner = new Row { Kind = RowKind.Corner, StartMm = 164000, EndMm = 164000 + _s.CornerLengthMm, TurnDirection = 1 };
            Add(Step.Turn, Swipe.Right, corner, 1000);

            Row strike = Obstacles(205, no, block, block);
            strike.Danger = Danger.Strike;
            Add(Step.Strike, Swipe.Left, strike, 14000);

            // Three big sparks fill the bolt, and what comes after them is flown over.
            Row last = Obstacles(262, block, low, low);
            last.SparkSlot = 0;
            last.SparkKind = SparkKind.Big;
            last.SparkCharge = _s.BigSparkCharge;
            last.SparksMm = new long[] { 211000, 215000, 219000 };
            Add(Step.Fly, Swipe.Up, last, 36000);
        }

        private long Metres(long fromMm, int steps) { return (long)_s.SpeedAt(fromMm) * steps / Settings.StepsPerSecond; }

        private Row Obstacles(int metres, Hazard left, Hazard middle, Hazard right)
        {
            var row = new Row { Kind = RowKind.Obstacles, StartMm = metres * 1000L };
            row.EndMm = row.StartMm + _s.ThinObstacleLengthMm;
            row.Hazards[0] = left;
            row.Hazards[1] = middle;
            row.Hazards[2] = right;
            for (int slot = 0; slot < 3; slot++)
                if (row.Hazards[slot] != Hazard.None) row.LengthsMm[slot] = _s.ThinObstacleLengthMm;
            return row;
        }

        private void Add(Step step, Swipe swipe, Row row, long before)
        {
            row.Index = Rows.Count;
            Rows.Add(row);
            Gates.Add(new Gate { Step = step, Swipe = swipe, AtMm = row.StartMm - before });
        }

        /// <summary>A run through this lesson. Each run needs a lesson of its own.</summary>
        public Run Begin(ulong seed) { return new Run(seed, _s, Rows); }

        /// <summary>All moves have been made. From here on the player is free.</summary>
        public bool Over { get { return _next >= Gates.Count; } }

        public int Number { get { return _next; } }

        public Gate Next { get { return Gates[_next]; } }

        /// <summary>The advice for the next gate should be on show.</summary>
        public bool Advising(Run run) { return !Over && run.PositionMm >= Next.AtMm - AdviceMm; }

        /// <summary>The right swipe has come and is kept for the right moment.</summary>
        public bool Swiped { get { return _swiped; } }

        /// <summary>A swipe by the player. True if it is the one that is asked for.</summary>
        public bool Offer(Swipe swipe, Run run)
        {
            if (!Advising(run) || _swiped || swipe != Next.Swipe) return false;
            _swiped = true;
            return true;
        }

        /// <summary>Call before each step. False = wait: the gate is reached and the swipe has not come yet.</summary>
        public bool MayStep(Run run)
        {
            if (Over || run.PositionMm < Next.AtMm || run.InAir || run.Sliding) return true;
            if (!_swiped) return false;
            run.Input(Next.Swipe);
            _swiped = false;
            _next++;
            return true;
        }
    }
}
