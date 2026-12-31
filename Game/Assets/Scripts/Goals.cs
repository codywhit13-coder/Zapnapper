using System;
using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// Three small goals, always on show. Each one that is reached makes room for the next and counts towards
    /// new looks (Looks.cs). They never change a run or its score, and they cannot be bought.
    /// </summary>
    public sealed class Goals
    {
        private enum Of { Sparks, StormSparks, BigSparks, Slides, NearMisses, PerfectTurns, Glides, DoubleGlides, TripleGlides, Rings, Attacks, Metres, Place, Clean }

        private struct Goal
        {
            public string Words;
            public Of What;
            public bool OneRun;     // must be done within a single run
            public int Needed;
        }

        private struct Slot
        {
            public int Number;      // which goal
            public int Before;      // progress from earlier runs; for a one-run goal, the best run so far
        }

        public const int Shown = 3;
        private const string Key = "goals";

        private static readonly Goal[] List =
        {
            All("Collect 25 sparks", Of.Sparks, 25), One("Run 300 m", Of.Metres, 300), All("Slide 8 times", Of.Slides, 8),
            All("Make 3 near misses", Of.NearMisses, 3), All("Glide twice", Of.Glides, 2), All("Fly through 8 rings", Of.Rings, 8),
            All("Dodge a whole cloud attack", Of.Attacks, 1), All("Take 3 perfect turns", Of.PerfectTurns, 3), One("Reach Windmill Reach", Of.Place, 1),
            All("Collect 12 storm sparks", Of.StormSparks, 12), One("Run 1000 m in one run", Of.Metres, 1000), One("4 near misses in one run", Of.NearMisses, 4),
            All("Glide with x2 rings", Of.DoubleGlides, 1), One("Run 500 m without a stumble", Of.Clean, 500), All("Dodge 5 cloud attacks", Of.Attacks, 5),
            One("2 perfect turns in one run", Of.PerfectTurns, 2), All("Collect 150 sparks", Of.Sparks, 150), One("Fly through 8 rings in one run", Of.Rings, 8),
            One("Reach the Airship Graveyard", Of.Place, 2), All("Find 2 big sparks", Of.BigSparks, 2), One("Run 1800 m in one run", Of.Metres, 1800),
            All("Glide with x3 rings", Of.TripleGlides, 1), One("Dodge 2 attacks in one run", Of.Attacks, 2), All("Fly through 60 rings", Of.Rings, 60),
            All("Make 30 near misses", Of.NearMisses, 30), One("Run 1000 m without a stumble", Of.Clean, 1000), One("Reach the Heart of the Storm", Of.Place, 3),
            One("Collect 60 sparks in one run", Of.Sparks, 60), All("Glide 25 times", Of.Glides, 25), One("Run 2800 m in one run", Of.Metres, 2800),
            One("Dodge 3 attacks in one run", Of.Attacks, 3), All("Take 25 perfect turns", Of.PerfectTurns, 25), One("15 rings in one run", Of.Rings, 15),
            One("8 near misses in one run", Of.NearMisses, 8), All("Glide 5 times with x3 rings", Of.TripleGlides, 5), One("Run 4000 m in one run", Of.Metres, 4000)
        };

        private static Goal All(string words, Of what, int needed) { return new Goal { Words = words, What = what, Needed = needed }; }
        private static Goal One(string words, Of what, int needed) { return new Goal { Words = words, What = what, Needed = needed, OneRun = true }; }

        /// <summary>After the list, goals go on for ever, a little larger each time round.</summary>
        private static Goal Number(int n)
        {
            if (n < List.Length) return List[n];
            int more = n - List.Length, round = Mathf.Min(more / 6 + 1, 10);
            switch (more % 6)
            {
                case 0: return All("Collect " + 200 * round + " sparks", Of.Sparks, 200 * round);
                case 1: return All("Dodge " + 5 * round + " cloud attacks", Of.Attacks, 5 * round);
                case 2: return All("Fly through " + 50 * round + " rings", Of.Rings, 50 * round);
                case 3: return All("Make " + 20 * round + " near misses", Of.NearMisses, 20 * round);
                case 4: return All("Take " + 15 * round + " perfect turns", Of.PerfectTurns, 15 * round);
                default: return All("Glide " + 10 * round + " times", Of.Glides, 10 * round);
            }
        }

        private readonly bool _remember;
        private readonly Slot[] _slots = new Slot[Shown];
        private readonly bool[] _done = new bool[Shown];
        private readonly int[] _run = new int[Enum.GetValues(typeof(Of)).Length];       // this run
        private int _next;
        private int _cleanFrom;

        /// <summary>How many goals have been reached, ever.</summary>
        public int Reached { get; private set; }

        /// <summary>With "remember" off nothing is read or saved, for checks on a PC.</summary>
        public Goals(bool remember)
        {
            _remember = remember;
            for (int i = 0; i < Shown; i++) _slots[i].Number = i;
            _next = Shown;
            if (!remember) return;
            string[] saved = PlayerPrefs.GetString(Key, "").Split(',');
            var read = new int[2 + 2 * Shown];
            if (saved.Length != read.Length) return;
            for (int i = 0; i < read.Length; i++) if (!int.TryParse(saved[i], out read[i]) || read[i] < 0) return;
            Reached = read[0];
            _next = Mathf.Max(read[1], Shown);
            for (int i = 0; i < Shown; i++)
            {
                _slots[i] = new Slot { Number = read[2 + 2 * i], Before = read[3 + 2 * i] };
                _done[i] = _slots[i].Before >= Number(_slots[i].Number).Needed;
            }
        }

        private void Save()
        {
            if (!_remember) return;
            string all = Reached + "," + _next;
            for (int i = 0; i < Shown; i++) all += "," + _slots[i].Number + "," + Progress(i);
            PlayerPrefs.SetString(Key, all);
            PlayerPrefs.Save();
        }

        public string Words(int slot) { return Number(_slots[slot].Number).Words; }
        public int Needed(int slot) { return Number(_slots[slot].Number).Needed; }
        public bool Done(int slot) { return _done[slot]; }

        public int Progress(int slot)
        {
            Goal goal = Number(_slots[slot].Number);
            int now = _run[(int)goal.What];
            return Mathf.Min(goal.Needed, goal.OneRun ? Mathf.Max(_slots[slot].Before, now) : _slots[slot].Before + now);
        }

        /// <summary>What to show for progress. Places are reached or not.</summary>
        public string Tally(int slot)
        {
            return Number(_slots[slot].Number).What == Of.Place || Needed(slot) == 1 ? "" : Progress(slot) + "/" + Needed(slot);
        }

        /// <summary>Before a run and on the title: goals that were reached make room for new ones.</summary>
        public void Renew()
        {
            Bank();
            for (int i = 0; i < Shown; i++)
            {
                if (!_done[i]) continue;
                _slots[i] = new Slot { Number = _next++ };
                _done[i] = false;
            }
            _cleanFrom = 0;
            Save();
        }

        /// <summary>The run is over, or may be: what it added is kept.</summary>
        public void Bank()
        {
            for (int i = 0; i < Shown; i++) _slots[i].Before = Progress(i);
            Array.Clear(_run, 0, _run.Length);
            Save();
        }

        /// <summary>The app is being left in the middle of a run and may never come back to it.</summary>
        public void Keep() { Save(); }

        /// <summary>After each step of a run. Returns the goal just reached, or -1.</summary>
        public int Watch(Run run, Settings settings)
        {
            StepEvents e = run.Events;
            if (e != StepEvents.None)
            {
                Add(e, StepEvents.SparkTaken, Of.Sparks);
                Add(e, StepEvents.StormSparkTaken, Of.StormSparks);
                Add(e, StepEvents.BigSparkTaken, Of.BigSparks);
                Add(e, StepEvents.Slid, Of.Slides);
                Add(e, StepEvents.NearMiss, Of.NearMisses);
                Add(e, StepEvents.PerfectTurn, Of.PerfectTurns);
                Add(e, StepEvents.GlideStarted, Of.Glides);
                Add(e, StepEvents.RingTaken, Of.Rings);
                Add(e, StepEvents.AttackSurvived, Of.Attacks);
                if ((e & StepEvents.GlideStarted) != 0 && run.Glide.RingWorth >= 2) _run[(int)Of.DoubleGlides]++;
                if ((e & StepEvents.GlideStarted) != 0 && run.Glide.RingWorth >= 3) _run[(int)Of.TripleGlides]++;
                if ((e & StepEvents.Stumbled) != 0) _cleanFrom = run.Metres;
            }
            _run[(int)Of.Metres] = run.Score;
            _run[(int)Of.Place] = Mathf.Max(_run[(int)Of.Place], settings.PlaceAt(run.PositionMm));
            _run[(int)Of.Clean] = Mathf.Max(_run[(int)Of.Clean], run.Metres - _cleanFrom);
            for (int i = 0; i < Shown; i++)
            {
                if (_done[i] || Progress(i) < Needed(i)) continue;
                _done[i] = true;
                Reached++;
                return i;
            }
            return -1;
        }

        private void Add(StepEvents all, StepEvents one, Of what) { if ((all & one) != 0) _run[(int)what]++; }

#if UNITY_STANDALONE || UNITY_EDITOR
        /// <summary>For the PC check: as if so many goals had been reached.</summary>
        public void Pretend(int reached) { Reached = reached; }

        /// <summary>The longest words any goal can show.</summary>
        public static string Longest()
        {
            string longest = "";
            for (int i = 0; i < List.Length + 60; i++) if (Number(i).Words.Length > longest.Length) longest = Number(i).Words;
            return longest;
        }
#endif
    }
}
