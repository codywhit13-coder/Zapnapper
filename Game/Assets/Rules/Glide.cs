namespace Runner.Rules
{
    public sealed class Ring
    {
        /// <summary>Steps after launch when the runner reaches it.</summary>
        public int Tick;
        public long Mm;
        public int Slot;
        public int HeightMm;
        public bool Taken;
    }

    /// <summary>
    /// One flight, worked out completely at the moment of launch: where the
    /// rings are, where it lands, and which stretch is kept safe.
    /// </summary>
    public sealed class Glide
    {
        /// <summary>0 for the first glide of a run, 1 for the second, and so on.</summary>
        public int Number;
        public long StartMm;
        public long LandMm;
        /// <summary>No obstacle, gap or corner needs a swipe between landing and here.</summary>
        public long SafeUntilMm;
        public Ring[] Rings;
        /// <summary>1, 2 or 3 times the usual metres for each ring.</summary>
        public int RingWorth = 1;

        /// <summary>Plans a flight and sweeps its landing stretch clear.</summary>
        internal static Glide Launch(Settings s, Course course, ulong seed, int number, long position, int nextRow)
        {
            const int fps = Settings.StepsPerSecond;
            var glide = new Glide();
            glide.Number = number;
            glide.StartMm = position / fps;
            glide.Rings = new Ring[s.RingsInGlide];

            // The nth glide of a course has the same rings for everyone.
            Dice dice;
            unchecked { dice = new Dice((seed ^ 0x61C8864680B583EBUL) + (ulong)number * 7919UL); }
            int slot = dice.Range(0, 2);
            int ring = 0;
            long sweepFrom = -1;
            for (int tick = 1; tick <= s.GlideSteps; tick++)
            {
                position += s.SpeedAt(position / fps);
                long mm = position / fps;
                if (ring < glide.Rings.Length && tick == s.FirstRingSteps + ring * s.RingSpacingSteps)
                {
                    var r = new Ring();
                    r.Tick = tick;
                    r.Mm = mm;
                    r.Slot = slot;
                    r.HeightMm = s.GlideHeightAt(tick);
                    glide.Rings[ring++] = r;
                    // Never more than one lane from ring to ring.
                    slot += dice.Range(-1, 1);
                    if (slot < 0) slot = 0;
                    if (slot > 2) slot = 2;
                }
                // Coming down, too low to pass over the tallest obstacle.
                if (sweepFrom < 0 && tick >= s.GlideClimbSteps && s.GlideHeightAt(tick) <= s.HighObstacleTopMm)
                    sweepFrom = mm;
            }
            glide.LandMm = position / fps;
            glide.SafeUntilMm = glide.LandMm + Course.DistanceFor(s, s.LandingClearMs, glide.LandMm);

            for (int i = nextRow; course[i].StartMm < glide.SafeUntilMm; i++)
                if (course[i].Kind != RowKind.Corner && course[i].EndMm > sweepFrom) course[i].Cleared = true;
            return glide;
        }
    }
}
