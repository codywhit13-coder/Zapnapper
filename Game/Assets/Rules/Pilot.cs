using System;

namespace Runner.Rules
{
    /// <summary>
    /// Simulated player. Looks only at the next row, picks a passable lane and
    /// swipes, collecting sparks and rings on the way. "sloppySteps" makes each swipe early or late by up to that much.
    /// </summary>
    public sealed class Pilot
    {
        private readonly Run _run;
        private readonly Settings _s;
        private readonly int _sloppy;
        private readonly Dice _dice;
        private int _row = -1;
        private int _error;
        private bool _acted;

        /// <summary>Stop steering when this row comes up (tests take over).</summary>
        public int StopAtRow = -1;

        /// <summary>How often a corner is missed on purpose.</summary>
        public int ForgetCornerPercent;

        /// <summary>Goes for storm sparks and takes the danger behind them, instead of the easy lane.</summary>
        public bool Bold;

        public Pilot(Run run, Settings settings, int sloppySteps, ulong seed)
        {
            _run = run;
            _s = settings;
            _sloppy = sloppySteps;
            _dice = new Dice(seed + 77);
        }

        public void Think()
        {
            if (_run.Gliding) { SteerToRing(); return; }
            int index = _run.NextRowIndex;
            if (index == StopAtRow) return;
            Row row = _run.Course[index];
            if (index != _row)
            {
                _row = index;
                _acted = false;
                _error = _sloppy == 0 ? 0 : _dice.Range(-_sloppy, _sloppy);
                if (ForgetCornerPercent > 0 && row.Kind == RowKind.Corner)
                    _acted = _dice.Range(1, 100) <= ForgetCornerPercent;
            }

            long perStep = _run.SpeedMmPerSec / Settings.StepsPerSecond;
            long stepsAway = (row.StartMm - _run.PositionMm) / perStep + _error;

            bool dare = Bold && row.SparkKind == SparkKind.Storm && row.SparksMm.Length > 0 && !row.Cleared;
            if ((stepsAway > 36 || dare && stepsAway > 14) && NextSpark(row)) SteerTo(row.SparkSlot);
            if (row.Cleared) return;

            if (row.Kind == RowKind.Corner)
            {
                if (!_acted && stepsAway <= 12) Act(row.TurnDirection < 0 ? Swipe.Left : Swipe.Right);
                return;
            }
            if (row.Kind == RowKind.Gap)
            {
                // Aim to have the gap in the middle of the jump.
                long over = (row.EndMm - row.StartMm) / perStep;
                if (!_acted && !_run.InAir && stepsAway <= (_s.JumpSteps - over) / 2) Act(Swipe.Up);
                return;
            }

            int slot = _run.TargetLane + 1;
            if (stepsAway > 0 && stepsAway <= 32 && !(dare && slot == row.SparkSlot))
            {
                int best = BestSlot(row, slot);
                if (best != slot)
                {
                    SteerTo(best);
                    return;
                }
            }
            if (_acted || _run.InAir) return;
            if (row.Hazards[slot] == Hazard.Low && stepsAway <= _s.JumpSteps / 2) Act(Swipe.Up);
            if (row.Hazards[slot] == Hazard.High && stepsAway <= 10) Act(Swipe.Down);
        }

        private bool NextSpark(Row row)
        {
            return row.SparksMm.Length > 0 && row.SparksMm[row.SparksMm.Length - 1] > _run.PositionMm;
        }

        private void SteerToRing()
        {
            foreach (Ring ring in _run.Glide.Rings)
            {
                if (ring.Tick < _run.GlideTick) continue;
                SteerTo(ring.Slot);
                return;
            }
        }

        /// <summary>One swipe towards a lane, once the last lane change has finished. A jump cannot be steered.</summary>
        private void SteerTo(int slot)
        {
            if (_run.InAir && !_run.Gliding) return;
            int from = _run.TargetLane + 1;
            if (slot != from && _run.SideMm == _run.TargetLane * _s.LaneWidthMm)
                _run.Input(slot < from ? Swipe.Left : Swipe.Right);
        }

        private void Act(Swipe swipe)
        {
            _run.Input(swipe);
            _acted = true;
        }

        private static int BestSlot(Row row, int from)
        {
            int best = -1, bestCost = int.MaxValue;
            for (int slot = 0; slot < 3; slot++)
            {
                if (row.Hazards[slot] == Hazard.Block) continue;
                int cost = Math.Abs(slot - from) * 2 + (row.Hazards[slot] == Hazard.None ? 0 : 1);
                if (cost < bestCost) { bestCost = cost; best = slot; }
            }
            return best;
        }
    }
}
