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
            Choices.Forget(Array.IndexOf(Environment.GetCommandLineArgs(), "-calm") >= 0);
            float.TryParse(Argument("-notch-top"), NumberStyles.Float, CultureInfo.InvariantCulture, out _notchTop);
            float.TryParse(Argument("-notch-bottom"), NumberStyles.Float, CultureInfo.InvariantCulture, out _notchBottom);
            _view = GetComponentInChildren<Camera>();
            _heroShape = transform.Find("Hero");
            Application.runInBackground = true;
            _sounds.Silent = true;
            enabled = false;                                // the check moves time forward itself
            // Any error ends the check at once, instead of leaving the window open.
            Application.logMessageReceived += (words, trace, kind) =>
            {
                if (kind != LogType.Exception) return;
                File.WriteAllText(Path.Combine(_folder, "report.txt"), "PROBLEM: the check stopped: " + words + "\n" + _report);
                Application.Quit(1);
            };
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
            for (int i = 0; i < 90; i++) Advance(Tick);
            CheckSwipes();
            yield return Picture("01-title");
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-tune") >= 0) { Tune(); File.WriteAllText(Path.Combine(_folder, "tune.txt"), _report.ToString()); Application.Quit(); yield break; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-motion") >= 0) { Motion(); File.WriteAllText(Path.Combine(_folder, "motion.txt"), _report.ToString()); Application.Quit(); yield break; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-moves") >= 0) { yield return Moves(); yield break; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-models") >= 0) { yield return CloseUps(); yield break; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-cloud") >= 0) { yield return CloudShots(); yield break; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-places") >= 0) { yield return PlaceShots(); yield break; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-new") >= 0) { yield return GoalsAndLooks(); yield return Pausing(); yield return Learning(); File.WriteAllText(Path.Combine(_folder, "new.txt"), _report.ToString()); Application.Quit(); yield break; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-film") >= 0) { yield return Film(); yield break; }
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ranks") >= 0) { yield return Array.IndexOf(Environment.GetCommandLineArgs(), "-trouble") >= 0 ? Trouble() : Ranks(); File.WriteAllText(Path.Combine(_folder, "ranks.txt"), _report.ToString()); Application.Quit(); yield break; }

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

            // The special sparks, and a bolt held past full.
            yield return GlideWhere("36-storm-sparks", r => r.Course[r.NextRowIndex].SparkKind == SparkKind.Storm && SparkAhead(r, 11000) && !r.Gliding);
            yield return GlideWhere("37-big-spark", r => r.Course[r.NextRowIndex].SparkKind == SparkKind.Big && SparkAhead(r, 11000) && !r.Gliding);
            yield return GlideWhere("38-held-on", r => r.RingWorth >= 2 && !r.InAir);
            yield return GlideWhere("39-rest", r => _settings.RestAt(r.PositionMm) && _settings.RestAt(r.PositionMm + 60000) && !r.Gliding);

            // Glides that pass a corner, and one that lands where a gap used to be.
            yield return GlideWhere("27-glide-corner", r => r.Gliding && r.TurnReady);
            yield return GlideWhere("28-bridged-gap", r => r.Glide != null && !r.Gliding && NextKind(r) == RowKind.Gap
                && r.Course[r.NextRowIndex].Cleared && r.Course[r.NextRowIndex].StartMm - r.PositionMm < 6000);

            // How the run ends, half a second and one and a half seconds in.
            Scene caught, stumble = FindStumble(out caught);
            Play(stumble);
            yield return Until("13-stumble", stumble, r => r.StumbleStepsLeft > 0 && r.StumbleStepsLeft < _settings.StumbleSteps - 20);
            yield return Ending("14-caught", caught);
            yield return Ending("15-crash", FindEnding(RunEnd.Crashed));
            yield return Ending("16-gap-fall", FindEnding(RunEnd.FellInGap));
            yield return Ending("17-missed-turn", FindEnding(RunEnd.MissedTurn));

            NothingUnseen();

            Play(normal);
            for (int i = 0; i < 300; i++) MoveOn(normal);
            OnApplicationPause(true);
            yield return Picture("19-paused");

            // The longest texts the game can show.
            _hud.Score(1234567);
            _hud.ShowEnd(1234567, "Two stumbles. The cloud caught you.", "The Cloud", "That looked very stationary.", false, "Best this week: 1234567 m", false, "Weekly course", 1500000);
            _hud.Readout("Storm test build    120 fps    slowest 1000 ms    20.0 m/s");
            yield return Picture("18-longest-text");
            _hud.OpenSettings();
            yield return Picture("30-settings");
            _hud.ShowTitle("ZAPNAPPER");
            _hud.Week(1234567, "59 minutes");
            yield return Picture("31-title-longest");
            yield return Weeks();
            _hud.ShowRun();
            _hud.Danger(1f);
            _hud.Charge(1.75f);
            _hud.Pop("Bolt full! Jump or wait", 1f);
            _hud.RingWorth(3);
            yield return Picture("29-longest-pop");

            // Everything a run can show at once: the storm warning, a word of praise and a goal, none on top of another.
            _hud.Score(1234567);
            _hud.Warn("The cloud attacks!");
            _hud.Pop("Extra charge spilled!", 1f);
            _hud.Banner("Goal! " + Goals.Longest());
            _hud.Animate(0.5f);
            yield return Picture("55-storm-warning");
            _hud.ShowEnd(1234567, "Two stumbles. The cloud caught you.", "New in your stash", "Midnight outfit, Emerald bolt!", true, "New best this week!", true, "Weekly course", 0);
            yield return Picture("56-end-gift");

            yield return GoalsAndLooks();
            yield return Pausing();
            yield return Learning();

            yield return Flicker(0);
            yield return Flicker(1);
            yield return Flicker(2);
            yield return Speed();
            yield return Hear();
            string button = _hud.TryButtons();
            _report.AppendLine(button == null ? "buttons: settings open, switch and close; no accidental starts" : "PROBLEM: " + button);

            _report.Insert(0, string.Format(CultureInfo.InvariantCulture,
                "screen {0}x{1}; runner stayed between {2:0.00} and {3:0.00} across, {4:0.00} and {5:0.00} up (0 and 1 are the screen edges)\n",
                Screen.width, Screen.height, _left, _right, _low, _high));
            if (_left < 0f || _right > 1f || _low < 0f || _high > 1f) _report.AppendLine("PROBLEM: the runner left the screen");
            File.WriteAllText(Path.Combine(_folder, "report.txt"), _report.ToString());
            Application.Quit();
        }

        /// <summary>
        /// With -tune: how far simulated players get with other settings. Each file tune-*.txt in the folder holds
        /// lines that replace those in Settings.txt. A player's swipes are early or late by up to so many steps.
        /// </summary>
        private void Tune()
        {
            string text = Resources.Load<TextAsset>("Settings").text;
            foreach (string file in Directory.GetFiles(_folder, "tune-*.txt"))
            {
                string mine = text;
                foreach (string line in File.ReadAllLines(file))
                    if (line.Contains("=")) mine = System.Text.RegularExpressions.Regex.Replace(mine, "(?m)^" + line.Split('=')[0].Trim() + @"\s*=.*$", line.Trim());
                var settings = new Settings(mine);
                _report.Append(Path.GetFileNameWithoutExtension(file).PadRight(16));
                foreach (int sloppy in new[] { 0, 6, 9, 12 })
                {
                    var far = new List<int>(); var seconds = new List<int>();
                    int moves = 0, steps = 0;
                    for (ulong seed = 1; seed <= 40; seed++)
                    {
                        var run = new Run(seed, settings);
                        var pilot = new Pilot(run, settings, sloppy, seed);
                        while (run.End == RunEnd.None && run.StepNumber < 60 * 240) { pilot.Think(); run.Step(); }
                        far.Add(run.Metres); seconds.Add(run.StepNumber / 60);
                        moves += run.Swipes.Count; steps += run.StepNumber;
                    }
                    far.Sort(); seconds.Sort();
                    _report.Append(string.Format("  off by {0}: {1} m, {2} s, {3} swipes/min;", sloppy, far[20], seconds[20], moves * 3600L / steps));
                }
                _report.AppendLine();
            }
        }

        /// <summary>
        /// How jerky the drawn movement is: the biggest changes of speed from one frame to the next, and how far
        /// the thief is ever drawn from where the rules say. Smaller is smoother.
        /// </summary>
        private void Motion()
        {
            var scene = new Scene { Seed = 7 };
            Play(scene);
            Transform body = transform.Find("Hero/Body"), hips = transform.Find("Hero/Body/Hips"), eye = _view.transform;
            Transform[] joints = hips.GetComponentsInChildren<Transform>();
            var turns = new Quaternion[joints.Length];
            var spins = new Vector3[joints.Length];
            Vector3 side = Vector3.zero;        // x = place, y = speed
            float jolt = 0f, off = 0f, limb = 0f, limbs = 0f, look = 0f, lookSpeed = 0f, yaw = 0f;
            var limbList = new List<float>();
            for (int i = 0; i < 4200 && _run.End == RunEnd.None; i++)
            {
                MoveOn(scene);
                Row next = _run.Course[_run.NextRowIndex];
                bool bend = next.Kind == RowKind.Corner && _run.PositionMm > next.StartMm - 1500;
                float at = _runnerView.DrawnSide, speed = (at - side.x) * 60f;
                if (i > 5 && !bend) { jolt = Mathf.Max(jolt, Mathf.Abs(speed - side.y)); off = Mathf.Max(off, Mathf.Abs(at - _run.SideMm / 1000f)); }
                side = new Vector3(at, speed);
                float turned = Mathf.DeltaAngle(yaw, eye.eulerAngles.y) * 60f;
                if (i > 5) look = Mathf.Max(look, Mathf.Abs(turned - lookSpeed));
                yaw = eye.eulerAngles.y; lookSpeed = turned;
                float worst = 0f;
                for (int j = 0; j < joints.Length; j++)
                {
                    Quaternion change = joints[j].localRotation * Quaternion.Inverse(turns[j]);
                    float angle; Vector3 axis;
                    change.ToAngleAxis(out angle, out axis);
                    if (angle > 180f) angle -= 360f;
                    Vector3 spin = float.IsInfinity(axis.x) ? Vector3.zero : axis * (angle * 60f);
                    if (i > 5) worst = Mathf.Max(worst, (spin - spins[j]).magnitude);
                    turns[j] = joints[j].localRotation; spins[j] = spin;
                }
                limb = Mathf.Max(limb, worst); limbs += worst; limbList.Add(worst);
            }
            limbList.Sort();
            _report.AppendLine(string.Format(CultureInfo.InvariantCulture, "motion over {0} frames: sideways jolt {1:0.0} m/s, drawn at most {2:0.00} m from the rules; limb jolt worst {3:0}, usual {4:0}, one in a hundred {5:0} degrees/s; camera turn jolt {6:0} degrees/s",
                limbList.Count, jolt, off, limb, limbs / limbList.Count, limbList[limbList.Count * 99 / 100], look));
        }

        /// <summary>
        /// With -moves: a lane change, a jump and a slide on the empty first stretch, a picture every other step,
        /// as the player sees it (g-) and from the side (s-).
        /// </summary>
        private IEnumerator Moves()
        {
            _hud.ShowRun();
            var moves = new[] { Swipe.Right, Swipe.Up, Swipe.Down };
            for (int m = 0; m < moves.Length; m++)
            {
                var scene = new Scene { Seed = 11 };
                scene.Extra.Add(new RecordedSwipe { Step = 70, Swipe = moves[m] });
                Prepare(scene.Seed);
                StartRunning();
                for (int i = 0; i < 70; i++) MoveOn(scene);
                int each = m == 0 ? 2 : 4;
                for (int k = 0; k < 13; k++)
                {
                    string name = moves[m] + "-" + k.ToString("00");
                    yield return Picture("g-" + name);
                    Transform eye = _view.transform;
                    Vector3 road = new Vector3(_heroShape.position.x, 0f, _heroShape.position.z);
                    eye.position = road + new Vector3(m == 0 ? 0f : 5.2f, 1.7f, m == 0 ? 5.2f : 0.3f);
                    eye.LookAt(road + Vector3.up * (m == 1 ? 1.75f : 1.0f));
                    _view.fieldOfView = m == 1 ? 55f : 40f;
                    yield return Picture("s-" + name);
                    for (int i = 0; i < each; i++) MoveOn(scene);
                }
            }
            Application.Quit();
        }

        /// <summary>With -models: the thief from all sides, the cloud in each mood, and houses from near by.</summary>
        private IEnumerator CloseUps()
        {
            _hud.ShowRun();
            Transform hero = _heroShape, cloud = transform.Find("Cloud"), eye = _view.transform;
            var sizes = new SortedDictionary<string, int>();
            foreach (MeshFilter f in GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh != null) sizes[f.sharedMesh.name] = f.sharedMesh.vertexCount;
            foreach (var size in sizes) if (size.Value > 2000) Debug.Log("CORNERS " + size.Key + " " + size.Value);
            var scene = new Scene { Seed = 11 };
            Play(scene);
            for (int i = 0; i < 130; i++) MoveOn(scene);
            // A whole stride and a jump, seen from the side.
            for (int k = 0; k < 18; k++)
            {
                if (k == 8) for (int i = 0; i < 20000 && !(_run.InAir && _run.HeightMm > 300 && !_run.Gliding); i++) MoveOn(scene);
                eye.position = hero.position + hero.rotation * new Vector3(4.2f, 0f, 0.2f) + Vector3.up * (1.2f - hero.position.y * 0.6f);
                eye.rotation = hero.rotation * Quaternion.Euler(2f, -90f, 0f);
                _view.fieldOfView = 42f;
                yield return Picture("s-" + k.ToString("00"));
                for (int i = 0; i < (k < 8 ? 3 : 5); i++) MoveOn(scene);
            }
            foreach (int turn in new[] { 0, 50, 130, 180, 270 })
            {
                for (int i = 0; i < 7; i++) MoveOn(scene);
                eye.position = hero.position + Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 1.35f, -2.5f);
                eye.LookAt(hero.position + Vector3.up * 0.95f);
                _view.fieldOfView = 50f;
                yield return Picture("m-run" + turn);
            }
            for (int i = 0; i < 20000 && !(_run.Gliding && _run.GlideTick > 40); i++) MoveOn(scene);
            eye.position = hero.position + new Vector3(1.4f, 1.7f, -3.1f);
            eye.LookAt(hero.position + Vector3.up * 1.1f);
            yield return Picture("m-glide");
            Prepare(5, true);
            for (int i = 0; i < 60; i++) { Scenery(Tick); _runnerView.DrawTitle(Tick); }
            eye.position = hero.position + new Vector3(0.35f, 1.62f, 0.95f);
            eye.LookAt(hero.position + Vector3.up * 1.52f);
            yield return Picture("m-face");
            _runnerView.DrawTitle(0f);
            eye.position = cloud.position + cloud.rotation * new Vector3(0f, 0f, -5.4f);
            eye.LookAt(cloud.position);
            yield return Picture("m-cloud-angry");
            Scene crash = FindEnding(RunEnd.Crashed);
            Play(crash);
            for (int i = 0; i < 20000 && _run.End == RunEnd.None; i++) MoveOn(crash);
            for (int i = 0; i < 55; i++) Advance(Tick);
            eye.position = cloud.position + cloud.rotation * new Vector3(0f, 0f, -5.4f);
            eye.LookAt(cloud.position);
            yield return Picture("m-cloud-smug");
            foreach (string kind in new[] { "barrier", "laundry", "shed", "spark", "bush", "flag", "sign", "path" })
                foreach (MeshFilter f in GetComponentsInChildren<MeshFilter>())
                {
                    if (f.sharedMesh == null || f.sharedMesh.name != kind) continue;
                    float far = kind == "sign" ? 8f : kind == "path" ? 6.5f : kind == "spark" || kind == "bush" ? 1.8f : 4.6f;
                    Vector3 middle = f.transform.position + Vector3.up * (kind == "spark" ? 0f : kind == "bush" ? 0.3f : kind == "barrier" ? 0.5f : kind == "path" ? 0f : kind == "sign" ? 2.2f : 1.4f);
                    eye.position = middle + f.transform.rotation * new Vector3(kind == "path" ? -1.4f : -0.45f, 0.38f, -1f).normalized * far;
                    eye.LookAt(middle);
                    _view.fieldOfView = 50f;
                    yield return Picture("h-" + kind);
                    break;
                }
            // The airship graveyard's own things, set up on their own.
            foreach (Mesh thing in new[] { _shapes.Models.Hulk, _shapes.Models.Prow, _shapes.Models.Mast, _shapes.Models.Wreck })
            {
                Debug.Log("CORNERS " + thing.name + " " + thing.vertexCount);
                Vector3 there = hero.position + new Vector3(0f, 40f, 0f);
                GameObject one = _shapes.Take(thing, there, Quaternion.Euler(0f, 60f, 0f), Vector3.one);
                eye.position = there + new Vector3(-9f, 9f, -21f);
                eye.LookAt(there + Vector3.up * (thing.name == "hulk" ? -1f : thing.name == "wreck" ? 2f : 5f));
                _view.fieldOfView = 50f;
                yield return Picture("m-" + thing.name);
                _shapes.Return(one);
            }
            foreach (string kind in new[] { "village", "cliff", "mill", "trees" })
                foreach (MeshFilter f in GetComponentsInChildren<MeshFilter>())
                {
                    if (f.sharedMesh == null || f.sharedMesh.name != kind) continue;
                    float far = kind == "cliff" ? 21f : kind == "trees" ? 8f : 13f;
                    Vector3 middle = f.transform.position + Vector3.up * (kind == "cliff" ? 8f : 2.2f);
                    eye.position = middle + new Vector3(-0.55f, 0.25f, -0.8f).normalized * far;
                    eye.LookAt(middle);
                    yield return Picture("m-" + kind);
                    break;
                }
            Application.Quit();
        }

        /// <summary>Runs on to a row of this danger, "early" seconds before it arrives.</summary>
        private IEnumerator Ahead(string name, Scene scene, Func<Row, bool> wanted, float early)
        {
            for (int i = 0; i < 60000 && _run.End == RunEnd.None; i++)
            {
                Row row = _run.Course[_run.NextRowIndex];
                if (!_run.Gliding && !row.Cleared && wanted(row) && (row.StartMm - _run.PositionMm) / (float)_run.SpeedMmPerSec <= early) { yield return Picture(name); yield break; }
                MoveOn(scene);
            }
            _report.AppendLine("PROBLEM: never reached " + name);
        }

        /// <summary>With -places: every place, its own danger, and an attack from start to finish.</summary>
        private IEnumerator PlaceShots()
        {
            var scene = new Scene { Seed = 23 };
            Play(scene);
            yield return Ahead("p-attack-0", scene, r => r.Attack, 2.0f);
            yield return Ahead("p-attack-1", scene, r => r.Attack, 1.0f);
            yield return Ahead("p-attack-strike", scene, r => r.Danger == Danger.Strike, 0.25f);
            yield return Ahead("p-attack-low", scene, r => r.Danger == Danger.Gust && r.Hazards[0] == Hazard.Low, 0.6f);
            yield return Ahead("p-attack-high", scene, r => r.Danger == Danger.Gust && r.Hazards[0] == Hazard.High, 0.6f);
            for (int place = 1; place < Settings.Places; place++)
            {
                int now = place;
                for (int i = 0; i < 20000 && (_settings.PlaceAt(_run.PositionMm) != now || _run.PositionMm % (_settings.WaveMetres * 1000L) < 100000 || _run.Gliding); i++) MoveOn(scene);
                yield return Picture("p-place-" + place);
                for (int view = 0; view < 3; view++)
                {
                    for (int i = 0; i < 100; i++) MoveOn(scene);
                    yield return Picture("p-view-" + place + "-" + view);
                }
                Danger own = place == 1 ? Danger.Sail : place == 2 ? Danger.Cargo : Danger.Strike;
                yield return Ahead("p-danger-" + place + "-early", scene, r => r.Danger == own && !r.Attack, 2.2f);
                yield return Ahead("p-danger-" + place + "-late", scene, r => r.Danger == own && !r.Attack, 0.8f);
                if (place == 1) { yield return Ahead("p-danger-1-low", scene, r => r.Danger == own && r.Hazards[0] == Hazard.Low, 0.7f); yield return Ahead("p-danger-1-high", scene, r => r.Danger == own && r.Hazards[0] == Hazard.High, 0.7f); }
            }
            var both = new Scene { Seed = 101 };
            Play(both);
            yield return Ahead("p-lightning-beside", both, r => r.Danger == Danger.Strike && !r.Attack && r.Hazards[0] == Hazard.Block && (r.Hazards[1] == Hazard.Low || r.Hazards[1] == Hazard.High), 0.55f);
            NothingUnseen();
            File.WriteAllText(Path.Combine(_folder, "places.txt"), _report.ToString());
            Application.Quit();
        }

        /// <summary>Plays through every place and looks half a second ahead: whatever can hit you must be there to see.</summary>
        private void NothingUnseen()
        {
            int rows = 0, mixed = 0, unseen = 0;
            string first = null;
            for (ulong seed = 101; seed <= 104; seed++)
            {
                var scene = new Scene { Seed = seed };
                Play(scene);
                int last = -1;
                for (int i = 0; i < 20000 && _run.End == RunEnd.None && _run.Metres < 4100; i++)
                {
                    MoveOn(scene);
                    Row row = _run.Course[_run.NextRowIndex];
                    if (row.Index == last || row.Kind != RowKind.Obstacles || row.Cleared || _run.Gliding) continue;
                    if (row.StartMm - _run.PositionMm > _run.SpeedMmPerSec / 2) continue;
                    last = row.Index;
                    rows++;
                    if (row.Danger == Danger.Strike && (Array.IndexOf(row.Hazards, Hazard.Low) >= 0 || Array.IndexOf(row.Hazards, Hazard.High) >= 0)) mixed++;
                    for (int slot = 0; slot < 3; slot++)
                    {
                        if (_courseView.Shows(row, slot)) continue;
                        unseen++;
                        if (first == null) first = "; first at " + row.StartMm / 1000 + " m of course " + seed + ", lane " + (slot + 1) + ", " + row.Hazards[slot] + " beside " + row.Danger;
                    }
                }
            }
            _report.AppendLine((unseen > 0 || rows < 200 || mixed == 0 ? "PROBLEM: " : "") + "unseen obstacles: " + unseen + " in " + rows + " rows, " + mixed + " of them lightning beside something else" + first);
        }

        /// <summary>
        /// A thumb swings in an arc: a swipe to the side must stay one swipe however much it sinks on its way,
        /// and a swipe down, or a real turn without lifting, must still count.
        /// </summary>
        private void CheckSwipes()
        {
            int wrong = 0, tried = 0;
            System.Action<string, string> want = (got, right) => { tried++; if (got != right) wrong++; };
            foreach (float step in new[] { 0.5f, 2f, 6f })
                foreach (int side in new[] { -1, 1 })
                {
                    string way = side < 0 ? "L" : "R", other = side < 0 ? "R" : "L";
                    foreach (float radius in new[] { 40f, 55f, 75f })
                        foreach (float from in new[] { -20f, -10f, 0f })
                            foreach (float length in new[] { 15f, 25f, 38f })
                            {
                                var arc = new Vector2[24];
                                for (int i = 0; i < arc.Length; i++)
                                {
                                    float a = from * Mathf.Deg2Rad + length / radius * i / (arc.Length - 1f);
                                    arc[i] = new Vector2(side * Mathf.Sin(a), Mathf.Cos(a)) * radius;
                                }
                                want(SwipeReader.Trace(step, arc), way);
                            }
                    want(SwipeReader.Trace(step, Vector2.zero, new Vector2(side * 4f, -14f)), "D");
                    want(SwipeReader.Trace(step, Vector2.zero, new Vector2(side * 4f, 14f)), "U");
                    want(SwipeReader.Trace(step, Vector2.zero, new Vector2(side * 15f, 0f), new Vector2(side * 15f, -14f)), way + "D");
                    want(SwipeReader.Trace(step, Vector2.zero, new Vector2(side * 15f, 0f), new Vector2(0f, 0f)), way + other);
                }
            _report.AppendLine((wrong > 0 ? "PROBLEM: " : "") + "swipes read wrongly: " + wrong + " of " + tried);
        }

        /// <summary>With -cloud: every place the cloud is seen, and each kind of ending as it unfolds.</summary>
        private IEnumerator CloudShots()
        {
            var scene = new Scene { Seed = 11 };
            Play(scene);
            for (int i = 0; i < 20; i++) MoveOn(scene);
            yield return Picture("c-start");
            for (int i = 0; i < 20000 && !(_run.Gliding && _run.GlideTick > 150); i++) MoveOn(scene);
            yield return Picture("c-glide");
            for (int i = 0; i < 20000 && _run.Gliding; i++) MoveOn(scene);
            foreach (RunEnd end in new[] { RunEnd.MissedTurn, RunEnd.Crashed, RunEnd.FellInGap })
            {
                Scene last = FindEnding(end);
                Play(last);
                for (int i = 0; i < 20000 && _run.End == RunEnd.None; i++) MoveOn(last);
                for (int k = 0; k < (end == RunEnd.MissedTurn ? 5 : 1); k++)
                {
                    for (int i = 0; i < (end == RunEnd.MissedTurn ? 21 : 105); i++) Advance(Tick);
                    yield return Picture("c-" + end + k);
                }
            }
            Application.Quit();
        }

        /// <summary>With -film: one picture every few steps, to judge movement. Title, swing round, run, glide, crash.</summary>
        private IEnumerator Film()
        {
            var scene = new Scene { Seed = 11 };
            Prepare(scene.Seed, true);
            _pilot = new Pilot(_run, _settings, 0, 0);
            _runnerView.DrawTitle(Tick);
            StartRunning();
            for (int i = 0; i < 12; i++) { for (int k = 0; k < 5; k++) MoveOn(scene); yield return Picture("film-a" + i.ToString("00")); }
            for (int i = 0; i < 12; i++) { for (int k = 0; k < 2; k++) MoveOn(scene); yield return Picture("film-b" + i.ToString("00")); }
            for (int i = 0; i < 20000 && !_run.Gliding; i++) MoveOn(scene);
            for (int i = 0; i < 12; i++) { for (int k = 0; k < 22; k++) MoveOn(scene); yield return Picture("film-c" + i.ToString("00")); }
            Scene crash = FindEnding(RunEnd.Crashed);
            Play(crash);
            for (int i = 0; i < 20000 && _run.End == RunEnd.None; i++) MoveOn(crash);
            for (int i = 0; i < 12; i++) { for (int k = 0; k < 5; k++) Advance(Tick); yield return Picture("film-d" + i.ToString("00")); }
            Application.Quit();
        }

        /// <summary>
        /// Two seconds of a fully charged bolt close to the camera, where it lights the most. Counts how much
        /// of the screen flashes more than three times in a second, as the web's accessibility rules define a flash:
        /// a rise and a fall of at least a tenth of full brightness. A quarter of the screen is the limit.
        /// Or (1) plain running and (2) a whole attack of the cloud. There, larger areas are averaged: stones that rush
        /// past a spot change it all the time without anything flashing.
        /// </summary>
        private IEnumerator Flicker(int what)
        {
            bool running = what > 0;
            int across = running ? 6 : 24, down = running ? 12 : 48, fine = running ? 16 : 4;
            int frames = running ? 360 : 120;
            var scene = new Scene { Seed = 23 };
            if (running)
            {
                Play(scene);
                for (int i = 0; i < 9000 && (_run.UnderAttack != (what == 2) || _run.Gliding || _run.PositionMm < 1200000); i++) MoveOn(scene);
            }
            else
            {
                Prepare(5, true);
                _state = State.Title;
                _hud.ShowTitle("");
                _runnerView.TitleCharge = 2f;
            }
            var last = new float[across * down];        // brightness at the latest turning point
            var way = new int[across * down];
            var turns = new List<int>[across * down];
            for (int i = 0; i < turns.Length; i++) turns[i] = new List<int>();
            int w = Screen.width, h = Screen.height;
            var shot = new Texture2D(w, h, TextureFormat.RGB24, false);
            for (int f = 0; f < frames + 20; f++)
            {
                if (running) MoveOn(scene); else Advance(Tick);
                yield return new WaitForEndOfFrame();
                shot.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                Color32[] pixels = shot.GetPixels32();
                for (int i = 0; i < last.Length; i++)
                {
                    float light = 0f;
                    int x0 = i % across * w / across, y0 = i / across * h / down;
                    for (int k = 0; k < fine * fine; k++)
                    {
                        Color c = ((Color)pixels[(y0 + k / fine * h / down / fine) * w + x0 + k % fine * w / across / fine]).linear;
                        light += (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / (fine * fine);
                    }
                    if (f < 20) { last[i] = light; continue; }      // the light settles first
                    float change = light - last[i];
                    if (way[i] != 0 && change * way[i] > 0f) last[i] = light;
                    else if (Mathf.Abs(change) >= 0.1f) { way[i] = change > 0f ? 1 : -1; last[i] = light; turns[i].Add(f); }
                }
            }
            Destroy(shot);
            _runnerView.TitleCharge = 0.4f;
            int flashing = 0;
            foreach (List<int> t in turns)
                for (int k = 0; k + 6 < t.Count; k++)
                    if (t[k + 6] - t[k] <= 60) { flashing++; break; }     // seven turns: more than three pairs
            float part = flashing / (float)turns.Length;
            _report.AppendLine(string.Format(CultureInfo.InvariantCulture, "{1}: {0:0.0}% of the screen flashes more than three times a second (limit 25%)", part * 100f, what == 2 ? "flicker in an attack" : running ? "flicker while running" : "flicker"));
            if (part > (running ? 0.20f : 0.10f)) _report.AppendLine("PROBLEM: too much of the screen flickers");
        }

        /// <summary>How much there is to draw, and how long the game's own work takes per frame, over a long run at top speed.</summary>
        private void CountView(ref int mostThings, ref int mostCorners)
        {
            int things = 0, corners = 0;
            Plane[] view = GeometryUtility.CalculateFrustumPlanes(_view);
            foreach (SkinnedMeshRenderer r in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) { things++; corners += r.sharedMesh.vertexCount; }
            foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!GeometryUtility.TestPlanesAABB(view, r.bounds)) continue;
                things++;
                corners += r.GetComponent<MeshFilter>().sharedMesh.vertexCount;
            }
            mostThings = Math.Max(mostThings, things);
            mostCorners = Math.Max(mostCorners, corners);
        }

        private IEnumerator Speed()
        {
            var scene = new Scene { Seed = 7 };
            Play(scene);
            for (int i = 0; i < 8000 && _run.Metres < 1500; i++) MoveOn(scene);
            int mostThings = 0, mostCorners = 0;
            double total = 0, worst = 0;
            long memory = GC.GetTotalMemory(true);
            const int frames = 1500;
            for (int i = 0; i < frames; i++)
            {
                double from = Time.realtimeSinceStartupAsDouble;
                MoveOn(scene);
                double took = (Time.realtimeSinceStartupAsDouble - from) * 1000;
                total += took;
                worst = Math.Max(worst, took);
                if (i % 150 == 0) CountView(ref mostThings, ref mostCorners);
            }
            long grew = (GC.GetTotalMemory(false) - memory) / 1024;
            // Other courses put other scenery side by side, so look for the heaviest view on several.
            for (ulong seed = 11; seed <= 14; seed++)
            {
                scene = new Scene { Seed = seed };
                Play(scene);
                for (int i = 0; i < 11000 && _run.End == RunEnd.None; i++)      // long enough for all four places
                {
                    MoveOn(scene);
                    if (i % 60 == 0) CountView(ref mostThings, ref mostCorners);
                }
            }
            _report.AppendLine(string.Format(CultureInfo.InvariantCulture,
                "speed: start-up {0:0} ms; at most {1} things and {2} corners in view; own work {3:0.00} ms a frame, worst {4:0.0} ms; memory grew {5} KB in {6} frames",
                _startUpMs, mostThings, mostCorners, total / frames, worst, grew, frames));
            if (mostCorners > 250000 || mostThings > 450) _report.AppendLine("PROBLEM: too much to draw for a phone");
            yield return null;
        }

        /// <summary>Plays the music with the volume at zero and checks that every layer runs in step.</summary>
        private IEnumerator Hear()
        {
            AudioListener.volume = 0f;
            _sounds.Silent = false;
            double until = Time.realtimeSinceStartupAsDouble + 1.0;
            while (Time.realtimeSinceStartupAsDouble < until) { Listen(0.016f); yield return null; }
            string fault = AudioSettings.driverCapabilities == 0 ? "no sound device" : _sounds.Fault();
            _report.AppendLine(fault == null ? "sound: all clips found, three music layers in step" : "PROBLEM: " + fault);
        }

        /// <summary>
        /// Plays through a change of week with a pretend clock, touching the real buttons: the same course all week,
        /// a new one on Monday, a run that began on Sunday still counted for Sunday, and practice kept apart.
        /// </summary>
        private IEnumerator Weeks()
        {
            var real = _clock;
            long monday = Weekly.StartsAt(3000), now = monday - 7000;
            string fault = null;
            Action<bool, string> need = (ok, what) => { if (!ok && fault == null) fault = what; };
            Action toEnd = () =>
            {
                for (int i = 0; i < 20000 && _run.End == RunEnd.None; i++) Advance(Tick);
                for (int i = 0; i < 90; i++) Advance(Tick);
                need(_state == State.Ended, "a run without swipes did not end");
            };
            _clock = () => now;
            ShowTitle();
            ulong sunday = _run.Seed;
            need(sunday == Weekly.Seed(2999), "the title is not on the week's course");
            yield return Picture("32-title-last-minute");
            StartWeekly(true);
            need(_run.Seed == sunday && _state == State.Running, "the run is not on the week's course");
            now = monday + 1000;
            toEnd();
            int first = _run.Score;
            need(_bests.Week(2999, Weekly.Seed(2999)) == first && _bests.Week(3000, Weekly.Seed(3000)) == 0, "a run from Sunday was counted for the wrong week");
            StartWeekly(false);
            need(_run.Seed == Weekly.Seed(3000) && _run.Seed != sunday, "Monday did not bring a new course");
            for (int i = 0; i < 30; i++) Advance(Tick);
            yield return Picture("33-new-weekly-course");
            toEnd();
            yield return Picture("34-weekly-end");
            int second = _run.Score;
            StartWeekly(false);
            need(_run.Seed == Weekly.Seed(3000), "the course changed within the week");
            _courseView.MarkBest(26);
            for (int i = 0; i < 55; i++) Advance(Tick);
            yield return Picture("40-best-marker");
            toEnd();
            need(!_record && _run.Score == second, "the same run on the same course scored differently");
            yield return Picture("41-level-with-best");
            need(_bests.Practice == 0, "a weekly run was counted as practice");
            // A simulated player runs on past the place and the score of the best run.
            StartWeekly(false);
            _pilot = new Pilot(_run, _settings, 0, 0);
            for (int i = 0; i < 2000 && _run.Score <= second; i++) { need(!_beaten, "a best was celebrated too early"); Advance(Tick); }
            Advance(Tick);
            need(_beaten && _bests.Week(3000, Weekly.Seed(3000)) == second, "passing the best was not noticed, or a simulated run was saved");
            yield return Picture("42-new-best");
            // Without the simulated player the rest is a real run, so it counts.
            _pilot = null;
            toEnd();
            need(_record && _run.Score > second && _bests.Week(3000, Weekly.Seed(3000)) == _run.Score, "a new best was not saved");
            second = _run.Score;
            need(_hud.PressSwitch() && _state == State.Running && Practising, "the Practice button did not start practice");
            ulong random = _run.Seed;
            need(random != Weekly.Seed(3000), "practice ran the weekly course");
            toEnd();
            yield return Picture("35-practice-end");
            need(_bests.Practice == _run.Score && _bests.Week(3000, Weekly.Seed(3000)) == second, "practice was counted for the week");
            StartPractice(false);
            need(_run.Seed != random, "practice repeated a course");
            toEnd();
            need(_hud.PressSwitch() && !Practising && _run.Seed == Weekly.Seed(3000), "the Weekly course button did not go back");
            // The title is left open while the week changes.
            now = monday + Weekly.WeekMs - 1000;
            ShowTitle();
            now += 2000;
            Advance(Tick);
            StartWeekly(true);
            need(_run.Seed == Weekly.Seed(3001), "a title left open over the change ran the old course");
            ShowTitle();
            need(_hud.PressSwitch() && _state == State.Running && Practising, "the title's Practice button did not work");
            _clock = real;
            _report.AppendLine(fault == null ? "weekly: same course all week, new one on Monday, bests kept apart, buttons work" : "PROBLEM: " + fault);
        }

        // ------------------------------------------------------------ the leaderboard, with Server/test/pc-server.mjs

        /// <summary>PC only: "-server http://127.0.0.1:8798" plays against a server on this PC.</summary>
        partial void AdjustServer(ref string address) { address = Argument("-server") ?? address; }

        /// <summary>Lets real time pass until the server has answered, for at most ten seconds.</summary>
        private IEnumerator Wait(Func<bool> ready)
        {
            float until = Time.realtimeSinceStartup + 10f;
            while (!ready() && Time.realtimeSinceStartup < until) { _online.Tick(); Advance(Tick); yield return null; }
        }

        /// <summary>The whole way of a player: look, run, join, be ranked, report someone, change the name, delete the account.</summary>
        private IEnumerator Ranks()
        {
            string fault = null;
            Action<bool, string> need = (ok, what) => { if (!ok) { if (fault == null) fault = what; _report.AppendLine("PROBLEM: " + what + " (note: " + _online.Note + "; says: " + _hud.BoardSays + ")"); } };
            Phone.TestPerson = "pc-" + Screen.width + "-" + Screen.height;
            long week = Weekly.WeekAt(Now);
            ShowTitle();
            yield return Wait(() => _online.Knows(week) || _online.Unreachable);
            yield return Wait(() => _online.Unreachable || _run.Seed == _online.SeedOf(week));
            yield return Picture("70-title");
            need(_hud.PressBoard("ranks") && _hud.BoardOpen, "the Ranks button did not open the ranks");
            if (_online.Unreachable)
            {
                yield return Picture("71-offline");
                need(_hud.PressBoard("close") && !_hud.BoardOpen, "the ranks did not close");
                StartWeekly(true);
                need(_run.Seed == Weekly.Seed(week), "there is no course without a connection");
                yield return Picture("72-offline-run");
                for (int i = 0; i < 20000 && _run.End == RunEnd.None; i++) Advance(Tick);
                for (int i = 0; i < 90; i++) Advance(Tick);
                yield return Picture("73-offline-end");
                need(!_online.RunWaiting, "a run on a course that is never ranked is waiting to be sent");
                _report.AppendLine(fault == null ? "ranks without a server: the game stays playable" : "PROBLEM: see above");
                yield break;
            }
            need(_run.Seed == _online.SeedOf(week) && _run.Seed != Weekly.Seed(week), "the title is not on the server's course");
            yield return Picture("71-signed-out");
            _hud.PressBoard("close");

            // A run before joining waits on the phone.
            StartWeekly(true);
            for (int i = 0; i < 20000 && _run.End == RunEnd.None; i++) Advance(Tick);
            for (int i = 0; i < 90; i++) Advance(Tick);
            need(_online.RunWaiting, "a run from before signing in was not kept");
            int first = _run.Score;
            yield return Picture("72-end-signed-out");
            need(_hud.PressBoard("ranks"), "the end card's Ranks button did not work");
            yield return Picture("73-run-ready");
            Phone.TestName = "x";
            need(_hud.PressBoard("sign"), "there is no sign-in button");
            yield return Wait(() => _online.SignedIn && !_online.Busy);
            yield return Wait(() => Phone.LastSaid != null && Phone.LastSaid.Contains("too short"));
            need(Phone.LastSaid != null && Phone.LastSaid.Contains("too short"), "a name that is too short was not asked again");
            yield return Wait(() => !_online.Busy && _online.Rows != null);
            need(_online.SignedIn && _online.Name == null, "signing in did not work");
            yield return Picture("74-no-name");
            Phone.TestName = Screen.width == 402 ? "WWWWWWWWWWWWWW" : "Storm " + Screen.width;
            string wanted = Phone.TestName;
            _hud.PressBoard("name");
            yield return Wait(() => _online.Name != null);
            yield return Wait(() => _online.Rank > 0 && !_online.RunWaiting && _online.Rows != null && Array.Exists(_online.Rows, r => r.isMe));
            need(_online.Name == wanted && _online.Score == first, "the kept run was not ranked: " + _online.Score + " instead of " + first);
            yield return Picture("75-ranked");
            if (_hud.PressBoard("next")) yield return Picture("76-next-page");
            _hud.PressBoard("close");

            // A good run, recorded and sent as a player's own.
            StartWeekly(false);
            var pilot = new Pilot(_run, _settings, 0, 0);
            _pilot = pilot;
            for (int i = 0; i < 20000 && _run.End == RunEnd.None && _run.Metres < Screen.width * 4 - 700; i++) Advance(Tick);
            _pilot = null;
            for (int i = 0; i < 20000 && _run.End == RunEnd.None; i++) Advance(Tick);
            for (int i = 0; i < 90; i++) Advance(Tick);
            int second = _run.Score;
            yield return Wait(() => _online.Score == second && !_online.RunWaiting);
            yield return Wait(() => _online.Below != null);
            need(_online.Score == second, "the server counted " + _online.Score + " for a run of " + second);
            need(_online.Below != null, "nobody is ranked below");
            yield return Picture("77-end-ranked");
            StartWeekly(false);
            need(_cloudName == _online.Below, "the cloud does not wear the name");
            for (int i = 0; i < 40; i++) Advance(Tick);
            yield return Picture("78-cloud-named");
            // Given up while paused: it counts as far as it came, unless that is less.
            GiveUpNow();
            yield return Wait(() => !_online.RunWaiting);
            need(_online.Score == second, "a shorter run replaced the best one");

            ShowTitle();
            _hud.PressBoard("ranks");
            yield return Wait(() => !_online.Busy);
            int other = Array.FindIndex(_online.Rows, r => !r.isMe);
            string reported = _online.Rows[other].name;
            need(_hud.PressBoard("row" + (other + 1)), "a row cannot be tapped");
            yield return Picture("79-report");
            need(_hud.PressBoard("bad"), "there is no report button");
            yield return Wait(() => !_online.Busy && _online.Rows[other].name != reported);
            need(_online.Rows[other].name != reported, "a reported name is still shown to who reported it");
            yield return Picture("80-reported");
            need(_hud.PressBoard("account"), "there is no Account button");
            yield return Picture("81-account");
            Phone.TestName = "Fuck you";
            _hud.PressBoard("rename");
            Phone.LastSaid = null;
            yield return Wait(() => Phone.LastSaid != null || !_online.Busy && _online.Note != null);
            need(_online.Name == wanted, "a rude name was taken");
            yield return Wait(() => !_online.Busy);
            _hud.PressBoard("delete");
            yield return Picture("82-delete-sure");
            need(_online.SignedIn, "one tap deleted the account");
            _hud.PressBoard("delete");
            need(_online.SignedIn, "a double tap deleted the account");
            _hud.PressBoard("delete");
            _hud.PressBoard("out");
            yield return Wait(() => !_online.SignedIn && !_online.Busy);
            yield return Wait(() => !Array.Exists(_online.Rows, r => r.name == wanted));
            need(!_online.SignedIn && !Array.Exists(_online.Rows, r => r.name == wanted), "the account was not deleted");
            yield return Picture("83-deleted");
            _hud.PressBoard("close");
            _report.AppendLine(fault == null ? "ranks: kept run, sign-in, names, rank, report and deletion work; server's score " + second + " = the game's" : "PROBLEM: see above");
        }

        /// <summary>Tells the server on this PC to be slow, to fail, or to move its clock.</summary>
        private IEnumerator Server(string order)
        {
            using (var request = UnityEngine.Networking.UnityWebRequest.Get(Argument("-server") + "/test?" + order)) yield return request.SendWebRequest();
        }

        /// <summary>A bad connection, two people on one phone, and Monday arriving at the worst moments. Needs a server of its own.</summary>
        private IEnumerator Trouble()
        {
            string fault = null;
            Action<bool, string> need = (ok, what) => { if (!ok) { fault = what; _report.AppendLine("PROBLEM: " + what + " (note: " + _online.Note + "; score " + _online.Score + "; run waiting " + _online.RunWaiting + ")"); } };
            Action<int> run = metres =>
            {
                _pilot = new Pilot(_run, _settings, 0, 0);
                for (int i = 0; i < 20000 && _run.End == RunEnd.None && _run.Metres < metres; i++) Advance(Tick);
                _pilot = null;
            };
            Action toEnd = () => { for (int i = 0; i < 20000 && _run.End == RunEnd.None; i++) Advance(Tick); for (int i = 0; i < 90; i++) Advance(Tick); };
            Func<string, string, IEnumerator> join = Join;
            long week = Weekly.WeekAt(Now), skipped = 0;
            var real = _clock;
            _clock = () => real() + skipped;
            ShowTitle();
            yield return Wait(() => _online.Knows(week) && _run.Seed == _online.SeedOf(week));
            yield return join("ann", "Ann");
            need(_online.Name == "Ann", "Ann could not join");

            // The server is away when Ann's run ends, and her game is opened again.
            yield return Server("down=1");
            StartWeekly(false); run(300); toEnd();
            int score = _run.Score;
            yield return Wait(() => _online.Note != null || !_online.Busy);
            for (int i = 0; i < 20; i++) { _online.Tick(); Advance(Tick); yield return null; }
            need(_online.RunWaiting && _online.Score != score, "a run was given up because the server was away");
            _online.LikeReopened();
            yield return Server("down=0");
            _online.HurryUp();
            yield return Wait(() => _online.Score == score && !_online.RunWaiting);
            need(_online.Score == score, "a waiting run was not sent once the server was back");

            // Ann makes a better run without a connection and signs out. Bob joins on the same phone.
            yield return Server("down=1");
            StartWeekly(false); run(700); toEnd();
            need(_online.RunWaiting, "Ann's better run is not waiting");
            yield return Wait(() => !_online.Busy);
            _online.SignOut();
            yield return Wait(() => !_online.Busy);
            yield return Server("down=0");
            yield return join("bob", "Bob");
            need(_online.Name == "Bob" && _online.Score == 0 && !_online.RunWaiting, "Bob got Ann's run");

            // Bob leaves the ranks while a slow server still thinks about his bad name.
            yield return Server("slow=700");
            ShowTitle();
            _hud.PressBoard("ranks");
            yield return Wait(() => !_online.Busy);
            _online.LikeReopened(); _online.SignOut();
            yield return Wait(() => !_online.Busy);
            Phone.TestPerson = "cat"; Phone.LastSaid = null;
            _online.SignIn(); _online.Tick();
            need(_online.Busy, "a sign-in under way does not count as busy");
            _hud.PressBoard("close");
            StartWeekly(true);
            yield return Wait(() => _online.SignedIn && !_online.Busy);
            for (int i = 0; i < 10; i++) { _online.Tick(); yield return null; }
            need(_online.SignedIn && Phone.LastSaid == null, "the question for a name opened over a run");
            yield return Server("slow=0");
            yield return join("cat", "Cat");
            need(_online.Name == "Cat", "Cat could not pick a name later");

            // Monday comes in the middle of a run: it still counts for the old week.
            StartWeekly(false); run(400);
            ulong old = _run.Seed;
            skipped = Weekly.StartsAt(week + 1) + 60000 - real();
            yield return Server("skip=" + skipped);
            _online.Refresh(true);
            yield return Wait(() => _online.Knows(week + 1));
            toEnd();
            need(_run.Seed == old && _online.RunWaiting, "a run that was under way on Monday was thrown away");
            yield return Wait(() => !_online.RunWaiting);
            need(!_online.RunWaiting && _online.Note == null, "the server did not take the run from before Monday");
            StartWeekly(false);
            need(_run.Seed != old && _run.Seed == _online.SeedOf(week + 1) && _run.Seed != Weekly.Seed(week + 1), "the next run is not on Monday's course");
            toEnd();
            score = _run.Score;
            yield return Wait(() => _online.Score == score);
            need(_online.Score == score, "the first run of the new week was not ranked");

            // And once more while the end card is open.
            yield return Wait(() => _online.Idle);
            skipped += Weekly.WeekMs;
            yield return Server("skip=" + skipped);
            _online.HurryUp();
            yield return Wait(() => _online.Knows(week + 2));
            StartWeekly(false);
            need(_online.Knows(week + 2) && _run.Seed == _online.SeedOf(week + 2), "Run again after Monday is not ranked");
            _clock = real;
            _report.AppendLine(fault == null ? "ranks in trouble: lost connection, two people on one phone and Monday mid-run all end well" : "PROBLEM: see above");
        }

        private IEnumerator Join(string person, string name)
        {
            ShowTitle();
            Phone.TestPerson = person;
            Phone.TestName = name;
            _hud.PressBoard("ranks");
            if (!_online.SignedIn) _hud.PressBoard("sign"); else _hud.PressBoard("name");
            yield return Wait(() => _online.Name != null && !_online.Busy);
            yield return Wait(() => _online.Rows != null);
            _hud.PressBoard("close");
        }

        private void GiveUpNow() { Pause(); _hud.Press("home"); for (int i = 0; i < 5; i++) Advance(Tick); }

        /// <summary>Goals on the title and at the end of a run, the stash, and every look that can be worn.</summary>
        private IEnumerator GoalsAndLooks()
        {
            string fault = null;
            Action<bool, string> need = (ok, what) => { if (!ok && fault == null) fault = what; };
            ShowTitle();
            for (int i = 0; i < 60; i++) Advance(Tick);
            need(_hud.Press("stash") && _hud.StashOpen, "the Stash button did not open the stash");
            yield return Picture("43-stash-new");
            need(_hud.PressLook(Looks.Bolt, 4) && Looks.Chosen(Looks.Bolt) == 0, "a look that is not open yet could be worn");
            _hud.Press("close");
            need(!_hud.StashOpen, "the stash did not close");
            _goals.Pretend(99);
            ShowTitle();
            need(_hud.Press("stash"), "the Stash button did not work twice");
            for (int look = 1; look < Looks.Each; look++)
            {
                for (int kind = 0; kind < Looks.Kinds; kind++) need(_hud.PressLook(kind, look) && Looks.Chosen(kind) == look, "a look could not be chosen");
                for (int i = 0; i < 30; i++) Advance(Tick);
                yield return Picture("44-stash-" + look);
            }
            _hud.Press("close");
            // The same looks from behind, on the ground and in the air.
            for (int look = 1; look < Looks.Each; look++)
            {
                for (int kind = 0; kind < Looks.Kinds; kind++) Looks.Choose(kind, look);
                _runnerView.Wear();
                var scene = new Scene { Seed = 11 };
                Play(scene);
                if (look % 2 == 0) for (int i = 0; i < 20000 && !(_run.Gliding && _run.GlideTick > 60); i++) MoveOn(scene);
                else for (int i = 0; i < 100; i++) MoveOn(scene);
                yield return Picture("45-worn-" + look);
            }
            for (int kind = 0; kind < Looks.Kinds; kind++) Looks.Choose(kind, 0);
            _runnerView.Wear();

            // Goals are counted in a real run, said out loud, and make room for new ones.
            _goals = new Goals(false);
            ShowTitle();
            string first = _goals.Words(1);
            StartWeekly(true);
            var pilot = new Pilot(_run, _settings, 0, 0);
            bool said = false;
            for (int i = 0; i < 3000 && _run.Metres < 420; i++)
            {
                pilot.Think();
                Advance(Tick);
                if (said || !_goals.Done(1)) continue;
                said = true;
                for (int k = 0; k < 20; k++) { pilot.Think(); Advance(Tick); }
                yield return Picture("46-goal-reached");
            }
            need(said && _goals.Reached > 0, "running 300 m did not reach the first goal");
            for (int i = 0; i < 20000 && _run.End == RunEnd.None; i++) Advance(Tick);
            for (int i = 0; i < 90; i++) Advance(Tick);
            yield return Picture("47-end-goals");
            int before = _goals.Reached;
            need(_hud.Press("home") && _state == State.Title, "the Home button did not go to the title");
            need(_goals.Reached == before && _goals.Words(1) != first && !_goals.Done(1), "a reached goal did not make room for the next");
            for (int i = 0; i < 60; i++) Advance(Tick);
            yield return Picture("48-title-goals");
            // The longest words a goal can have must fit, with its tally.
            need(Goals.Longest().Length <= 34, "a goal's words are too long: " + Goals.Longest());
            _hud.ShowRun();
            _hud.Banner("Goal! " + Goals.Longest());
            _hud.Animate(0.4f);
            yield return Picture("49-longest-goal");
            _report.AppendLine(fault == null ? "goals: counted, renewed, looks open and can be worn" : "PROBLEM: " + fault);
        }

        /// <summary>The pause button, the count back in, and going home from a pause.</summary>
        private IEnumerator Pausing()
        {
            string fault = null;
            Action<bool, string> need = (ok, what) => { if (!ok && fault == null) fault = what; };
            StartPractice(false);
            for (int i = 0; i < 80; i++) Advance(Tick);
            int step = _run.StepNumber;
            need(_hud.Press("pause") && _state == State.Paused, "the pause button did not pause");
            for (int i = 0; i < 60; i++) Advance(Tick);
            need(_run.StepNumber == step, "the run went on while paused");
            yield return Picture("50-paused");
            _backIn = 3f * CountEach;
            Advance(Tick);
            yield return Picture("51-count");
            need(_hud.Press("pause") && _state == State.Paused && _backIn == 0f, "a second pause during the count did not work");
            _backIn = 3f * CountEach;
            for (int i = 0; i < 81; i++) { need(_run.StepNumber == step, "the run went on before the count was over"); if (i < 78) Advance(Tick); }
            for (int i = 0; i < 20; i++) Advance(Tick);
            need(_state == State.Running && _run.StepNumber > step, "the run did not go on after the count");
            _hud.Press("pause");
            need(_hud.Press("home") && _state == State.Title, "Home did not leave a paused run");
            _report.AppendLine(fault == null ? "pause: stops at once, counts back in, and goes home" : "PROBLEM: " + fault);
        }

        /// <summary>Plays the whole first lesson the way a slow learner would, with a picture at every wait.</summary>
        private IEnumerator Learning()
        {
            bool learned = Choices.Learned;
            Prepare(5, false, new Lesson(_settings));
            StartRunning();
            int gate = -1, still = 0, last = 0, waits = 0;
            bool steer = false;
            for (int i = 0; i < 20000 && !_lessonDone && _run.End == RunEnd.None; i++)
            {
                still = _run.StepNumber == last ? still + 1 : 0;
                last = _run.StepNumber;
                if (still == 40 && !_lesson.Over)
                {
                    waits++;
                    gate = _lesson.Number;
                    yield return Picture("52-lesson-" + gate + "-" + _lesson.Next.Step);
                    _swipes.Swipes.Add(_lesson.Next.Swipe);
                }
                Advance(Tick);
                _swipes.Swipes.Clear();
                if (steer || !_run.Gliding || _run.GlideTick < 60) continue;
                steer = true;
                yield return Picture("53-lesson-steer");
            }
            for (int i = 0; i < 20; i++) Advance(Tick);
            yield return Picture("54-lesson-done");
            bool good = _lessonDone && waits == _lesson.Gates.Count && Choices.Learned;
            Prepare(5, false, new Lesson(_settings));
            StartRunning();
            bool skipped = _hud.Press("skip") && _lesson == null && _state == State.Running;
            Choices.Learned = learned;
            _report.AppendLine(!good ? "PROBLEM: the lesson stopped at move " + gate + " after " + waits + " waits: " + _run.End
                : !skipped ? "PROBLEM: the lesson could not be skipped" : "lesson: waits for all " + waits + " moves, ends well, and can be skipped");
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
            for (int i = 0; i < 75; i++) Advance(Tick);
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

        /// <summary>A course with a clumsy swipe that stumbles, and a second one soon after that is caught.</summary>
        private Scene FindStumble(out Scene caught)
        {
            for (ulong seed = 3; seed < 60; seed++)
            {
                Scene stumble = AddSwipe(new Scene { Seed = seed }, 180, 900, r => r.StumbleStepsLeft > 0 && r.End == RunEnd.None);
                if (stumble == null) continue;
                int from = stumble.Extra[0].Step + 40;
                caught = AddSwipe(stumble, from, from + 420, r => r.End == RunEnd.CaughtByCloud);
                if (caught != null) return stumble;
            }
            throw new Exception("No clumsy swipes found");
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
            return null;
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
            string crowded = _hud.Crowded();
            if (crowded != null) _report.AppendLine("PROBLEM: " + name + ": one tap could mean two buttons: " + crowded);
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
