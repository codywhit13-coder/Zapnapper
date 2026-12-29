using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Runner.Rules
{
    /// <summary>
    /// A finished run as the server will receive it: the course seed plus every
    /// swipe and its step number. The score is always recalculated, never trusted.
    /// </summary>
    public sealed class Replay
    {
        /// <summary>About two hours of play. Longer runs are refused.</summary>
        public const int MaxSteps = 2 * 60 * 60 * Settings.StepsPerSecond;

        /// <summary>Far more than two hours of swiping needs. Longer texts are refused unread.</summary>
        public const int MaxTextLength = 1000000;

        public ulong Seed;
        public ulong SettingsFingerprint;
        public int LastStep;
        public readonly List<RecordedSwipe> Swipes = new List<RecordedSwipe>();

        public static Replay From(Run run, Settings settings)
        {
            var replay = new Replay();
            replay.Seed = run.Seed;
            replay.SettingsFingerprint = settings.Fingerprint;
            replay.LastStep = run.StepNumber;
            replay.Swipes.AddRange(run.Swipes);
            return replay;
        }

        /// <summary>Plays the swipes back and returns the finished run.</summary>
        public Run Play(Settings settings)
        {
            if (SettingsFingerprint != settings.Fingerprint)
                throw new FormatException("Replay was made with different settings.");
            if (LastStep < 1 || LastStep > MaxSteps)
                throw new FormatException("Replay length is not possible.");

            var run = new Run(Seed, settings);
            int next = 0;
            while (run.StepNumber < LastStep && run.End == RunEnd.None)
            {
                int step = run.StepNumber + 1;
                int first = next;
                while (next < Swipes.Count && Swipes[next].Step == step) run.Input(Swipes[next++].Swipe);
                if (next - first > Run.MaxSwipesPerStep) throw new FormatException("Replay has too many swipes at once.");
                run.Step();
            }
            if (next != Swipes.Count) throw new FormatException("Replay has swipes out of order or after the end.");
            if (run.StepNumber != LastStep) throw new FormatException("Replay ends at the wrong step.");
            if (run.End == RunEnd.None) throw new FormatException("Replay stops before the run ended.");
            return run;
        }

        public string ToText()
        {
            var sb = new StringBuilder();
            CultureInfo c = CultureInfo.InvariantCulture;
            sb.Append("R1|").Append(Seed.ToString("x16", c));
            sb.Append('|').Append(SettingsFingerprint.ToString("x16", c));
            sb.Append('|').Append(LastStep.ToString(c)).Append('|');
            for (int i = 0; i < Swipes.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Swipes[i].Step.ToString(c)).Append("LRUD"[(int)Swipes[i].Swipe]);
            }
            return sb.ToString();
        }

        public static Replay FromText(string text)
        {
            if (text.Length > MaxTextLength) throw new FormatException("Replay is too long.");
            string[] parts = text.Split('|');
            if (parts.Length != 5 || parts[0] != "R1") throw new FormatException("Not a replay.");
            CultureInfo c = CultureInfo.InvariantCulture;
            var replay = new Replay();
            if (!ulong.TryParse(parts[1], NumberStyles.AllowHexSpecifier, c, out replay.Seed)
                || !ulong.TryParse(parts[2], NumberStyles.AllowHexSpecifier, c, out replay.SettingsFingerprint)
                || !int.TryParse(parts[3], NumberStyles.None, c, out replay.LastStep))
                throw new FormatException("Replay has a number that makes no sense.");
            if (parts[4].Length == 0) return replay;
            foreach (string item in parts[4].Split(','))
            {
                int kind = item.Length < 2 ? -1 : "LRUD".IndexOf(item[item.Length - 1]);
                if (kind < 0) throw new FormatException("Unknown swipe in replay.");
                RecordedSwipe r;
                if (!int.TryParse(item.Substring(0, item.Length - 1), NumberStyles.None, c, out r.Step))
                    throw new FormatException("Replay has a swipe at an impossible time.");
                r.Swipe = (Swipe)kind;
                replay.Swipes.Add(r);
            }
            return replay;
        }
    }
}
