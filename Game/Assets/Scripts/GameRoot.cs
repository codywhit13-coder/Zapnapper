using System;
using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// Runs the game: reads swipes, steps the rules exactly sixty times a
    /// second, and draws the result. Starts by itself in any scene.
    /// </summary>
    public sealed partial class GameRoot : MonoBehaviour
    {
        private enum State { Title, Running, Paused, Ended }

        private const float StepTime = 1f / Settings.StepsPerSecond;
        private const float TapDelayAfterEnd = 0.25f;
        private const string BestKey = "best-metres";

        private Settings _settings;
        private SwipeReader _swipes;
        private PathMap _path;
        private CourseView _courseView;
        private RunnerView _runnerView;
        private Hud _hud;
        private Run _run;
        private Pilot _pilot;
        private State _state;
        private float _unspent;
        private float _sinceEnd;
        private int _best;

        private int _frames;
        private float _frameTime, _worstFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            new GameObject("Game").AddComponent<GameRoot>();
        }

        private void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;

            _settings = new Settings(Resources.Load<TextAsset>("Settings").text);
            _swipes = new SwipeReader();
            _best = PlayerPrefs.GetInt(BestKey, 0);

            foreach (Camera other in Camera.allCameras) other.gameObject.SetActive(false);
            var cameraObject = new GameObject("Camera");
            cameraObject.transform.SetParent(transform, false);
            var view = cameraObject.AddComponent<Camera>();
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Shapes.Sky;
            view.nearClipPlane = 0.2f;
            view.farClipPlane = 200f;

            var shapes = new Shapes(transform);
            _path = new PathMap(_settings);
            _courseView = new CourseView(shapes, _path, _settings);
            _runnerView = new RunnerView(shapes, _path, _settings, view, transform);
            _hud = new Hud(transform);

            Prepare(NewSeed());
            _state = State.Title;
            _hud.Say(_settings.GameName,
                "Swipe left or right to change lanes\nand to turn at arrows.\nSwipe up to jump, down to slide.\n\nTap to run", false);

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-autoplay") >= 0) StartDemo();
            StartCheck();
        }

        // Filled in by ScreenCheck.cs on a PC; on an iPhone these do nothing.
        partial void StartCheck();
        partial void AdjustSafeArea(ref Rect area);

        /// <summary>Keeps the words clear of the notch, Dynamic Island and home bar.</summary>
        private void FitHud()
        {
            Rect area = Screen.safeArea;
            AdjustSafeArea(ref area);
            _hud.FitScreen(area);
        }

        private static ulong NewSeed()
        {
            return (ulong)DateTime.UtcNow.Ticks;
        }

        private void Prepare(ulong seed)
        {
            _run = new Run(seed, _settings);
            _pilot = null;
            _courseView.Begin(_run.Course);
            _runnerView.Begin();
            _runnerView.Draw(_run, 1f, 1f);
            _unspent = 0f;
            _hud.Score(0);
            _hud.Danger(0f);
        }

        private void StartRunning()
        {
            _hud.Say("", "", true);
            _state = State.Running;
        }

        /// <summary>Lets the simulated player run a fixed course, for checking the game without hands.</summary>
        private void StartDemo()
        {
            Prepare(7);
            _pilot = new Pilot(_run, _settings, 0, 0);
            StartRunning();
        }

        private void Update()
        {
            FitHud();
            _swipes.Read();
            MeasureFrames();
            Advance(Time.unscaledDeltaTime);
        }

        private void Advance(float dt)
        {
            switch (_state)
            {
                case State.Title:
                case State.Paused:
                    if (_swipes.Tapped) StartRunning();
                    break;
                case State.Running:
                    AdvanceRun(dt);
                    break;
                case State.Ended:
                    _sinceEnd += dt;
                    _runnerView.Draw(_run, 1f, dt);
                    if (_swipes.Tapped && _sinceEnd > TapDelayAfterEnd)
                    {
                        Prepare(NewSeed());
                        StartRunning();
                    }
                    break;
            }
        }

        private void AdvanceRun(float dt)
        {
            for (int i = 0; i < _swipes.Swipes.Count; i++) _run.Input(_swipes.Swipes[i]);

            // After a hiccup, slow down briefly instead of leaping ahead.
            _unspent += Mathf.Min(dt, 0.1f);
            while (_unspent >= StepTime && _run.End == RunEnd.None)
            {
                _unspent -= StepTime;
                if (_pilot != null) _pilot.Think();
                _run.Step();
                _runnerView.Stepped(_run);
            }

            _courseView.Show(_run.PositionMm / 1000.0);
            _runnerView.Draw(_run, Mathf.Clamp01(_unspent / StepTime), dt);
            _hud.Score(_run.Score);
            _hud.Danger(_run.StumbleStepsLeft / (float)_settings.StumbleSteps);

            if (_run.End != RunEnd.None) FinishRun();
        }

        private void FinishRun()
        {
            _state = State.Ended;
            _sinceEnd = 0f;
            bool record = _pilot == null && _run.Score > _best;
            if (record)
            {
                _best = _run.Score;
                PlayerPrefs.SetInt(BestKey, _best);
                PlayerPrefs.Save();
            }
            _hud.Danger(0f);
            _hud.Say(_run.Score + " m",
                Reason(_run.End) + "\n" + (record ? "New best!" : "Best: " + _best + " m") + "\n\nTap to run again", false);
        }

        private static string Reason(RunEnd end)
        {
            switch (end)
            {
                case RunEnd.Crashed: return "Ran straight into it.";
                case RunEnd.FellInGap: return "Missed the jump.";
                case RunEnd.MissedTurn: return "Missed the turn.";
                default: return "Two stumbles. The cloud caught you.";
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused || _state != State.Running) return;
            _state = State.Paused;
            _hud.Say("Paused", "Tap to carry on", true);
        }

        /// <summary>Frames per second and slowest frame, refreshed once a second.</summary>
        private void MeasureFrames()
        {
            _frames++;
            _frameTime += Time.unscaledDeltaTime;
            _worstFrame = Mathf.Max(_worstFrame, Time.unscaledDeltaTime);
            if (_frameTime < 1f) return;
            _hud.Readout("Step 1 test build    " + Mathf.RoundToInt(_frames / _frameTime) + " fps    slowest "
                + Mathf.RoundToInt(_worstFrame * 1000f) + " ms    " + (_run.SpeedMmPerSec / 1000f).ToString("0.0") + " m/s");
            _frames = 0;
            _frameTime = 0f;
            _worstFrame = 0f;
        }
    }
}
