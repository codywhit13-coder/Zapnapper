namespace Runner.Rules
{
    /// <summary>
    /// The course everyone runs in a given week. Weeks change on Monday at 00:00 UTC and are numbered
    /// from Monday 5 January 1970. Times are milliseconds since 1 January 1970, UTC; the caller reads
    /// the clock, so these rules stay repeatable.
    /// </summary>
    public static class Weekly
    {
        public const long WeekMs = 7L * 24 * 60 * 60 * 1000;
        private const long FirstMondayMs = 4L * 24 * 60 * 60 * 1000;

        public static long WeekAt(long unixMs)
        {
            long since = unixMs - FirstMondayMs;
            return since >= 0 ? since / WeekMs : (since + 1) / WeekMs - 1;
        }

        /// <summary>The moment a week begins.</summary>
        public static long StartsAt(long week) { return FirstMondayMs + week * WeekMs; }

        /// <summary>Never change this: every phone and the server must get the same course.</summary>
        public static ulong Seed(long week)
        {
            unchecked { return new Dice((ulong)week ^ 0x7A61706E61707065UL).Next(); }
        }
    }
}
