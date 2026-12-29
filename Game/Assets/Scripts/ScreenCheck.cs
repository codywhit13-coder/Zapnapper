#if UNITY_STANDALONE || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Runner.Rules;
using UnityEngine;
using UnityEngine.UI;

namespace Runner.Game
{
    /// <summary>
    /// PC only, never part of the iPhone app. Started by Tests/check-screens.ps1.
    /// Plays set moments of the game, saves a picture of each, and measures
    /// whether the runner and the words stay inside the screen.
    /// </summary>
    public sealed partial class GameRoot
    {
        private const float Tick = StepTime;

        private sealed class Scene
        {
            public ulong Seed;
            public int StopAtRow = -1;                      // the simulated player gives up at this row
            public readonly List<RecordedSwipe> Extra = new List<RecordedSwipe>();   // clumsy swipes on top
        }

        private string _folder;
        private float _notchTop, _notchBottom;
        private Transform _heroShape;
        private Camera _view;
        private float _left = 1f, _right = 0f, _low = 1f, _high = 0f;
        private readonly StringBuilder _report = new StringBuilder();

        private static string Argument(string name)
        {
            string[] all = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(all, name);
            return i >= 0 && i + 1 < all.Length ? all[i + 1] : null;
        }

        partial void StartCheck()
        {
            _folder = Argument("-check");
            if (_folder == null) return;
            float.TryParse(Argument("-notch-top"), NumberStyles.Float, CultureInfo.InvariantCulture, out _notchTop);
            float.TryParse(Argument("-notch-bottom"), NumberStyles.Float, CultureInfo.InvariantCulture, out _notchBottom);
            _view = GetComponentInChildren<Camera>();
            _heroShape = transform.Find("Hero");
            Application.runInBackground = true;
            enabled = false;                                // the check moves time forward itself
            StartCoroutine(Check());
        }

        partial void AdjustSafeArea(ref Rect area)
        {
            area.yMax -= _notchTop;
            area.yMin += _notchBottom;
        }

        private IEnumerator Check()
        {
            Directory.CreateDirectory(_folder);
            for (int i = 0; i < 5; i++) yield return null;  // let the window settle
            FitHud();
            yield return Picture("01-title");

            var normal = new Scene { Seed = 7 };
            Play(normal);
            yield return Until("02-start", normal, r => r.StepNumber == 90);
            yield return Until("03-left-lane", normal, r => r.SideMm == -_settings.LaneWidthMm);
            yield return Until("04-right-lane", normal, r => r.SideMm == _settings.LaneWidthMm);
            yield return Until("05-jump", normal, r => r.HeightMm > 1900 && NextKind(r) == RowKind.Obstacles);
            yield return Until("06-slide", normal, r => r.Sliding && r.PositionMm > r.Course[r.NextRowIndex].StartMm);
            yield return Until("07-corner-ahead", normal,
                r => NextKind(r) == RowKind.Corner && r.Course[r.NextRowIndex].StartMm - r.PositionMm < r.SpeedMmPerSec);
            yield return Until("08-corner-swipe", normal, r => r.TurnReady);
            yield return Until("09-corner-middle", normal, r => r.TurnReady && r.Course[r.NextRowIndex].EndMm - r.PositionMm < 3500);
            yield return Until("10-gap-ahead", normal, r => NextKind(r) == RowKind.Gap && !r.InAir
                && r.Course[r.NextRowIndex].StartMm - r.PositionMm < 6000);
            yield return Until("11-gap-jump", normal, r => NextKind(r) == RowKind.Gap && r.HeightMm > 1800);
            yield return Until("12-top-speed", normal, r => r.Metres >= 2100 && NextKind(r) == RowKind.Obstacles
                && r.Course[r.NextRowIndex].StartMm - r.PositionMm < 12000);

            // A whole glide, on a course of its own so the moments above stay the same.
            var glide = new Scene { Seed = 11 };
            Play(glide);
            yield return Until("20-sparks", glide, r => r.Metres > 60 && SparkAhead(r, 9000));
            yield return Until("21-bolt-full", glide, r => r.BoltIsFull);
            for (int i = 0; i < 12; i++) MoveOn(glide);
            yield return Until("22-launch", glide, r => r.GlideTick == 14);
            yield return Until("23-first-ring", glide, r => r.GlideTick == _settings.FirstRingSteps - 14);
            yield return Until("24-mid-glide", glide, r => r.GlideTick == _settings.FirstRingSteps + 2 * _settings.RingSpacingSteps + 4);
            yield return Until("25-coming-down", glide, r => r.GlideTick == _settings.GlideSteps - 40);
            yield return Until("25-touchdown", glide, r => r.GlideTick == _settings.GlideSteps - 3);
            yield return Until("26-landed", glide, r => r.Glide != null && !r.Gliding && r.PositionMm > r.Glide.LandMm + 3000);

            // Glides that pass a corner, and one that lands where a gap used to be.
            yield return GlideWhere("27-glide-corner", r => r.Gliding && r.TurnReady);
            yield return GlideWhere("28-bridged-gap", r => r.Glide != null && !r.Gliding && NextKind(r) == RowKind.Gap
                && r.Course[r.NextRowIndex].Cleared && r.Course[r.NextRowIndex].StartMm - r.PositionMm < 6000);

            // How the run ends, half a second and one and a half seconds in.
            Scene stumble = FindStumble(new Scene { Seed = 3 });
            Play(stumble);
            yield return Until("13-stumble", stumble, r => r.StumbleStepsLeft > 0 && r.StumbleStepsLeft < _settings.StumbleSteps - 20);
            yield return Ending("14-caught", FindCaught(stumble));
            yield return Ending("15-crash", FindEnding(RunEnd.Crashed));
            yield return Ending("16-gap-fall", FindEnding(RunEnd.FellInGap));
            yield return Ending("17-missed-turn", FindEnding(RunEnd.MissedTurn));

            Play(normal);
            for (int i = 0; i < 300; i++) MoveOn(normal);
            OnApplicationPause(true);
            yield return Picture("19-paused");

            // The longest texts the game can show.
            _hud.Score(1234567);
            _hud.Say("1234567 m", "Two stumbles. The cloud caught you.\nThe Cloud: That looked very stationary.\nBest: 1234567 m\n\nTap to run again", true, true);
            _hud.Readout("Step 2 test build    120 fps    slowest 1000 ms    20.0 m/s");
            yield return Picture("18-longest-text");
            _hud.Say("", "", true);
            _hud.Danger(1f);
            _hud.Charge(1f);
            _hud.Pop("Bolt full! Jump to glide", 1f);
            yield return Picture("29-longest-pop");

            _report.Insert(0, string.Format(CultureInfo.InvariantCulture,
                "screen {0}x{1}; runner stayed between {2:0.00} and {3:0.00} across, {4:0.00} and {5:0.00} up (0 and 1 are the screen edges)\n",
                Screen.width, Screen.height, _left, _right, _low, _high));
            if (_left < 0f || _right > 1f || _low < 0f || _high > 1f) _report.AppendLine("PROBLEM: the runner left the screen");
            File.WriteAllText(Path.Combine(_folder, "report.txt"), _report.ToString());
            Application.Quit();
        }

        private static bool SparkAhead(Run run, int mm)
        {
            Row row = run.Course[run.NextRowIndex];
            return row.SparksMm.Length > 0 && row.SparksMm[0] > run.PositionMm && row.SparksMm[0] - run.PositionMm < mm;
        }

        private IEnumerator GlideWhere(string name, Func<Run, bool> moment)
        {
            for (ulong seed = 20; seed < 120; seed++)
            {
                var scene = new Scene { Seed = seed };
                if (!moment(Simulate(scene, 9000, moment))) continue;
                Play(scene);
                yield return Until(name, scene, moment);
                yield break;
            }
            _report.AppendLine("PROBLEM: no run found for " + name);
        }

        private RowKind NextKind(Run run) { return run.Course[run.NextRowIndex].Kind; }

        private void Play(Scene scene)
        {
            Prepare(scene.Seed);
            _pilot = new Pilot(_run, _settings, 0, 0);
            _pilot.StopAtRow = scene.StopAtRow;
            StartRunning();
        }

        private void MoveOn(Scene scene)
        {
            foreach (RecordedSwipe extra in scene.Extra)
                if (extra.Step == _run.StepNumber) _run.Input(extra.Swipe);
            Advance(Tick);
            if (_run.End != RunEnd.None) return;

            // The capsule is about 0.4 m either side of its centre and 1.9 m tall.
            Vector3 right = _view.transform.right * 0.4f;
            Track(_heroShape.position - right);
            Track(_heroShape.position + right);
            Track(_heroShape.position + Vector3.up * 1.9f);
        }

        private void Track(Vector3 world)
        {
            Vector3 p = _view.WorldToViewportPoint(world);
            _left = Mathf.Min(_left, p.x);
            _right = Mathf.Max(_right, p.x);
            _low = Mathf.Min(_low, p.y);
            _high = Mathf.Max(_high, p.y);
        }

        private IEnumerator Until(string name, Scene scene, Func<Run, bool> moment)
        {
            for (int i = 0; i < 20000 && _run.End == RunEnd.None && !moment(_run); i++) MoveOn(scene);
            if (!moment(_run)) _report.AppendLine("PROBLEM: never reached " + name);
            yield return Picture(name);
        }

        private IEnumerator Ending(string name, Scene scene)
        {
            Play(scene);
            for (int i = 0; i < 20000 && _run.End == RunEnd.None; i++) MoveOn(scene);
            for (int i = 0; i < 30; i++) Advance(Tick);
            yield return Picture(name + "-a");
            for (int i = 0; i < 60; i++) Advance(Tick);
            yield return Picture(name + "-b");
        }

        // ------------------------------------------------- finding moments

        private Run Simulate(Scene scene, int steps, Func<Run, bool> stop)
        {
            var run = new Run(scene.Seed, _settings);
            var pilot = new Pilot(run, _settings, 0, 0) { StopAtRow = scene.StopAtRow };
            for (int i = 0; i < steps && run.End == RunEnd.None && !stop(run); i++)
            {
                foreach (RecordedSwipe extra in scene.Extra)
                    if (extra.Step == run.StepNumber) run.Input(extra.Swipe);
                pilot.Think();
                run.Step();
            }
            return run;
        }

        private Scene FindEnding(RunEnd wanted)
        {
            for (ulong seed = 1; seed < 50; seed++)
                for (int row = 1; row < 12; row++)
                {
                    var scene = new Scene { Seed = seed, StopAtRow = row };
                    if (Simulate(scene, 3000, r => false).End == wanted) return scene;
                }
            throw new Exception("No run found that ends with " + wanted);
        }

        private Scene FindStumble(Scene start)
        {
            return AddSwipe(start, 180, 1500, r => r.StumbleStepsLeft > 0 && r.End == RunEnd.None);
        }

        private Scene FindCaught(Scene stumble)
        {
            int from = stumble.Extra[0].Step + 40;
            return AddSwipe(stumble, from, from + 420, r => r.End == RunEnd.CaughtByCloud);
        }

        private Scene AddSwipe(Scene scene, int from, int to, Func<Run, bool> wanted)
        {
            for (int step = from; step < to; step++)
                for (int side = 0; side < 2; side++)
                {
                    var tried = new Scene { Seed = scene.Seed };
                    tried.Extra.AddRange(scene.Extra);
                    tried.Extra.Add(new RecordedSwipe { Step = step, Swipe = (Swipe)side });
                    if (wanted(Simulate(tried, step + 40, wanted))) return tried;
                }
            throw new Exception("No clumsy swipe found");
        }

        // -------------------------------------------------------- pictures

        /// <summary>Saves the finished frame as a plain .ppm picture, which needs no extra Unity parts.</summary>
        private IEnumerator Picture(string name)
        {
            FitHud();
            Canvas.ForceUpdateCanvases();
            foreach (Text text in GetComponentsInChildren<Text>())
            {
                Rect box = text.rectTransform.rect;
                if (text.text.Length > 0 && (text.preferredWidth > box.width + 1f && !text.text.Contains(" ") || text.preferredHeight > box.height + 1f))
                    _report.AppendLine("PROBLEM: " + name + ": words need " + Mathf.CeilToInt(text.preferredWidth) + "x"
                        + Mathf.CeilToInt(text.preferredHeight) + " but have " + Mathf.FloorToInt(box.width) + "x"
                        + Mathf.FloorToInt(box.height) + ": " + text.text.Replace("\n", " / "));
            }
            yield return new WaitForEndOfFrame();

            int w = Screen.width, h = Screen.height;
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            Color32[] pixels = shot.GetPixels32();
            byte[] head = Encoding.ASCII.GetBytes("P6\n" + w + " " + h + "\n255\n");
            var file = new byte[head.Length + w * h * 3];
            head.CopyTo(file, 0);
            int at = head.Length;
            for (int y = h - 1; y >= 0; y--)
                for (int x = 0; x < w; x++)
                {
                    Color32 c = pixels[y * w + x];
                    file[at++] = c.r;
                    file[at++] = c.g;
                    file[at++] = c.b;
                }
            File.WriteAllBytes(Path.Combine(_folder, name + ".ppm"), file);
            Destroy(shot);
        }
    }
}
#endif
