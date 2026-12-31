using System;
using System.Collections.Generic;
using System.Globalization;

namespace Runner.Rules
{
    /// <summary>
    /// Every tuning number, read from Settings.txt. Whole numbers only, so the
    /// phone and the server always agree.
    /// </summary>
    public sealed class Settings
    {
        public const int StepsPerSecond = 60;

        /// <summary>Raise this whenever rule code changes in a way that alters scores.</summary>
        public const int RulesVersion = 5;

        public readonly string GameName;
        public readonly string BundleId;

        public readonly int LaneWidthMm;
        public readonly int StartSpeed;
        public readonly int TopSpeed;
        public readonly int TopSpeedAtMetres;

        public readonly int LaneChangeSteps;
        public readonly int JumpSteps;
        public readonly int JumpHeightMm;
        public readonly int SlideSteps;

        public readonly int EarlySwipeSteps;
        public readonly int LateJumpSteps;
        public readonly int LandingForgivenessMm;

        public readonly int TurnWindowMs;
        public readonly int TurnLateMm;

        public readonly int StumbleSteps;
        public readonly int HeadOnHalfWidthMm;

        public readonly int PlayerHalfWidthMm;
        public readonly int ObstacleHalfWidthMm;
        public readonly int LowObstacleHeightMm;
        public readonly int ThinObstacleLengthMm;
        public readonly int BlockMinLengthMm;
        public readonly int BlockMaxLengthMm;

        public readonly int FirstObstacleMs;
        public readonly int RowSpacingStartMs;
        public readonly int RowSpacingTopMs;
        public readonly int ClearAfterCornerMs;
        public readonly int ClearBeforeCornerMs;
        public readonly int GapMs;
        public readonly int GapPercent;
        public readonly int MinLegMetres;
        public readonly int MaxLegMetres;

        public readonly int DifficultyTopAtMetres;
        public readonly int SafeLaneEmptyStartPercent;
        public readonly int SafeLaneEmptyTopPercent;
        public readonly int OtherLaneEmptyStartPercent;
        public readonly int OtherLaneEmptyTopPercent;
        public readonly int WaveMetres;
        public readonly int RestMetres;
        public readonly int WaveSwingPercent;
        public readonly int RestLaneEmptyPercent;
        public readonly int RestSpacingPercent;

        public readonly int AttackMetres;
        public readonly int AttackWarnMs;
        public readonly int AttackGustPercent;
        public readonly int AttackSecondLaneStartPercent;
        public readonly int AttackSecondLaneTopPercent;
        public readonly int AttackCharge;
        public readonly int PlaceDangerPercent;

        public readonly int FullCharge;
        public readonly int SparkCharge;
        public readonly int NearMissCharge;
        public readonly int PerfectTurnCharge;
        public readonly int DoubleRingsAt;
        public readonly int TripleRingsAt;
        public readonly int PerfectTurnMs;
        public readonly int NearMissDodgeSteps;
        public readonly int NearMissMoveSteps;

        public readonly int SparkLinePercent;
        public readonly int SparksInLine;
        public readonly int SparkSpacingMm;
        public readonly int SparkReachMm;
        public readonly int SparkClearMs;
        public readonly int StormSparkPercent;
        public readonly int StormSparkCharge;
        public readonly int StormSparkClearMs;
        public readonly int BigSparkPercent;
        public readonly int BigSparkAtLeastEvery;
        public readonly int BigSparkCharge;

        public readonly int GlideSteps;
        public readonly int GlideClimbSteps;
        public readonly int GlideHeightMm;
        public readonly int LandingClearMs;
        public readonly int RingsInGlide;
        public readonly int FirstRingSteps;
        public readonly int RingSpacingSteps;
        public readonly int RingBonusMetres;
        public readonly int RingReachMm;
        public readonly int BlockHeightMm;
        public readonly int HighObstacleTopMm;

        /// <summary>Fingerprint of every number that can affect a score (not the names).</summary>
        public readonly ulong Fingerprint;

        /// <summary>Length of the curved path through a corner platform (a quarter circle).</summary>
        public int CornerLengthMm
        {
            get { return (int)((long)LaneWidthMm * 3 * 15708 / 20000); }
        }

        private readonly Dictionary<string, string> _values;
        private ulong _hash = 14695981039346656037UL;

        public Settings(string text)
        {
            _values = Parse(text);

            GameName = Take("GameName");
            BundleId = Take("BundleId");

            Mix(RulesVersion);
            LaneWidthMm = Number("LaneWidthMm", 500, 10000);
            StartSpeed = Number("StartSpeedMmPerSec", 1000, 60000);
            TopSpeed = Number("TopSpeedMmPerSec", StartSpeed, 60000);
            TopSpeedAtMetres = Number("TopSpeedAtMetres", 1, 100000);

            LaneChangeSteps = Steps("LaneChangeMs");
            JumpSteps = Steps("JumpMs");
            JumpHeightMm = Number("JumpHeightMm", 100, 10000);
            SlideSteps = Steps("SlideMs");

            EarlySwipeSteps = Steps("EarlySwipeMs");
            LateJumpSteps = Steps("LateJumpMs");
            LandingForgivenessMm = Number("LandingForgivenessMm", 0, 5000);

            TurnWindowMs = Number("TurnWindowMs", 0, 5000);
            // Leave at least one step before the platform ends, so a missed turn is always caught.
            TurnLateMm = Number("TurnLateMm", 0, CornerLengthMm - TopSpeed / StepsPerSecond - 1);

            StumbleSteps = Steps("StumbleMs");
            HeadOnHalfWidthMm = Number("HeadOnHalfWidthMm", 0, 5000);

            PlayerHalfWidthMm = Number("PlayerHalfWidthMm", 1, 2000);
            ObstacleHalfWidthMm = Number("ObstacleHalfWidthMm", 1, 5000);
            LowObstacleHeightMm = Number("LowObstacleHeightMm", 1, JumpHeightMm - 1);
            // Must be longer than one step at top speed, or a runner could skip through it.
            ThinObstacleLengthMm = Number("ThinObstacleLengthMm", TopSpeed / StepsPerSecond + 1, 10000);
            BlockMinLengthMm = Number("BlockMinLengthMm", ThinObstacleLengthMm, 50000);
            BlockMaxLengthMm = Number("BlockMaxLengthMm", BlockMinLengthMm, 50000);

            FirstObstacleMs = Number("FirstObstacleMs", 1500, 60000);
            RowSpacingStartMs = Number("RowSpacingStartMs", 100, 10000);
            RowSpacingTopMs = Number("RowSpacingTopMs", 100, 10000);
            ClearAfterCornerMs = Number("ClearAfterCornerMs", 1500, 10000);
            ClearBeforeCornerMs = Number("ClearBeforeCornerMs", 100, 10000);
            GapMs = Number("GapMs", 50, 5000);
            GapPercent = Number("GapPercent", 0, 100);
            MinLegMetres = Number("MinLegMetres", 40, 10000);
            MaxLegMetres = Number("MaxLegMetres", MinLegMetres, 10000);

            DifficultyTopAtMetres = Number("DifficultyTopAtMetres", 1, 100000);
            SafeLaneEmptyStartPercent = Number("SafeLaneEmptyStartPercent", 0, 100);
            SafeLaneEmptyTopPercent = Number("SafeLaneEmptyTopPercent", 0, 100);
            OtherLaneEmptyStartPercent = Number("OtherLaneEmptyStartPercent", 0, 100);
            OtherLaneEmptyTopPercent = Number("OtherLaneEmptyTopPercent", 0, 100);
            WaveMetres = Number("WaveMetres", 100, 100000);
            RestMetres = Number("RestMetres", 0, WaveMetres - 1);
            WaveSwingPercent = Number("WaveSwingPercent", 0, 100);
            RestLaneEmptyPercent = Number("RestLaneEmptyPercent", 0, 100);
            RestSpacingPercent = Number("RestSpacingPercent", 100, 1000);

            AttackMetres = Number("AttackMetres", 0, WaveMetres - RestMetres - 1);
            AttackWarnMs = Number("AttackWarnMs", 1000, 10000);
            AttackGustPercent = Number("AttackGustPercent", 0, 100);
            AttackSecondLaneStartPercent = Number("AttackSecondLaneStartPercent", 0, 100);
            AttackSecondLaneTopPercent = Number("AttackSecondLaneTopPercent", 0, 100);
            AttackCharge = Number("AttackCharge", 0, 100000);
            PlaceDangerPercent = Number("PlaceDangerPercent", 0, 100);

            FullCharge = Number("FullCharge", 1, 100000);
            SparkCharge = Number("SparkCharge", 0, 100000);
            NearMissCharge = Number("NearMissCharge", 0, 100000);
            PerfectTurnCharge = Number("PerfectTurnCharge", 0, 100000);
            DoubleRingsAt = Number("DoubleRingsAt", FullCharge + 1, 1000000);
            TripleRingsAt = Number("TripleRingsAt", DoubleRingsAt + 1, 1000000);
            PerfectTurnMs = Number("PerfectTurnMs", 0, 5000);
            NearMissDodgeSteps = Steps("NearMissDodgeMs");
            NearMissMoveSteps = Steps("NearMissMoveMs");

            SparkLinePercent = Number("SparkLinePercent", 0, 100);
            SparksInLine = Number("SparksInLine", 1, 30);
            SparkSpacingMm = Number("SparkSpacingMm", 100, 20000);
            SparkReachMm = Number("SparkReachMm", 1, LaneWidthMm);
            SparkClearMs = Number("SparkClearMs", 100, 10000);
            StormSparkPercent = Number("StormSparkPercent", 0, 100);
            StormSparkCharge = Number("StormSparkCharge", 0, 100000);
            // Time enough to see the last one go and still jump or slide.
            StormSparkClearMs = Number("StormSparkClearMs", 250, 10000);
            BigSparkPercent = Number("BigSparkPercent", 0, 100);
            BigSparkAtLeastEvery = Number("BigSparkAtLeastEvery", 1, 100000);
            BigSparkCharge = Number("BigSparkCharge", 0, 100000);

            GlideSteps = Steps("GlideMs");
            GlideClimbSteps = Steps("GlideClimbMs");
            BlockHeightMm = Number("BlockHeightMm", 1, 20000);
            HighObstacleTopMm = Number("HighObstacleTopMm", BlockHeightMm, 20000);
            GlideHeightMm = Number("GlideHeightMm", HighObstacleTopMm + 1, 50000);
            LandingClearMs = Number("LandingClearMs", 1500, 10000);
            RingsInGlide = Number("RingsInGlide", 0, 30);
            FirstRingSteps = Steps("FirstRingMs");
            RingSpacingSteps = Steps("RingSpacingMs");
            RingBonusMetres = Number("RingBonusMetres", 0, 1000);
            RingReachMm = Number("RingReachMm", 1, LaneWidthMm);

            if (GlideClimbSteps >= GlideSteps)
                throw new FormatException("Settings: the glide must last longer than its climb.");
            if (RingsInGlide > 0 && FirstRingSteps + (RingsInGlide - 1) * RingSpacingSteps >= GlideSteps)
                throw new FormatException("Settings: the rings do not fit inside the glide.");
            if (ObstacleHalfWidthMm + PlayerHalfWidthMm >= LaneWidthMm)
                throw new FormatException("Settings: obstacles are so wide they would hit you in the next lane.");

            foreach (string unused in _values.Keys)
                throw new FormatException("Settings: unknown setting \"" + unused + "\".");

            Fingerprint = _hash;
        }

        /// <summary>Speed in mm per second. Depends only on how far you have run.</summary>
        public int SpeedAt(long mm)
        {
            long full = (long)TopSpeedAtMetres * 1000;
            if (mm <= 0) return StartSpeed;
            if (mm >= full) return TopSpeed;
            return StartSpeed + (int)((TopSpeed - StartSpeed) * mm / full);
        }

        /// <summary>Feet height in mm, a given number of steps into a jump.</summary>
        public int JumpHeightAt(int tick)
        {
            if (tick <= 0 || tick >= JumpSteps) return 0;
            return (int)(4L * JumpHeightMm * tick * (JumpSteps - tick) / ((long)JumpSteps * JumpSteps));
        }

        /// <summary>Feet height in mm, a given number of steps into a glide: a quick climb, then a long swoop down.</summary>
        public int GlideHeightAt(int tick)
        {
            if (tick <= 0 || tick >= GlideSteps) return 0;
            long left, span;
            if (tick < GlideClimbSteps) { left = GlideClimbSteps - tick; span = GlideClimbSteps; }
            else { left = tick - GlideClimbSteps; span = GlideSteps - GlideClimbSteps; }
            return (int)(GlideHeightMm - GlideHeightMm * left * left / (span * span));
        }

        /// <summary>True in the short rest at the end of each wave.</summary>
        public bool RestAt(long mm)
        {
            return mm % ((long)WaveMetres * 1000) >= (long)(WaveMetres - RestMetres) * 1000;
        }

        /// <summary>True at the peak of a wave, where the cloud attacks. The rest follows straight after.</summary>
        public bool AttackAt(long mm)
        {
            long into = mm % ((long)WaveMetres * 1000), end = (long)(WaveMetres - RestMetres) * 1000;
            return into < end && into >= end - (long)AttackMetres * 1000;
        }

        /// <summary>How many places there are. After the last comes the first again.</summary>
        public const int Places = 4;

        /// <summary>Every wave is another place: 0 lantern cliffs, 1 windmills, 2 the wreck, 3 the heart of the storm.</summary>
        public int PlaceAt(long mm) { return mm <= 0 ? 0 : (int)(mm / ((long)WaveMetres * 1000) % Places); }

        /// <summary>How much emptier than usual lanes are here: positive as a wave begins, negative at its peak.</summary>
        public int WaveShift(long mm)
        {
            long into = mm % ((long)WaveMetres * 1000), build = (long)(WaveMetres - RestMetres) * 1000;
            return into >= build ? 0 : WaveSwingPercent - (int)(2 * WaveSwingPercent * into / build);
        }

        /// <summary>A percentage that moves steadily from one value to another as the course gets harder.</summary>
        public int Harder(int startPercent, int topPercent, long mm)
        {
            long full = (long)DifficultyTopAtMetres * 1000;
            if (mm > full) mm = full;
            return startPercent + (int)((topPercent - startPercent) * mm / full);
        }

        private static Dictionary<string, string> Parse(string text)
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            string[] lines = text.Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim().TrimStart('\uFEFF');
                if (line.Length == 0 || line[0] == '#') continue;
                int equals = line.IndexOf('=');
                if (equals < 1) throw new FormatException("Settings line " + (i + 1) + ": expected \"Name = value\".");
                string key = line.Substring(0, equals).Trim();
                if (values.ContainsKey(key)) throw new FormatException("Settings: \"" + key + "\" appears twice.");
                values.Add(key, line.Substring(equals + 1).Trim());
            }
            return values;
        }

        private string Take(string key)
        {
            string value;
            if (!_values.TryGetValue(key, out value) || value.Length == 0)
                throw new FormatException("Settings: \"" + key + "\" is missing.");
            _values.Remove(key);
            return value;
        }

        private int Number(string key, int min, int max)
        {
            string raw = Take(key);
            int value;
            if (!int.TryParse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
                throw new FormatException("Settings: \"" + key + "\" must be a whole number, not \"" + raw + "\".");
            if (value < min || value > max)
                throw new FormatException("Settings: \"" + key + "\" must be between " + min + " and " + max + ".");
            Mix(value);
            return value;
        }

        private int Steps(string key)
        {
            int ms = Number(key, 17, 60000);
            return (ms * StepsPerSecond + 500) / 1000;
        }

        private void Mix(int value)
        {
            unchecked
            {
                for (int i = 0; i < 4; i++)
                {
                    _hash ^= (byte)(value >> (i * 8));
                    _hash *= 1099511628211UL;
                }
            }
        }
    }
}
