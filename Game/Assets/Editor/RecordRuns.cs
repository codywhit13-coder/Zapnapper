using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Runner.Rules;

/// <summary>
/// Saves finished runs made by the real rules, so the server's tests can prove that its copy of the rules agrees.
/// Unity -batchmode -quit -projectPath Game -executeMethod RecordRuns.Record -runs 400 -out file
/// One run a line: the replay, how it ended, the score, the metres, and the fingerprint of the final state.
/// </summary>
public static class RecordRuns
{
    public static void Record()
    {
        string[] args = Environment.GetCommandLineArgs();
        int count = int.Parse(args[Array.IndexOf(args, "-runs") + 1]);
        string file = args[Array.IndexOf(args, "-out") + 1];
        var settings = new Settings(File.ReadAllText("Assets/Resources/Settings.txt"));
        var lines = new string[count];
        Parallel.For(0, count, i => lines[i] = Line(settings, (ulong)i));
        File.WriteAllText(file, string.Join("\n", lines) + "\n");
        UnityEngine.Debug.Log("Recorded " + count + " runs, settings " + settings.Fingerprint.ToString("x16"));
    }

    private static string Line(Settings settings, ulong number)
    {
        var dice = new Dice(number * 7907UL + 11UL);
        var run = new Run(dice.Next(), settings);
        // From careful to hopeless, some daring, some who swipe about at random, for up to twenty minutes.
        var pilot = new Pilot(run, settings, dice.Range(0, 9), dice.Next());
        pilot.Bold = dice.Range(0, 1) == 1;
        pilot.ForgetCornerPercent = dice.Range(0, 3) == 0 ? dice.Range(0, 8) : 0;
        int fidget = dice.Range(0, 2) == 0 ? dice.Range(1, 40) : 0;     // random swipes in a thousand steps
        int stopAfter = dice.Range(1, 20) * 60 * Settings.StepsPerSecond;
        while (run.End == RunEnd.None)
        {
            if (run.StepNumber < stopAfter) pilot.Think();
            if (fidget > 0 && dice.Range(1, 1000) <= fidget) run.Input((Swipe)dice.Range(0, 3));
            run.Step();
        }
        var text = new StringBuilder(Replay.From(run, settings).ToText());
        text.Append('\t').Append((int)run.End).Append('\t').Append(run.Score).Append('\t').Append(run.Metres);
        return text.Append('\t').Append(run.StateHash().ToString("x16")).ToString();
    }
}
