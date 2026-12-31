using System;
using System.Collections.Generic;

namespace Runner.Rules
{
    public enum Swipe { Left = 0, Right = 1, Up = 2, Down = 3 }

    public enum RunEnd { None = 0, Crashed, FellInGap, MissedTurn, CaughtByCloud }

    /// <summary>Things that happened in the last step, for sound, vibration and animation.</summary>
    [Flags]
    public enum StepEvents
    {
        None = 0,
        LaneChanged = 1,
        EdgeOfPath = 2,
        Jumped = 4,
        Landed = 8,
        Slid = 16,
        TurnAccepted = 32,
        Stumbled = 64,
        Ended = 128,
        SparkTaken = 256,
        NearMiss = 512,
        PerfectTurn = 1024,
        BoltFull = 2048,
        GlideStarted = 4096,
        RingTaken = 8192,
        GlideEnded = 16384,
        StormSparkTaken = 32768,
        BigSparkTaken = 65536,
        /// <summary>Held on long enough for the next glide's rings to be worth more.</summary>
        RingsRaised = 131072,
        /// <summary>A stumble cost everything above a full bolt.</summary>
        ChargeSpilled = 262144,
        /// <summary>The cloud is on its way to attack.</summary>
        AttackStarted = 524288,
        /// <summary>Came through a whole attack without a stumble.</summary>
        AttackSurvived = 1048576
    }

    public struct RecordedSwipe
    {
        public int Step;
        public Swipe Swipe;
    }

    /// <summary>
    /// One attempt. Call Input() for each swipe and Step() sixty times a second.
    /// Contains no graphics and no decimals, so any device gets the same result.
    /// </summary>
    public sealed class Run
    {
        private const int Fps = Settings.StepsPerSecond;

        private readonly Settings _s;
        private readonly List<RecordedSwipe> _swipes = new List<RecordedSwipe>();
        private readonly List<Swipe> _pending = new List<Swipe>();

        private long _pos;              // distance in 1/60 mm, so a step adds exactly "speed"
        private long _side;             // sideways position in mm x LaneChangeSteps
        private int _jumpTick = -1;
        private int _slideTick = -1;
        private int _jumpMemory;
        private int _slideMemory;
        private int _turnMemory;
        private int _laneMemory;        // a sideways swipe made just before landing
        private int _laneMemoryWay;
        private bool _attackClean;      // no stumble, and no flying off, since the attack began
        private int _stepsPastEdge;
        private int _forgivenGap = -1;
        private int _rowCursor;         // first row not yet fully behind us
        private int _hitRow = -1;       // obstacle we already bounced off
        private int _hitSlot;
        private int _glideTick = -1;
        private int _glides;
        private bool _turnedForPlayer;  // the current corner was taken without a swipe
        private int _perfectCorner = -1;    // corner already rewarded, so it pays only once
        private int _slideBegan;            // swiping down again does not make a slide "last moment"
        private readonly int[] _inPathStep = { -100000, -100000, -100000 };   // when we last ran straight at each lane's obstacle

        public readonly ulong Seed;
        public readonly Course Course;

        public int StepNumber { get; private set; }
        public int TargetLane { get; private set; }
        public int StumbleStepsLeft { get; private set; }
        public bool TurnReady { get; private set; }
        public RunEnd End { get; private set; }
        public StepEvents Events { get; private set; }

        /// <summary>From Settings.FullCharge on, the next jump becomes a glide. It can go on up to Settings.TripleRingsAt.</summary>
        public int Charge { get; private set; }
        /// <summary>From the moment the cloud sets out to attack until its last blow has passed.</summary>
        public bool UnderAttack { get; private set; }
        /// <summary>How many times the usual metres the rings would be worth if the glide began now.</summary>
        public int RingWorth { get { return Charge >= _s.TripleRingsAt ? 3 : Charge >= _s.DoubleRingsAt ? 2 : 1; } }
        public int BonusMetres { get; private set; }
        /// <summary>The current glide, or the latest one, or null.</summary>
        public Glide Glide { get; private set; }

        public long PositionMm { get { return _pos / Fps; } }
        public int Metres { get { return (int)(_pos / Fps / 1000); } }
        public int Score { get { return Metres + BonusMetres; } }
        public int SideMm { get { return (int)(_side / _s.LaneChangeSteps); } }
        public int HeightMm
        {
            get { return _glideTick >= 0 ? _s.GlideHeightAt(_glideTick) : _jumpTick >= 0 ? _s.JumpHeightAt(_jumpTick) : 0; }
        }
        public bool InAir { get { return _jumpTick >= 0 || _glideTick >= 0; } }
        public bool Gliding { get { return _glideTick >= 0; } }
        /// <summary>Steps since launch, or -1 when not gliding.</summary>
        public int GlideTick { get { return _glideTick; } }
        public bool BoltIsFull { get { return Charge >= _s.FullCharge; } }
        public bool Sliding { get { return _slideTick >= 0; } }

        /// <summary>Steps into the jump or slide that is under way, or -1.</summary>
        public int JumpTick { get { return _jumpTick; } }
        public int SlideTick { get { return _slideTick; } }
        public int StepsPastEdge { get { return _stepsPastEdge; } }
        public int SpeedMmPerSec { get { return _s.SpeedAt(PositionMm); } }
        public int NextRowIndex { get { return _rowCursor; } }
        public IList<RecordedSwipe> Swipes { get { return _swipes; } }

        public Run(ulong seed, Settings settings)
        {
            _s = settings;
            Seed = seed;
            Course = new Course(seed, settings);
        }

        /// <summary>A run on a course that begins with fixed rows. Only for lessons; it is never scored.</summary>
        internal Run(ulong seed, Settings settings, IEnumerable<Row> first)
        {
            _s = settings;
            Seed = seed;
            Course = new Course(seed, settings, first);
        }

        /// <summary>More swipes than this in one step are ignored. No hand is that fast.</summary>
        public const int MaxSwipesPerStep = 4;

        /// <summary>Record a swipe. It takes effect on the next step.</summary>
        public void Input(Swipe swipe)
        {
            if (End != RunEnd.None || _pending.Count >= MaxSwipesPerStep) return;
            RecordedSwipe r;
            r.Step = StepNumber + 1;
            r.Swipe = swipe;
            _swipes.Add(r);
            _pending.Add(swipe);
        }

        public void Step()
        {
            if (End != RunEnd.None) return;
            Events = StepEvents.None;
            StepNumber++;

            for (int i = 0; i < _pending.Count; i++) Apply(_pending[i]);
            _pending.Clear();

            long before = PositionMm;
            int sideBefore = SideMm;
            _pos += _s.SpeedAt(before);
            MoveSideways();
            bool landed = AdvanceJumpAndSlide();
            SkipPassedRows();
            WatchAttack();

            CheckCorner();
            CheckGap(landed);
            UseRememberedSwipes();
            CheckObstacles(before, sideBefore);
            CollectSparks(before);
            CollectRing();

            if (StumbleStepsLeft > 0) StumbleStepsLeft--;
            if (_jumpMemory > 0) _jumpMemory--;
            if (_slideMemory > 0) _slideMemory--;
            if (_turnMemory > 0) _turnMemory--;
            if (_laneMemory > 0) _laneMemory--;
        }

        // ---------------------------------------------------------- swipes

        private void Apply(Swipe swipe)
        {
            switch (swipe)
            {
                case Swipe.Left: Sideways(-1); break;
                case Swipe.Right: Sideways(1); break;
                case Swipe.Up:
                    _slideMemory = 0;
                    if (InAir) _jumpMemory = _s.EarlySwipeSteps; else StartJump();
                    break;
                case Swipe.Down:
                    _jumpMemory = 0;
                    if (InAir) _slideMemory = _s.EarlySwipeSteps; else StartSlide();
                    break;
            }
        }

        private void Sideways(int direction)
        {
            Row corner = NextRowIfCorner();
            // Swiping for a corner that was just taken for you must not throw you sideways.
            if (corner != null && _turnedForPlayer && !Gliding && corner.TurnDirection == direction)
            {
                if (corner.StartMm >= Glide.LandMm) RewardPerfectTurn(corner);
                return;
            }
            // In a glide, swipes steer, unless the corner comes after the landing.
            if (corner != null && Gliding && corner.StartMm < Glide.LandMm) corner = null;
            bool matches = corner != null && !TurnReady && corner.TurnDirection == direction;
            if (matches && InTurnWindow(corner))
            {
                AcceptTurn();
                RewardPerfectTurn(corner);
                return;
            }
            // Too early for the corner: move a lane as usual, but remember it as a turn too.
            if (matches) _turnMemory = _s.EarlySwipeSteps;

            // No steering in a jump. A swipe just before landing counts on landing.
            if (InAir && !Gliding)
            {
                _laneMemory = _s.EarlySwipeSteps;
                _laneMemoryWay = direction;
                return;
            }
            ChangeLane(direction);
        }

        private void ChangeLane(int direction)
        {
            _laneMemory = 0;
            int lane = TargetLane + direction;
            if (lane < -1 || lane > 1)
            {
                Events |= StepEvents.EdgeOfPath;
                return;
            }
            TargetLane = lane;
            Events |= StepEvents.LaneChanged;
        }

        private void RewardPerfectTurn(Row corner)
        {
            if (Gliding || _perfectCorner == corner.Index) return;
            if (Math.Abs(PositionMm - corner.StartMm) > (long)SpeedMmPerSec * _s.PerfectTurnMs / 1000) return;
            _perfectCorner = corner.Index;
            Events |= StepEvents.PerfectTurn;
            AddCharge(_s.PerfectTurnCharge);
        }

        private void StartJump()
        {
            _jumpMemory = 0;
            _slideTick = -1;
            _stepsPastEdge = 0;
            Events |= StepEvents.Jumped;
            if (!BoltIsFull)
            {
                _jumpTick = 0;
                return;
            }
            _attackClean = false;
            int worth = RingWorth;
            Charge = 0;
            _glideTick = 0;
            Glide = Glide.Launch(_s, Course, Seed, _glides++, _pos, _rowCursor);
            Glide.RingWorth = worth;
            Events |= StepEvents.GlideStarted;
        }

        private void StartSlide()
        {
            _slideMemory = 0;
            if (_slideTick < 0) _slideBegan = StepNumber;
            _slideTick = 0;
            Events |= StepEvents.Slid;
        }

        private void AcceptTurn()
        {
            _turnMemory = 0;
            _laneMemory = 0;
            TurnReady = true;
            Events |= StepEvents.TurnAccepted;
        }

        private void UseRememberedSwipes()
        {
            if (End != RunEnd.None || InAir) return;
            if (_laneMemory > 0) ChangeLane(_laneMemoryWay);
            if (_jumpMemory > 0) StartJump();
            else if (_slideMemory > 0) StartSlide();
        }

        // -------------------------------------------------------- movement

        private void MoveSideways()
        {
            long target = (long)TargetLane * _s.LaneWidthMm * _s.LaneChangeSteps;
            if (_side < target) _side = Math.Min(target, _side + _s.LaneWidthMm);
            else if (_side > target) _side = Math.Max(target, _side - _s.LaneWidthMm);
        }

        private bool AdvanceJumpAndSlide()
        {
            bool landed = false;
            if (_jumpTick >= 0 && ++_jumpTick >= _s.JumpSteps)
            {
                _jumpTick = -1;
                landed = true;
                Events |= StepEvents.Landed;
            }
            if (_glideTick >= 0 && ++_glideTick >= _s.GlideSteps)
            {
                _glideTick = -1;
                landed = true;
                Events |= StepEvents.Landed | StepEvents.GlideEnded;
            }
            if (_slideTick >= 0 && ++_slideTick >= _s.SlideSteps && !UnderHighObstacle())
                _slideTick = -1;
            return landed;
        }

        // ---------------------------------------------------- course checks

        private void SkipPassedRows()
        {
            while (Course[_rowCursor].EndMm <= PositionMm)
            {
                Row row = Course[_rowCursor];
                if (row.Kind == RowKind.Corner)
                {
                    // A corner is only finished if it was turned; CheckCorner ends the run otherwise.
                    TurnReady = false;
                    _turnedForPlayer = false;
                    _turnMemory = 0;
                }
                _rowCursor++;
            }
        }

        private void WatchAttack()
        {
            Row row = Course[_rowCursor];
            if (!UnderAttack)
            {
                if (!row.Attack || row.Cleared || Gliding) return;
                UnderAttack = _attackClean = true;
                Events |= StepEvents.AttackStarted;
                return;
            }
            if (row.Attack || row.Kind == RowKind.Corner) return;
            UnderAttack = false;
            if (!_attackClean) return;
            Events |= StepEvents.AttackSurvived;
            AddCharge(_s.AttackCharge);
        }

        private Row NextRowIfCorner()
        {
            Row row = Course[_rowCursor];
            return row.Kind == RowKind.Corner ? row : null;
        }

        private bool InTurnWindow(Row corner)
        {
            long open = corner.StartMm - (long)SpeedMmPerSec * _s.TurnWindowMs / 1000;
            return PositionMm >= open && PositionMm <= corner.StartMm + _s.TurnLateMm;
        }

        private void CheckCorner()
        {
            Row corner = NextRowIfCorner();
            if (corner == null || TurnReady) return;
            if (_turnMemory > 0 && InTurnWindow(corner)) AcceptTurn();
            else if (PositionMm >= corner.StartMm && (Gliding || Glide != null && corner.StartMm < Glide.SafeUntilMm))
            {
                // Flying over it, or just landed: follow the path without needing a swipe.
                AcceptTurn();
                _turnedForPlayer = true;
            }
            else if (PositionMm > corner.StartMm + _s.TurnLateMm) Finish(RunEnd.MissedTurn);
        }

        private void CheckGap(bool landed)
        {
            if (End != RunEnd.None) return;
            Row row = Course[_rowCursor];
            bool overGap = !InAir && row.Kind == RowKind.Gap && !row.Cleared && row.Index != _forgivenGap
                           && PositionMm >= row.StartMm;
            if (!overGap)
            {
                _stepsPastEdge = 0;
                return;
            }
            if (landed)
            {
                if (row.EndMm - PositionMm <= _s.LandingForgivenessMm) _forgivenGap = row.Index;
                else Finish(RunEnd.FellInGap);
                return;
            }
            if (++_stepsPastEdge > _s.LateJumpSteps) Finish(RunEnd.FellInGap);
        }

        private bool UnderHighObstacle()
        {
            Row row = Course[_rowCursor];
            if (row.Kind != RowKind.Obstacles || row.Cleared) return false;
            for (int slot = 0; slot < 3; slot++)
                if (row.Hazards[slot] == Hazard.High && Alongside(row, slot, PositionMm) && TouchesSide(slot, SideMm))
                    return true;
            return false;
        }

        // -------------------------------------------------------- obstacles

        private static bool Alongside(Row row, int slot, long mm)
        {
            return mm >= row.StartMm && mm < row.StartMm + row.LengthsMm[slot];
        }

        private int CentreOf(int slot) { return (slot - 1) * _s.LaneWidthMm; }

        private bool TouchesSide(int slot, int sideMm)
        {
            return Math.Abs(sideMm - CentreOf(slot)) < _s.ObstacleHalfWidthMm + _s.PlayerHalfWidthMm;
        }

        private bool Clears(Hazard hazard)
        {
            switch (hazard)
            {
                case Hazard.None: return true;
                case Hazard.Low: return InAir && HeightMm >= _s.LowObstacleHeightMm;
                case Hazard.High: return Sliding && !InAir || Gliding && HeightMm >= _s.HighObstacleTopMm;
                default: return Gliding && HeightMm >= _s.BlockHeightMm;
            }
        }

        private void CheckObstacles(long before, int sideBefore)
        {
            if (End != RunEnd.None) return;
            Row row = Course[_rowCursor];
            if (row.Kind != RowKind.Obstacles || row.Cleared) return;
            if (PositionMm < row.StartMm)
            {
                for (int slot = 0; slot < 3; slot++)
                    if (row.Hazards[slot] != Hazard.None && SideMm == CentreOf(slot)) _inPathStep[slot] = StepNumber;
                return;
            }

            // Once clear of an obstacle we bounced off, it can hit us again.
            if (_hitRow == row.Index && !TouchesSide(_hitSlot, SideMm)) _hitRow = -1;

            for (int slot = 0; slot < 3; slot++)
            {
                if (_hitRow == row.Index && _hitSlot == slot) continue;
                if (!Alongside(row, slot, PositionMm) || !TouchesSide(slot, SideMm)) continue;
                if (Clears(row.Hazards[slot])) continue;

                int offset = SideMm - CentreOf(slot);
                int away = offset < 0 ? -1 : offset > 0 ? 1 : 0;

                if (before < row.StartMm)
                {
                    // Reached its front face this step.
                    if (Math.Abs(offset) <= _s.HeadOnHalfWidthMm || !LaneIsOpen(row, slot + away))
                    {
                        Finish(RunEnd.Crashed);
                        return;
                    }
                    Stumble(row, slot, slot - 1 + away);
                }
                else if (!TouchesSide(slot, sideBefore))
                {
                    // Moved sideways into it: bounce back where we came from.
                    Stumble(row, slot, slot - 1 + away);
                }
                else
                {
                    // Came down on top of it, or stood up under it: trip, but keep going.
                    Stumble(row, slot, TargetLane);
                }
                return;
            }
            if (before < row.StartMm) CheckNearMiss(row);
        }

        /// <summary>Reached a row unharmed. Was it a last-moment escape?</summary>
        private void CheckNearMiss(Row row)
        {
            if (Gliding) return;
            for (int slot = 0; slot < 3; slot++)
            {
                Hazard hazard = row.Hazards[slot];
                if (hazard == Hazard.None) continue;
                bool close = !TouchesSide(slot, SideMm) ? StepNumber - _inPathStep[slot] <= _s.NearMissDodgeSteps
                           : hazard == Hazard.Low ? _jumpTick <= _s.NearMissMoveSteps
                           : StepNumber - _slideBegan <= _s.NearMissMoveSteps;
                if (!close) continue;
                Events |= StepEvents.NearMiss;
                AddCharge(_s.NearMissCharge);
                return;
            }
        }

        // ----------------------------------------------------- bolt charge

        private void AddCharge(int amount)
        {
            if (Gliding) return;
            bool wasFull = BoltIsFull;
            int worth = RingWorth;
            Charge = Math.Min(_s.TripleRingsAt, Charge + amount);
            if (BoltIsFull && !wasFull) Events |= StepEvents.BoltFull;
            if (RingWorth > worth) Events |= StepEvents.RingsRaised;
        }

        private void CollectSparks(long before)
        {
            if (End != RunEnd.None || Gliding) return;
            Row row = Course[_rowCursor];
            if (Math.Abs(SideMm - CentreOf(row.SparkSlot)) > _s.SparkReachMm) return;
            for (int i = 0; i < row.SparksMm.Length; i++)
            {
                if (row.SparksMm[i] <= before || row.SparksMm[i] > PositionMm) continue;
                row.SparksTaken |= 1 << i;
                Events |= StepEvents.SparkTaken;
                if (row.SparkKind == SparkKind.Storm) Events |= StepEvents.StormSparkTaken;
                if (row.SparkKind == SparkKind.Big) Events |= StepEvents.BigSparkTaken;
                AddCharge(row.SparkCharge);
            }
        }

        private void CollectRing()
        {
            if (End != RunEnd.None || !Gliding) return;
            foreach (Ring ring in Glide.Rings)
            {
                if (ring.Tick != _glideTick || Math.Abs(SideMm - CentreOf(ring.Slot)) > _s.RingReachMm) continue;
                ring.Taken = true;
                BonusMetres += _s.RingBonusMetres * Glide.RingWorth;
                Events |= StepEvents.RingTaken;
            }
        }

        private bool LaneIsOpen(Row row, int slot)
        {
            return slot >= 0 && slot <= 2 && (!Alongside(row, slot, PositionMm) || Clears(row.Hazards[slot]));
        }

        private void Stumble(Row row, int slot, int laneAfter)
        {
            Events |= StepEvents.Stumbled;
            _attackClean = false;
            TargetLane = laneAfter;
            _laneMemory = 0;
            _hitRow = row.Index;
            _hitSlot = slot;
            if (Charge > _s.FullCharge)
            {
                Charge = _s.FullCharge;
                Events |= StepEvents.ChargeSpilled;
            }
            if (StumbleStepsLeft > 0) Finish(RunEnd.CaughtByCloud);
            else StumbleStepsLeft = _s.StumbleSteps + 1;    // +1: this step counts one down
        }

        private void Finish(RunEnd reason)
        {
            End = reason;
            Events |= StepEvents.Ended;
        }

        /// <summary>Fingerprint of the exact state, used to prove two devices agree.</summary>
        public ulong StateHash()
        {
            unchecked
            {
                ulong h = 14695981039346656037UL;
                long[] parts = {
                    StepNumber, _pos, _side, TargetLane, _jumpTick, _slideTick, _jumpMemory, _slideMemory,
                    _turnMemory, _stepsPastEdge, _rowCursor, _forgivenGap, _hitRow, _hitSlot, StumbleStepsLeft, TurnReady ? 1 : 0, (int)End,
                    Charge, BonusMetres, _glideTick, _glides, _turnedForPlayer ? 1 : 0,
                    _perfectCorner, _slideBegan, _laneMemory, _laneMemoryWay,
                    UnderAttack ? 1 : 0, _attackClean ? 1 : 0
                };
                for (int i = 0; i < parts.Length; i++) h = (h ^ (ulong)parts[i]) * 1099511628211UL;
                return h;
            }
        }
    }
}
