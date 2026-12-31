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
        Test("A jump cannot be steered; a swipe just before landing counts on landing; a glide still steers", NoSteeringInJumps);
        Test("Late jump off an edge works for 0.1 s and no longer", LateJump);
        Test("Turn swipe: early, on time and late all count; none = fall", Turns);
        Test("Head-on hit ends the run", HeadOn);
        Test("Side clip is a stumble, second within 8 s is caught", SideClip);
        Test("A second stumble after 8 s is forgiven", StumbleExpires);
        Test("Sparks add 2, storm sparks 6, a big one 40, near misses 8, perfect turns 10, up to 200", ChargeAmounts);
        Test("A stumble spills what is above a full bolt, and nothing else", Spills);
        Test("The cloud attacks at the peak of every wave: time to see it, always a way through, 30 charge for no stumble", Attacks);
        Test("Every wave is a new place, and each place has its own danger", Places);
        Test("Every wave builds up and ends in a real rest", Waves);
        Test("A last-moment dodge is a near miss, an early one is not", NearMisses);
        Test("Wiggling beside an obstacle or sliding twice earns nothing", NoFarming);
        Test("Turns just after a landing pay once and never while in the air", TurnsAfterLanding);
        Test("A full bolt turns the next jump into a 4-second glide, then it is empty", GlideBasics);
        Test("Rings pay 25 m, twice or three times that for a bolt held longer, and never change your speed", RingScores);
        Test("The course gets harder, then stays steady", GetsHarder);
        Test("Edited replays are refused or score differently", EditedReplays);
        Test("Weeks change on Monday 00:00 UTC and each has its own fixed course", Weeks);
        Test("The lesson: waits for each swipe, cannot be lost, and ends in a glide with a safe landing", Lessons);
        Test("Broken settings files are refused with a clear message", BadSettings);
    }

    /// <summary>Each part plays its own share of the courses, so parts can run side by side.</summary>
    private static void SlowTests()
    {
        Test("Course: clear warning time, always a passable lane, never crosses itself", CourseIsFair);
        Test("Every glide lands safely, wherever it starts, even with no swipes after", SafeLandings);
        Test("Simulated player gets 20,000 m on 300 courses with no stumbles", SafeRoute);
        Test("Every weekly course for ten years: 20,000 m with no stumbles", WeeklyRoutes);
        Test("Storm sparks can always be taken: a bold player gets 20,000 m with no stumbles", BoldRoute);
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
        Check(S.SpeedAt(0) == 12500, "start speed");
        Check(S.SpeedAt(750000) == 17750, "halfway speed");
        Check(S.SpeedAt(1500000) == 23000, "top speed");
        Check(S.SpeedAt(90000000) == 23000, "speed must stay steady");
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

    private static void NoSteeringInJumps()
    {
        for (int left = 1; left < S.JumpSteps; left++)
        {
            var run = new Run(1, S);
            run.Input(Swipe.Up);
            Coast(run, S.JumpSteps - left);
            run.Input(Swipe.Right);
            while (run.InAir)
            {
                run.Step();
                Check(run.SideMm == 0, "moved sideways in the air, " + left + " steps before landing");
            }
            Coast(run, 12);
            Check(run.TargetLane == (left <= S.EarlySwipeSteps ? 1 : 0), "swipe " + left + " steps before landing: lane " + run.TargetLane);
        }

        // A lane change begun on the ground finishes, but goes no further.
        var hop = new Run(1, S);
        hop.Input(Swipe.Left);
        hop.Step();
        hop.Input(Swipe.Up);
        hop.Step();
        hop.Input(Swipe.Right);
        Coast(hop, 15);
        Check(hop.InAir && hop.SideMm == -S.LaneWidthMm, "a lane change begun on the ground did not finish: " + hop.SideMm);

        Settings quick = QuickCharge();
        var glide = new Run(3, quick);
        PlayUntil(glide, new Pilot(glide, quick, 0, 0), delegate { return glide.Gliding; });
        int lane = glide.TargetLane;
        glide.Input(lane == 1 ? Swipe.Left : Swipe.Right);
        glide.Step();
        Check(glide.TargetLane != lane, "a glide must still steer");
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

    /// <summary>The real settings, but the bolt fills after a few sparks.</summary>
    private static Settings QuickCharge()
    {
        return new Settings(SettingsText.Replace("SparkCharge = 2", "SparkCharge = 50"));
    }

    private static void ChargeAmounts()
    {
        int sparks = 0, near = 0, turns = 0, full = 0, storm = 0, big = 0;
        for (ulong seed = 1; seed <= 40; seed++)
        {
            var run = new Run(seed, S);
            var pilot = new Pilot(run, S, 3, seed);
            pilot.Bold = seed % 2 == 0;
            while (run.Metres < 1500 && run.End == RunEnd.None)
            {
                pilot.Think();
                int before = run.Charge;
                run.Step();
                StepEvents e = run.Events;
                if ((e & StepEvents.GlideStarted) != 0) { Check(before >= 100 && run.Charge == 0, "glide used " + before); continue; }
                int gain = 0;
                if ((e & StepEvents.StormSparkTaken) != 0) { gain += 6; storm++; }
                else if ((e & StepEvents.BigSparkTaken) != 0) { gain += 40; big++; }
                else if ((e & StepEvents.SparkTaken) != 0) { gain += 2; sparks++; }
                if ((e & StepEvents.NearMiss) != 0) { gain += 8; near++; }
                if ((e & StepEvents.PerfectTurn) != 0) { gain += 10; turns++; }
                if ((e & StepEvents.AttackSurvived) != 0) gain += 30;
                int expected = Math.Min(200, before + gain);
                if ((e & StepEvents.ChargeSpilled) != 0) expected = 100;
                Check(run.Charge == expected, "charge went from " + before + " to " + run.Charge + ", expected +" + gain);
                Check(((e & StepEvents.BoltFull) != 0) == (before < 100 && run.Charge >= 100), "wrong bolt-full event");
                if ((e & StepEvents.ChargeSpilled) == 0)
                    Check(((e & StepEvents.RingsRaised) != 0) == (before < 150 && run.Charge >= 150 || before < 200 && run.Charge >= 200), "wrong rings-raised event");
                if (run.Charge >= 100) full++;
            }
        }
        Check(sparks > 500 && near > 5 && turns > 0 && full > 0 && storm > 20 && big > 5, "too few to test: " + storm + " storm, " + big + " big, " + sparks + " sparks, " + near + " near misses, " + turns + " perfect turns");

        foreach (int ms in new[] { 400, 60 })
        {
            Row row;
            Run run = ReachRow(delegate(Row c) { return c.Kind == RowKind.Corner; }, ms, out row);
            run.Input(row.TurnDirection < 0 ? Swipe.Left : Swipe.Right);
            run.Step();
            Check((run.Events & StepEvents.TurnAccepted) != 0, "turn not accepted");
            Check(((run.Events & StepEvents.PerfectTurn) != 0) == (ms == 60), "wrong verdict for a turn " + ms + " ms early");
        }
    }

    private static void NearMisses()
    {
        foreach (int ms in new[] { 600, 250 })
        {
            Row row;
            Run run = ReachRow(delegate(Row o)
            {
                return o.Kind == RowKind.Obstacles && o.Hazards[1] == Hazard.Block && o.Hazards[0] == Hazard.None;
            }, 1000, out row);
            while (run.TargetLane != 0) { run.Input(run.TargetLane < 0 ? Swipe.Right : Swipe.Left); run.Step(); }
            while (run.PositionMm + (long)run.SpeedMmPerSec * ms / 1000 < row.StartMm) run.Step();
            run.Input(Swipe.Left);
            bool near = false;
            while (run.PositionMm < row.EndMm) { run.Step(); near |= (run.Events & StepEvents.NearMiss) != 0; }
            Check(run.End == RunEnd.None, "dodge failed: " + run.End);
            Check(near == (ms == 250), "wrong verdict for a dodge " + ms + " ms before");
        }
    }

    private static void NoFarming()
    {
        Row row;
        Run run = ReachRow(delegate(Row o)
        {
            return o.Kind == RowKind.Obstacles && o.Hazards[0] == Hazard.None && o.Hazards[1] == Hazard.Block;
        }, 1000, out row);
        while (run.TargetLane != -1) { run.Input(Swipe.Left); run.Step(); }
        while (run.PositionMm + (long)run.SpeedMmPerSec * 300 / 1000 < row.StartMm) run.Step();
        run.Input(Swipe.Right);
        Coast(run, 5);
        run.Input(Swipe.Left);
        while (run.PositionMm < row.EndMm)
        {
            run.Step();
            Check((run.Events & (StepEvents.NearMiss | StepEvents.Stumbled)) == 0 && run.End == RunEnd.None, "wiggle: " + run.Events + " " + run.End);
        }

        foreach (bool twice in new[] { true, false })
        {
            run = ReachRow(delegate(Row o) { return o.Kind == RowKind.Obstacles && o.Hazards[1] == Hazard.High; }, 1000, out row);
            while (run.TargetLane != 0) { run.Input(run.TargetLane < 0 ? Swipe.Right : Swipe.Left); run.Step(); }
            while (run.PositionMm + (long)run.SpeedMmPerSec * 400 / 1000 < row.StartMm) run.Step();
            if (twice) run.Input(Swipe.Down);
            while (run.PositionMm + (long)run.SpeedMmPerSec * 120 / 1000 < row.StartMm) run.Step();
            run.Input(Swipe.Down);
            bool near = false;
            while (run.PositionMm < row.EndMm) { run.Step(); near |= (run.Events & StepEvents.NearMiss) != 0; }
            Check(run.End == RunEnd.None && near == !twice, (twice ? "double" : "late single") + " slide: near miss " + near + ", " + run.End);
        }
    }

    private static void TurnsAfterLanding()
    {
        Settings quick = QuickCharge();
        int after = 0, inAir = 0;
        for (ulong seed = 1; seed <= 400; seed++)
        {
            var run = new Run(seed, quick);
            var pilot = new Pilot(run, quick, 0, 0);
            while (run.Metres < 4000 && run.End == RunEnd.None)
            {
                Row row = run.Course[run.NextRowIndex];
                Glide g = run.Glide;
                bool safeCorner = g != null && row.Kind == RowKind.Corner && row.StartMm >= g.LandMm && row.StartMm < g.SafeUntilMm;
                if (!safeCorner) { pilot.Think(); run.Step(); continue; }

                Swipe turn = row.TurnDirection < 0 ? Swipe.Left : Swipe.Right;
                if (run.Gliding && row.StartMm - run.PositionMm > run.SpeedMmPerSec / 10) { run.Step(); continue; }
                if (run.Gliding)
                {
                    // Swiped for the corner in the last moments of the glide: it turns, but pays nothing.
                    run.Input(turn);
                    run.Step();
                    Check((run.Events & StepEvents.TurnAccepted) != 0 && (run.Events & StepEvents.PerfectTurn) == 0 && run.Charge == 0,
                        "turn from the air: " + run.Events + ", charge " + run.Charge);
                    inAir++;
                }
                else
                {
                    if (run.TurnReady) { run.Step(); continue; }
                    while (run.PositionMm < row.StartMm + 300) run.Step();
                    int lane = run.TargetLane, paid = 0;
                    for (int i = 0; i < 3; i++)
                    {
                        run.Input(turn);
                        run.Step();
                        if ((run.Events & StepEvents.PerfectTurn) != 0) paid++;
                    }
                    Check(paid == 1, "a perfect turn just after the edge paid " + paid + " times, seed " + seed);
                    Check(run.TargetLane == lane, "swiping for a finished corner moved a lane");
                    after++;
                }
                while (run.PositionMm < row.EndMm) run.Step();
            }
        }
        Check(after > 20 && inAir > 2, "too few to test: " + after + " after landing, " + inAir + " in the air");
    }

    private static void GlideBasics()
    {
        Settings quick = QuickCharge();
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var run = new Run(seed, quick);
            PlayUntil(run, new Pilot(run, quick, 0, 0), delegate { return run.Gliding; });
            Check(run.Charge == 0, "the bolt should empty into the glide");
            int steps = 0, peak = 0, last = run.HeightMm;
            var pilot = new Pilot(run, quick, 0, 0);
            Glide glide = run.Glide;
            while (run.Gliding)
            {
                pilot.Think();
                run.Step();
                steps++;
                peak = Math.Max(peak, run.HeightMm);
                Check(Math.Abs(run.HeightMm - last) < 420, "height jumped from " + last + " to " + run.HeightMm);
                last = run.HeightMm;
            }
            Check(steps == 239 || steps == 240, "glide took " + steps + " steps, not 240");
            Check(peak == 7000, "glide peaked at " + peak);
            Check(run.PositionMm == glide.LandMm, "landed at " + run.PositionMm + ", planned " + glide.LandMm);
            // A spark lying exactly where the glide touches down is picked up in the same step.
            int touched = (run.Events & StepEvents.SparkTaken) != 0 ? quick.SparkCharge : 0;
            Check((run.Events & StepEvents.GlideEnded) != 0, "the glide should end as it lands");
            Check(run.Charge == touched, "should land with an empty bolt, not " + run.Charge + " (events " + run.Events + ")");
        }
    }

    private static void RingScores()
    {
        Settings quick = QuickCharge();
        var run = new Run(3, quick);
        int rings = 0, glides = 0, bonus = 0, charge = 0;
        var worths = new int[4];
        PlayUntil(run, new Pilot(run, quick, 0, 0), delegate
        {
            if ((run.Events & StepEvents.GlideStarted) != 0)
            {
                int worth = charge >= 200 ? 3 : charge >= 150 ? 2 : 1;
                Check(run.Glide.RingWorth == worth, "a bolt of " + charge + " made rings worth x" + run.Glide.RingWorth);
                worths[worth]++;
            }
            charge = run.Charge;
            if ((run.Events & StepEvents.RingTaken) != 0) { rings++; bonus += 25 * run.Glide.RingWorth; }
            if ((run.Events & StepEvents.GlideEnded) != 0) glides++;
            Check(run.Score == run.Metres + bonus, "score " + run.Score + " with " + rings + " rings at " + run.Metres + " m");
            Check(run.SpeedMmPerSec == quick.SpeedAt(run.PositionMm), "bonus changed the speed");
            return run.Metres >= 12000;
        });
        Check(worths[1] > 0 && worths[2] > 0 && worths[3] > 0, "not every ring worth came up: " + string.Join(",", worths));
        Check(glides > 5 && rings >= glides * 5, "only " + rings + " rings in " + glides + " glides");
    }

    private static void GetsHarder()
    {
        int[] blocked = new int[3], rows = new int[3];
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var course = new Course(seed, S);
            for (int i = 0; course[i].StartMm < 9000000; i++)
            {
                if (course[i].Kind != RowKind.Obstacles) continue;
                long m = course[i].StartMm / 1000;
                int zone = m < 500 ? 0 : m >= 2400 && m < 5600 ? 1 : m >= 5600 && m < 8800 ? 2 : -1;     // whole waves
                if (zone < 0) continue;
                rows[zone]++;
                foreach (Hazard h in course[i].Hazards) if (h != Hazard.None) blocked[zone]++;
            }
        }
        double early = blocked[0] / (double)rows[0], late = blocked[1] / (double)rows[1], later = blocked[2] / (double)rows[2];
        Check(late > early + 0.5, "obstacles per row only went from " + early.ToString("0.00") + " to " + late.ToString("0.00"));
        Check(Math.Abs(later - late) < 0.08, "difficulty should be steady: " + late.ToString("0.00") + " then " + later.ToString("0.00"));
    }

    /// <summary>Launches at random moments, then lets go of the controls from landing to the end of the safe stretch.</summary>
    private static void SafeLandings()
    {
        Settings quick = QuickCharge();
        int landed = 0, coasted = 0, corners = 0, gaps = 0, crashedOnTheWayUp = 0;
        for (ulong seed = 1; seed <= 3000; seed++)
        {
            if (!Mine(seed)) continue;
            var dice = new Dice(seed);
            var run = new Run(seed, quick);
            var pilot = new Pilot(run, quick, 0, 0);
            while (run.Metres < 9000 && run.End == RunEnd.None)
            {
                if (run.BoltIsFull && !run.InAir && dice.Range(1, 25) == 1) run.Input(Swipe.Up);
                else pilot.Think();
                run.Step();
                if (!run.Gliding) continue;

                Glide g = run.Glide;
                while (run.Gliding && run.End == RunEnd.None)
                {
                    // Steer at random, so landings happen in every lane and halfway between lanes.
                    if (dice.Range(1, 20) == 1) run.Input((Swipe)dice.Range(0, 1));
                    run.Step();
                    if (run.GlideTick > 12)
                        Check(run.End == RunEnd.None && (run.Events & StepEvents.Stumbled) == 0,
                            "hurt in mid-air at step " + run.GlideTick + ", seed " + seed + ", " + run.Metres + " m: " + run.End);
                }
                // Jumping right in front of an obstacle is the player's own mistake.
                if (run.End != RunEnd.None) { crashedOnTheWayUp++; break; }
                landed++;
                int land = run.StepNumber;
                pilot = new Pilot(run, quick, 0, 0);
                if (dice.Range(1, 4) > 1)
                {
                    // Taking over at the moment of landing must always be soon enough.
                    PlayUntil(run, pilot, delegate
                    {
                        Check((run.Events & StepEvents.Stumbled) == 0, "stumbled just after landing, seed " + seed + ", " + run.Metres + " m");
                        return run.PositionMm > g.SafeUntilMm + 20000 || run.Gliding;
                    });
                    continue;
                }
                // Stop one step short, because the next obstacle may start right where the safe stretch ends.
                while (run.PositionMm + run.SpeedMmPerSec / 60 + 1 < g.SafeUntilMm)
                {
                    Row row = run.Course[run.NextRowIndex];
                    if (row.Kind == RowKind.Corner && run.PositionMm >= row.StartMm) corners++;
                    if (row.Kind == RowKind.Gap && run.PositionMm >= row.StartMm) gaps++;
                    run.Step();
                    Check(run.End == RunEnd.None && (run.Events & StepEvents.Stumbled) == 0,
                        "hurt after landing, seed " + seed + ", " + run.PositionMm + " mm, safe until " + g.SafeUntilMm + ": " + run.End);
                }
                Check(run.StepNumber - land >= 90, "only " + (run.StepNumber - land) + " safe steps after landing");
                coasted++;
                break;
            }
        }
        Check(landed > 1000 && coasted > 300 && corners > 0 && gaps > 0, landed + " landings, " + coasted + " coasted, " + corners + " corner steps, " + gaps + " gap steps");
        Check(crashedOnTheWayUp < landed / 5, crashedOnTheWayUp + " launches crashed against " + landed + " landings");
        if (_part == 0) Console.WriteLine("        " + landed + " landings in this part, " + coasted + " of them with no swipes at all");
    }

    private static void CourseIsFair()
    {
        for (ulong seed = 0; seed < 300; seed++)
        {
            if (!Mine(seed)) continue;
            var course = new Course(seed, S);
            int heading = 0, sinceBig = 0, lines = 0, storm = 0;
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
                Check(ms >= 870, "only " + ms + " ms between obstacles" + where);

                foreach (long spark in row.SparksMm)
                    Check(spark > previousEnd && (row.StartMm - spark) * 1000 / S.SpeedAt(row.StartMm) >= (row.SparkKind == SparkKind.Storm ? 330 : 480), "spark too close to something" + where);
                if (row.SparksMm.Length > 0)
                {
                    lines++;
                    sinceBig = row.SparkKind == SparkKind.Big ? 0 : sinceBig + 1;
                    Check(sinceBig <= S.BigSparkAtLeastEvery, "too long without a big spark" + where);
                    Check(row.SparksMm.Length == (row.SparkKind == SparkKind.Big ? 1 : S.SparksInLine), "wrong number of sparks" + where);
                }
                if (row.SparksMm.Length > 0 && row.SparkKind == SparkKind.Storm)
                {
                    storm++;
                    Hazard ahead = row.Hazards[row.SparkSlot];
                    bool free = false;
                    foreach (Hazard h in row.Hazards) free |= h == Hazard.None;
                    Check(row.Kind == RowKind.Obstacles && free && (ahead == Hazard.Low || ahead == Hazard.High), "storm sparks without a danger to pass or a lane to refuse in" + where);
                }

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
            Check(storm * 100 / lines >= 6 && storm * 100 / lines <= 40, storm + " of " + lines + " lines are storm sparks, seed " + seed);
        }
    }

    private const long Jan2027 = 1798761600000L;    // Friday 1 January 2027, 00:00 UTC

    private static void Weeks()
    {
        const long day = 24L * 60 * 60 * 1000;
        long week = Weekly.WeekAt(Jan2027), monday = Jan2027 - 4 * day;
        Check(week == 2973, "1 January 2027 is in week " + week);
        Check(Weekly.StartsAt(week) == monday, "the week does not start on Monday 28 December 2026");
        for (int hour = 0; hour < 7 * 24; hour++) Check(Weekly.WeekAt(monday + hour * day / 24) == week, "the week changed after " + hour + " hours");
        Check(Weekly.WeekAt(monday - 1) == week - 1, "the week starts too early");
        Check(Weekly.WeekAt(monday + 7 * day - 1) == week && Weekly.WeekAt(monday + 7 * day) == week + 1, "the week ends at the wrong time");
        // A phone whose clock is far off must still get a course.
        Check(Weekly.WeekAt(4 * day) == 0 && Weekly.WeekAt(4 * day - 1) == -1 && Weekly.WeekAt(-3 * day) == -1 && Weekly.WeekAt(-3 * day - 1) == -2, "weeks before 1970 are wrong");

        var seen = new HashSet<ulong>();
        for (long w = -100; w < 10000; w++) Check(seen.Add(Weekly.Seed(w)), "week " + w + " repeats a course");
        // Fixed for good: phones and the server must agree for ever.
        Check(Weekly.Seed(2973) == 0x4FC22B8D5D6FF326UL, "the course of week 2973 changed: 0x" + Weekly.Seed(2973).ToString("X16"));
    }

    /// <summary>The brief: a simulated player proves each weekly course has a safe route for at least 20,000 m.</summary>
    private static void WeeklyRoutes()
    {
        long first = Weekly.WeekAt(Jan2027);
        for (int i = 0; i < 522; i++)
        {
            if (!Mine((ulong)i)) continue;
            var run = new Run(Weekly.Seed(first + i), S);
            bool stumbled = false;
            PlayUntil(run, new Pilot(run, S, 0, 0), delegate
            {
                stumbled |= (run.Events & StepEvents.Stumbled) != 0;
                return run.Metres >= 20000;
            });
            Check(!stumbled, "stumbled on the course of week " + (first + i));
        }
    }

    private static void Spills()
    {
        Settings quick = QuickCharge();
        int spilled = 0, kept = 0;
        for (ulong seed = 1; seed <= 200; seed++)
        {
            var run = new Run(seed, quick);
            int bumped = -1;
            var pilot = new Pilot(run, quick, 0, 0);
            while (run.End == RunEnd.None && run.Metres < 3000)
            {
                pilot.Think();
                Row row = run.Course[run.NextRowIndex];
                // Bump into things from the side now and then.
                int here = run.TargetLane + 1;
                if (!run.InAir && row.Kind == RowKind.Obstacles && run.PositionMm > row.StartMm + 300 && row.Index != bumped)
                    for (int side = -1; side <= 1; side += 2)
                        if (here + side >= 0 && here + side <= 2 && row.Hazards[here + side] == Hazard.Block)
                        { bumped = row.Index; run.Input(side < 0 ? Swipe.Left : Swipe.Right); break; }
                int before = run.Charge;
                run.Step();
                bool spill = (run.Events & StepEvents.ChargeSpilled) != 0;
                if ((run.Events & StepEvents.Stumbled) == 0) { Check(!spill, "spilled without a stumble"); continue; }
                Check(spill == before > 100, "stumbled with " + before + ", spilled: " + spill);
                Check(run.Charge == Math.Min(before, 100) || (run.Events & (StepEvents.SparkTaken | StepEvents.NearMiss)) != 0, "a stumble left " + run.Charge + " of " + before);
                if (spill) spilled++; else kept++;
            }
        }
        Check(spilled > 10 && kept > 10, "too few to test: " + spilled + " spilled, " + kept + " kept");
    }

    private static void Attacks()
    {
        int attacks = 0, blows = 0, gusts = 0, lows = 0;
        for (ulong seed = 1; seed <= 100; seed++)
        {
            var course = new Course(seed, S);
            int here = 0, wave = 0, open = -1;
            for (int i = 1; course[i].StartMm < 8000000; i++)
            {
                Row row = course[i];
                string where = " (seed " + seed + ", " + row.StartMm / 1000 + " m)";
                Check(!row.Attack || S.AttackAt(row.StartMm) && row.Kind == RowKind.Obstacles && row.SparksMm.Length == 0, "an attack in the wrong place" + where);
                Check(row.Attack || row.Kind != RowKind.Obstacles || !S.AttackAt(row.StartMm), "an obstacle in the middle of an attack" + where);
                Check(row.Kind != RowKind.Corner || !S.AttackAt(row.StartMm), "a corner in an attack" + where);
                if (!row.Attack) continue;
                int now = (int)(row.StartMm / 1000 / S.WaveMetres);
                if (now != wave || here == 0)
                {
                    Check(here == 0 || here >= 4, "only " + here + " blows" + where);
                    wave = now; here = 0; attacks++; open = -1;
                    Row before = course[i - 1];
                    if (before.Kind != RowKind.Corner)
                        Check((row.StartMm - before.EndMm) * 1000 / S.SpeedAt(row.StartMm) >= S.AttackWarnMs - 10, "no warning before an attack" + where);
                }
                here++; blows++;
                int blocked = 0, safe = 0;
                for (int slot = 0; slot < 3; slot++) { if (row.Hazards[slot] == Hazard.Block) blocked++; if (row.Hazards[slot] == Hazard.None) safe |= 1 << slot; }
                if (row.Danger == Danger.Gust)
                {
                    gusts++;
                    if (row.Hazards[0] == Hazard.Low) lows++;
                    Check(blocked == 0 && safe == 0 && row.Hazards[0] == row.Hazards[1] && row.Hazards[1] == row.Hazards[2], "a wall with a hole in it" + where);
                    continue;
                }
                Check(row.Danger == Danger.Strike && (blocked == 1 || blocked == 2) && safe != 0, "a strike without a way through" + where);
                // From any lane that was safe, one lane change is enough.
                if (open > 0) Check(((open | open << 1 | open >> 1) & safe) != 0, "too far to a safe lane" + where);
                open = safe;
            }
        }
        Check(attacks >= 900 && blows > attacks * 4 && gusts > blows / 4 && lows > gusts / 3 && lows < gusts * 2 / 3, attacks + " attacks, " + blows + " blows, " + gusts + " walls, " + lows + " low");

        int survived = 0, spoiled = 0;
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var run = new Run(seed, S);
            var pilot = new Pilot(run, S, seed % 2 == 0 ? 0 : 9, seed);
            bool under = false, clean = false;
            while (run.Metres < 3000 && run.End == RunEnd.None)
            {
                pilot.Think();
                int before = run.Charge;
                run.Step();
                StepEvents e = run.Events;
                if ((e & StepEvents.AttackStarted) != 0) { Check(!under && run.UnderAttack, "attacked twice"); under = clean = true; }
                if ((e & (StepEvents.Stumbled | StepEvents.GlideStarted)) != 0) clean = false;
                if (under && !run.UnderAttack)
                {
                    under = false;
                    Check(((e & StepEvents.AttackSurvived) != 0) == clean, "wrong verdict after an attack");
                    if (clean) { survived++; Check(run.Charge >= Math.Min(200, before + 30), "no reward for coming through"); } else spoiled++;
                }
                else Check((e & StepEvents.AttackSurvived) == 0, "a reward without an attack");
            }
        }
        Check(survived > 30 && spoiled > 5, survived + " attacks survived, " + spoiled + " not");
    }

    private static void Places()
    {
        Check(S.PlaceAt(0) == 0 && S.PlaceAt(799999) == 0 && S.PlaceAt(800000) == 1 && S.PlaceAt(1600000) == 2 && S.PlaceAt(2400000) == 3 && S.PlaceAt(3200000) == 0, "places change at the wrong distance");
        var own = new[] { Danger.Usual, Danger.Sail, Danger.Cargo, Danger.Strike };
        var seen = new int[Settings.Places]; var rows = new int[Settings.Places];
        for (ulong seed = 1; seed <= 100; seed++)
        {
            var course = new Course(seed, S);
            for (int i = 0; course[i].StartMm < 6400000; i++)
            {
                Row row = course[i];
                if (row.Kind != RowKind.Obstacles || row.Attack) { Check(row.Attack || row.Danger == Danger.Usual, "a gap or corner with a danger"); continue; }
                int place = S.PlaceAt(row.StartMm);
                rows[place]++;
                if (row.Danger == Danger.Usual) continue;
                Check(row.Danger == own[place], row.Danger + " in place " + place);
                seen[place]++;
                if (row.Danger != Danger.Sail) Check(row.Hazards[0] == Hazard.Block || row.Hazards[1] == Hazard.Block || row.Hazards[2] == Hazard.Block, "a danger that blocks nothing");
                else Check(row.Hazards[0] == row.Hazards[1] && row.Hazards[1] == row.Hazards[2] && row.Hazards[0] != Hazard.Block && row.Hazards[0] != Hazard.None, "a sail that cannot be passed");
            }
        }
        for (int place = 1; place < Settings.Places; place++) Check(seen[place] * 100 / rows[place] >= 15, "place " + place + " shows its danger in only " + seen[place] + " of " + rows[place] + " rows");
    }

    private static void Waves()
    {
        const int wave = 800, rest = 110;
        int[] hazards = new int[3], rows = new int[3];      // first half of the build-up, second half, rest
        for (ulong seed = 1; seed <= 60; seed++)
        {
            var course = new Course(seed, S);
            for (int i = 0; course[i].StartMm < 12000000; i++)
            {
                Row row = course[i];
                if (row.StartMm < 2400000) continue;
                int into = (int)(row.StartMm / 1000 % wave);
                bool calm = into >= wave - rest;
                Check(calm == S.RestAt(row.StartMm), "the rest is in the wrong place");
                Check(!calm || row.Kind != RowKind.Gap, "a gap in a rest");
                if (row.Kind != RowKind.Obstacles || row.Danger != Danger.Usual) continue;
                int part = calm ? 2 : into < (wave - rest) / 2 ? 0 : 1;
                rows[part]++;
                bool free = false;
                foreach (Hazard h in row.Hazards) if (h != Hazard.None) hazards[part]++; else free = true;
                Check(!calm || free, "a rest without a free lane");
            }
        }
        double begins = hazards[0] / (double)rows[0], peak = hazards[1] / (double)rows[1], calmed = hazards[2] / (double)rows[2];
        Check(peak > begins + 0.15 && calmed < begins - 0.5, "obstacles per row: " + begins.ToString("0.00") + ", " + peak.ToString("0.00") + ", rest " + calmed.ToString("0.00"));
    }

    private static void BoldRoute()
    {
        int taken = 0;
        for (ulong seed = 0; seed < 150; seed++)
        {
            if (!Mine(seed)) continue;
            var run = new Run(seed * 104729 + 5, S);
            var pilot = new Pilot(run, S, 0, 0);
            pilot.Bold = true;
            bool stumbled = false;
            PlayUntil(run, pilot, delegate
            {
                stumbled |= (run.Events & StepEvents.Stumbled) != 0;
                if ((run.Events & StepEvents.StormSparkTaken) != 0) taken++;
                return run.Metres >= 20000;
            });
            Check(!stumbled, "stumbled on seed " + run.Seed);
        }
        Check(taken > 100, "only " + taken + " storm sparks taken");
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
        int glides = 0;
        long steps = 0;
        // Sees each row about half a second out and is up to 0.08 s off on every swipe.
        for (ulong seed = 0; seed < 100; seed++)
        {
            if (!Mine(seed)) continue;
            var run = new Run(seed + 100000, S);
            PlayUntil(run, new Pilot(run, S, 5, seed), delegate { return run.Metres >= 20000; });
            glides += run.Glide == null ? 0 : run.Glide.Number + 1;
            steps += run.StepNumber;
        }
        Check(glides > 0, "nobody ever glided");
        if (_part == 0) Console.WriteLine("        a player who takes every spark glides about every " + steps / 60 / glides + " s");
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
        int withGlide = 0;
        for (ulong seed = 1; seed <= 1000; seed++)
        {
            if (!Mine(seed)) continue;
            Run original = RandomRun(seed);
            if (original.End == RunEnd.None) continue;
            endings[(int)original.End]++;
            if (original.Glide != null) withGlide++;
            string text = Replay.From(original, S).ToText();
            Run again = Replay.FromText(text).Play(new Settings(SettingsText));
            Check(again.Score == original.Score && again.StateHash() == original.StateHash() && again.End == original.End,
                "seed " + seed + " replayed differently");
        }
        Check(withGlide > 5, "only " + withGlide + " replays had a glide");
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

        string[] junk = { "", "hello", "R1|x|y|z|", "R1|1|1|10|5Q", text + ",9X", "R2" + text.Substring(2),
            "R1|11112222333344445|1|10|", "R1|1|1|99999999999|", text + ",99999999999L", text + new string(',', Replay.MaxTextLength),
            Replay.From(original, S).ToText().Replace("|" + original.Swipes[0].Step + "LRUD"[(int)original.Swipes[0].Swipe],
                "|" + original.Swipes[0].Step + "U," + original.Swipes[0].Step + "U," + original.Swipes[0].Step + "U," + original.Swipes[0].Step + "U,"
                + original.Swipes[0].Step + "LRUD"[(int)original.Swipes[0].Swipe]) };
        foreach (string j in junk)
        {
            bool threw = false;
            try { Replay.FromText(j).Play(S); } catch (FormatException) { threw = true; }
            Check(threw, "accepted junk: " + j.Substring(0, Math.Min(20, j.Length)));
        }
    }

    /// <summary>Pupils who swipe at once, late, only after a long wait, or first the wrong way.</summary>
    private static void Lessons()
    {
        for (int pupil = 0; pupil < 60; pupil++)
        {
            var lesson = new Lesson(S);
            var run = lesson.Begin((ulong)pupil);
            var dice = new Dice((ulong)pupil);
            int think = pupil < 20 ? 0 : dice.Range(0, 90), waited = 0, gate = 0, frames = 0;
            var pilot = new Pilot(run, S, 0, 1);
            bool perfect = false;
            while (run.Glide == null || run.Gliding || run.PositionMm < run.Glide.SafeUntilMm)
            {
                Check(++frames < 20000, "the lesson got stuck at gate " + lesson.Number);
                if (lesson.Advising(run))
                {
                    if (lesson.Number != gate) { gate = lesson.Number; waited = 0; }
                    if (waited == 0 && pupil % 2 == 1) Check(!lesson.Offer((Swipe)(((int)lesson.Next.Swipe + 1) % 4), run), "a wrong swipe was accepted");
                    if (waited++ == think) Check(lesson.Offer(lesson.Next.Swipe, run), "the right swipe was refused");
                }
                if (!lesson.MayStep(run)) continue;
                run.Step();
                if ((run.Events & StepEvents.PerfectTurn) != 0) perfect = true;
                Check(run.End == RunEnd.None && run.StumbleStepsLeft == 0, "pupil " + pupil + " came to grief at " + run.Metres + " m: " + run.End);
            }
            Check(lesson.Over && perfect, "a move was left out, or the turn was not perfect");
            // The road goes on as an ordinary course.
            while (run.Metres < 6000 && run.End == RunEnd.None) { pilot.Think(); run.Step(); }
            Check(run.End == RunEnd.None, "the road after the lesson cannot be run: " + run.End + " at " + run.Metres);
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
