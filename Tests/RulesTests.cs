using System;
using System.Collections.Generic;
using System.IO;
using Runner.Rules;

/// <summary>Checks the game rules without any graphics. Run with run-tests.ps1.</summary>
public static class RulesTests
{
    private static Settings S;
    private static string SettingsText;
    private static int _failed;
    private static int _part;
    private static int _parts = 1;

    public static int Main(string[] args)
    {
        SettingsText = File.ReadAllText(args[0]);
        S = new Settings(SettingsText);
        if (args.Length == 3) { _part = int.Parse(args[1]); _parts = int.Parse(args[2]); }

        if (_part == 0) QuickTests();
        SlowTests();

        Console.WriteLine("cross-check " + CrossCheck().ToString("x16"));
        return _failed == 0 ? 0 : 1;
    }

    private static void QuickTests()
    {
        Test("Speed is 10 m/s at the start and 20 m/s from 2,000 m", SpeedCurve);
        Test("Lane change, jump and slide take the times you asked for", MoveTimes);
        Test("An early jump swipe still counts, a very early one does not", EarlyJump);
        Test("An early slide swipe still counts", EarlySlide);
        Test("Late jump off an edge works for 0.1 s and no longer", LateJump);
        Test("Turn swipe: early, on time and late all count; none = fall", Turns);
        Test("Head-on hit ends the run", HeadOn);
        Test("Side clip is a stumble, second within 8 s is caught", SideClip);
        Test("A second stumble after 8 s is forgiven", StumbleExpires);
        Test("Edited replays are refused or score differently", EditedReplays);
        Test("Broken settings files are refused with a clear message", BadSettings);
    }

    /// <summary>Each part plays its own share of the courses, so parts can run side by side.</summary>
    private static void SlowTests()
    {
        Test("Course: clear warning time, always a passable lane, never crosses itself", CourseIsFair);
        Test("Simulated player gets 20,000 m on 300 courses with no stumbles", SafeRoute);
        Test("A slower, human-like player also survives 20,000 m", HumanLike);
        Test("Replays give the same score, step for step", Replays);
    }

    private static bool Mine(ulong seed) { return (int)(seed % (ulong)_parts) == _part; }

    // ------------------------------------------------------------- helpers

    private static void Test(string name, Action body)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try { body(); Console.WriteLine("  ok    " + name + " (" + clock.ElapsedMilliseconds + " ms)"); }
        catch (Exception e)
        {
            _failed++;
            Console.WriteLine("  FAIL  " + name + "\n        " + e.Message);
        }
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new Exception(message);
    }

    /// <summary>Steps until a condition holds, steering with the simulated player.</summary>
    private static void PlayUntil(Run run, Pilot pilot, Func<bool> done)
    {
        for (int i = 0; i < 400000 && !done(); i++)
        {
            Check(run.End == RunEnd.None, "simulated player died early: " + run.End + " at " + run.Metres + " m, seed " + run.Seed);
            pilot.Think();
            run.Step();
        }
        Check(done(), "condition was never reached");
    }

    /// <summary>Finds a course and plays up to just before a row that matches.</summary>
    private static Run ReachRow(Func<Row, bool> wanted, int msBefore, out Row found)
    {
        for (ulong seed = 1; seed < 5000; seed++)
        {
            var course = new Course(seed, S);
            for (int i = 0; i < 40; i++)
            {
                Row row = course[i];
                if (!wanted(row)) continue;
                var run = new Run(seed, S);
                var pilot = new Pilot(run, S, 0, 0);
                pilot.StopAtRow = i;
                PlayUntil(run, pilot, delegate
                {
                    return run.PositionMm + (long)run.SpeedMmPerSec * msBefore / 1000 >= row.StartMm;
                });
                found = run.Course[i];
                return run;
            }
        }
        throw new Exception("no course has the row this test needs");
    }

    private static void Coast(Run run, int steps)
    {
        for (int i = 0; i < steps && run.End == RunEnd.None; i++) run.Step();
    }

    // --------------------------------------------------------------- tests

    private static void SpeedCurve()
    {
        Check(S.SpeedAt(0) == 10000, "start speed");
        Check(S.SpeedAt(1000000) == 15000, "halfway speed");
        Check(S.SpeedAt(2000000) == 20000, "top speed");
        Check(S.SpeedAt(90000000) == 20000, "speed must stay steady");
        for (long mm = 0; mm < 2100000; mm += 500) Check(S.SpeedAt(mm + 500) >= S.SpeedAt(mm), "speed dropped");
    }

    private static void MoveTimes()
    {
        var run = new Run(1, S);
        run.Input(Swipe.Right);
        int steps = 0;
        while (run.SideMm < 2500) { run.Step(); steps++; }
        Check(steps == 9, "lane change took " + steps + " steps, not 9");

        run.Input(Swipe.Up);
        steps = 0;
        int peak = 0;
        do { run.Step(); steps++; peak = Math.Max(peak, run.HeightMm); } while (run.InAir);
        Check(steps == 39, "jump took " + steps + " steps, not 39");
        Check(peak > 1950, "jump too low: " + peak);

        run.Input(Swipe.Down);
        steps = 0;
        do { run.Step(); steps++; } while (run.Sliding);
        Check(steps == 36, "slide took " + steps + " steps, not 36");
    }

    private static bool SwipeWhileInAir(Swipe swipe, int stepsBeforeLanding)
    {
        var run = new Run(1, S);
        run.Input(Swipe.Up);
        Coast(run, S.JumpSteps - stepsBeforeLanding);
        Check(run.InAir, "test set-up: should be in the air");
        run.Input(swipe);
        for (int i = 0; i < stepsBeforeLanding + 3; i++)
        {
            run.Step();
            if ((run.Events & (swipe == Swipe.Up ? StepEvents.Jumped : StepEvents.Slid)) != 0) return true;
        }
        return false;
    }

    private static void EarlyJump()
    {
        for (int early = 1; early <= 9; early++) Check(SwipeWhileInAir(Swipe.Up, early), "lost a swipe " + early + " steps early");
        Check(!SwipeWhileInAir(Swipe.Up, 12), "a swipe 0.2 s early should be forgotten");
    }

    private static void EarlySlide()
    {
        for (int early = 1; early <= 9; early++) Check(SwipeWhileInAir(Swipe.Down, early), "lost a swipe " + early + " steps early");
    }

    private static void LateJump()
    {
        for (int late = 0; late <= 7; late++)
        {
            Row gap;
            Run run = ReachRow(delegate(Row r) { return r.Kind == RowKind.Gap; }, 100, out gap);
            while (run.PositionMm < gap.StartMm) run.Step();
            Check(run.StepsPastEdge == 1, "should have just left the edge");
            Coast(run, late);
            run.Input(Swipe.Up);
            Coast(run, S.JumpSteps + 1);
            // Leaving the edge is step 1, so swipes on steps 2-7 are within 6 steps (0.1 s).
            bool shouldLive = late <= 5;
            Check((run.End == RunEnd.None) == shouldLive, "jump " + (late + 1) + " steps after the edge: " + run.End);
        }
    }

    private static void Turns()
    {
        Func<Row, bool> corner = delegate(Row r) { return r.Kind == RowKind.Corner; };
        int[] msBefore = { 590, 500, 440, 200, 0 };
        foreach (int ms in msBefore)
        {
            Row row;
            Run run = ReachRow(corner, ms, out row);
            run.Input(row.TurnDirection < 0 ? Swipe.Left : Swipe.Right);
            while (run.End == RunEnd.None && run.PositionMm < row.EndMm) run.Step();
            Check(run.End == RunEnd.None, "turn swipe " + ms + " ms early was lost");
        }
        {
            Row row;
            Run run = ReachRow(corner, 0, out row);
            while (run.PositionMm < row.StartMm + 4500) run.Step();
            run.Input(row.TurnDirection < 0 ? Swipe.Left : Swipe.Right);
            while (run.End == RunEnd.None && run.PositionMm < row.EndMm) run.Step();
            Check(run.End == RunEnd.None, "late turn swipe was lost");
        }
        {
            Row row;
            Run run = ReachRow(corner, 300, out row);
            run.Input(row.TurnDirection < 0 ? Swipe.Right : Swipe.Left);
            Coast(run, 120);
            Check(run.End == RunEnd.MissedTurn, "wrong way should miss the turn, got " + run.End);
        }
    }

    private static void HeadOn()
    {
        Row row;
        Run run = ReachRow(delegate(Row r) { return r.Kind == RowKind.Obstacles && r.Hazards[1] == Hazard.Block; }, 700, out row);
        while (run.TargetLane != 0) { run.Input(run.TargetLane < 0 ? Swipe.Right : Swipe.Left); run.Step(); }
        Coast(run, 90);
        Check(run.End == RunEnd.Crashed, "expected a crash, got " + run.End);
    }

    /// <summary>Runs beside a long block, then swipes into it.</summary>
    private static Run ClipOnce()
    {
        Row row;
        Run run = ReachRow(delegate(Row r)
        {
            return r.Kind == RowKind.Obstacles && r.Hazards[0] == Hazard.None && r.Hazards[1] == Hazard.Block && r.LengthsMm[1] > 5000;
        }, 700, out row);
        while (run.TargetLane != -1) { run.Input(Swipe.Left); run.Step(); }
        while (run.PositionMm < row.StartMm + 200) run.Step();
        run.Input(Swipe.Right);
        int guard = 0;
        while ((run.Events & StepEvents.Stumbled) == 0 && guard++ < 12) run.Step();
        Check((run.Events & StepEvents.Stumbled) != 0, "no stumble");
        Check(run.End == RunEnd.None, "first clip must not end the run: " + run.End);
        Check(run.TargetLane == -1, "should bounce back to the lane it came from");
        return run;
    }

    private static void SideClip()
    {
        Run run = ClipOnce();
        Coast(run, 9);
        Check(run.End == RunEnd.None, "bouncing back must not hurt");
        run.Input(Swipe.Right);
        Coast(run, 9);
        Check(run.End == RunEnd.CaughtByCloud, "second clip should be caught, got " + run.End);
    }

    private static void StumbleExpires()
    {
        Run run = ClipOnce();
        int start = run.StepNumber;
        Check(run.StumbleStepsLeft == 480, "danger time should be 480 steps, is " + run.StumbleStepsLeft);
        var pilot = new Pilot(run, S, 0, 0);
        PlayUntil(run, pilot, delegate { return run.StumbleStepsLeft == 0; });
        Check(run.StepNumber - start == 480, "danger lasted " + (run.StepNumber - start) + " steps");
    }

    private static void CourseIsFair()
    {
        for (ulong seed = 0; seed < 300; seed++)
        {
            if (!Mine(seed)) continue;
            var course = new Course(seed, S);
            int heading = 0;
            long previousEnd = 0;
            bool afterCorner = false;
            for (int i = 0; previousEnd < 20000000; i++)
            {
                Row row = course[i];
                string where = " (seed " + seed + ", " + row.StartMm / 1000 + " m)";
                long clear = row.StartMm - previousEnd;
                Check(clear > 0, "rows overlap" + where);

                long ms = clear * 1000 / S.SpeedAt(row.StartMm);
                if (afterCorner || i == 0) Check(ms >= 1500, "only " + ms + " ms to see an obstacle after a corner" + where);
                Check(ms >= 900, "only " + ms + " ms between obstacles" + where);

                if (row.Kind == RowKind.Corner)
                {
                    heading += row.TurnDirection;
                    Check(heading >= -1 && heading <= 1, "course doubles back" + where);
                }
                if (row.Kind == RowKind.Obstacles)
                {
                    bool passable = false;
                    bool any = false;
                    foreach (Hazard h in row.Hazards)
                    {
                        if (h != Hazard.Block) passable = true;
                        if (h != Hazard.None) any = true;
                    }
                    Check(passable, "all lanes blocked" + where);
                    Check(any, "empty row" + where);
                }
                afterCorner = row.Kind == RowKind.Corner;
                previousEnd = row.EndMm;
            }
        }
    }

    private static void SafeRoute()
    {
        for (ulong seed = 0; seed < 300; seed++)
        {
            if (!Mine(seed)) continue;
            var run = new Run(seed * 7919 + 1, S);
            bool stumbled = false;
            PlayUntil(run, new Pilot(run, S, 0, 0), delegate
            {
                stumbled |= (run.Events & StepEvents.Stumbled) != 0;
                return run.Metres >= 20000;
            });
            Check(!stumbled, "stumbled on seed " + run.Seed);
        }
    }

    private static void HumanLike()
    {
        // Sees each row about half a second out and is up to 0.08 s off on every swipe.
        for (ulong seed = 0; seed < 100; seed++)
        {
            if (!Mine(seed)) continue;
            var run = new Run(seed + 100000, S);
            PlayUntil(run, new Pilot(run, S, 5, seed), delegate { return run.Metres >= 20000; });
        }
    }

    private static Run RandomRun(ulong seed)
    {
        var dice = new Dice(seed ^ 0xABCDEF);
        var run = new Run(seed, S);
        var pilot = new Pilot(run, S, 3, seed);
        int mistakeEvery = dice.Range(60, 1500);
        // Some players forget corners, some swipe into walls, so every kind of ending happens.
        if (dice.Range(1, 3) == 1) pilot.ForgetCornerPercent = 25;
        bool clumsy = dice.Range(1, 5) == 1;
        while (run.End == RunEnd.None && run.StepNumber < 100000)
        {
            pilot.Think();
            if (dice.Range(1, mistakeEvery) == 1) run.Input((Swipe)dice.Range(0, 3));
            Row row = run.Course[run.NextRowIndex];
            if (clumsy && row.Kind == RowKind.Obstacles && run.PositionMm > row.StartMm && dice.Range(1, 8) == 1)
                run.Input((Swipe)dice.Range(0, 1));
            run.Step();
        }
        return run;
    }

    private static void Replays()
    {
        var endings = new int[5];
        for (ulong seed = 1; seed <= 1000; seed++)
        {
            if (!Mine(seed)) continue;
            Run original = RandomRun(seed);
            if (original.End == RunEnd.None) continue;
            endings[(int)original.End]++;
            string text = Replay.From(original, S).ToText();
            Run again = Replay.FromText(text).Play(new Settings(SettingsText));
            Check(again.Score == original.Score && again.StateHash() == original.StateHash() && again.End == original.End,
                "seed " + seed + " replayed differently");
        }
        for (int i = 1; i < 5; i++)
            Check(endings[i] > 0, "ending never occurred: " + (RunEnd)i + " (counts " + string.Join(",", endings) + ")");
    }

    private static void EditedReplays()
    {
        Run original = null;
        for (ulong seed = 1; original == null || original.Score < 400; seed++) original = RandomRun(seed);
        string text = Replay.From(original, S).ToText();

        int refused = 0, changed = 0;
        var dice = new Dice(5);
        for (int i = 0; i < 300; i++)
        {
            Replay r = Replay.FromText(text);
            int pick = dice.Range(0, r.Swipes.Count - 1);
            switch (i % 4)
            {
                case 0: r.LastStep += dice.Range(1, 5000); break;
                case 1: r.Swipes.RemoveAt(pick); break;
                case 2: r.Seed++; break;
                case 3: r.SettingsFingerprint++; break;
            }
            try { if (r.Play(S).StateHash() != original.StateHash()) changed++; }
            catch (FormatException) { refused++; }
            // Anything left over is a harmless edit: the server still works out the score itself.
        }
        Check(refused >= 220, "only " + refused + " of 300 edits refused (" + changed + " changed)");

        string[] junk = { "", "hello", "R1|x|y|z|", "R1|1|1|10|5Q", text + ",9X", "R2" + text.Substring(2) };
        foreach (string j in junk)
        {
            bool threw = false;
            try { Replay.FromText(j).Play(S); } catch (FormatException) { threw = true; }
            Check(threw, "accepted junk: " + j.Substring(0, Math.Min(20, j.Length)));
        }
    }

    private static void BadSettings()
    {
        string[] bad = {
            SettingsText.Replace("SlideMs = 600", ""),
            SettingsText.Replace("SlideMs = 600", "SlideMs = fast"),
            SettingsText.Replace("SlideMs = 600", "SlideMs = 600\nSlideMs = 700"),
            SettingsText + "\nTypo = 5",
            SettingsText.Replace("ObstacleHalfWidthMm = 1000", "ObstacleHalfWidthMm = 2400")
        };
        for (int i = 0; i < bad.Length; i++)
        {
            Check(bad[i] != SettingsText, "test set-up: edit " + i + " did nothing");
            bool threw = false;
            try { new Settings(bad[i]); } catch (FormatException) { threw = true; }
            Check(threw, "accepted bad settings " + i);
        }
        Check(new Settings(SettingsText.Replace("GameName = ", "GameName = New ")).Fingerprint == S.Fingerprint,
            "renaming the game must not change scores");
        Check(new Settings(SettingsText.Replace("SlideMs = 600", "SlideMs = 650")).Fingerprint != S.Fingerprint,
            "changing a rule must change the fingerprint");
    }

    /// <summary>One number summing up 500 runs (all parts XORed). Must match on every kind of device.</summary>
    private static ulong CrossCheck()
    {
        ulong h = 0;
        for (ulong seed = 1; seed <= 500; seed++)
            if (Mine(seed)) unchecked { h ^= (RandomRun(seed).StateHash() + seed) * 1099511628211UL; }
        return h;
    }
}
