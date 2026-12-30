using System;
using Runner.Rules;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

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
        private const float WordsDelayAfterEnd = 1.0f;      // lets the ending play before words cover it
        private const string BestKey = "best-metres";
        private const string CloudName = "The Cloud";   // becomes a player's name once there is a leaderboard

        private Settings _settings;
        private SwipeReader _swipes;
        private PathMap _path;
        private CourseView _courseView;
        private RunnerView _runnerView;
        private Hud _hud;
        private Effects _effects;
        private SkyView _sky;
        private RainView _rain;
        private Transform _eye;
        private Sounds _sounds;
        private int _endScene;          // how much of the ending has been heard
        private Run _run;
        private Pilot _pilot;
        private State _state;
        private float _unspent;
        private float _sinceEnd;
        private bool _record;
        private string _endWords;       // waiting to be shown, or null
        private int _best;

        private int _frames;
        private float _frameTime, _worstFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            new GameObject("Game").AddComponent<GameRoot>();
        }

        private float _startUpMs;

        private void Awake()
        {
            float from = Time.realtimeSinceStartup;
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
            view.nearClipPlane = 0.2f;
            view.farClipPlane = 200f;

            // Smooth edges, HDR and shadows are set in Assets/Rendering/StormURP; fog, moon and Global Volume in the scene.
            view.allowHDR = true;
            view.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            DebugManager.instance.enableRuntimeUI = false;

            var shapes = new Shapes(transform);
            _effects = new Effects(transform, view);
            _sky = new SkyView(view);
            _rain = new RainView(_effects);
            _eye = view.transform;
            _path = new PathMap(_settings);
            _courseView = new CourseView(shapes, _path, _settings, _effects);
            _runnerView = new RunnerView(shapes, _path, _settings, view, transform, _effects);
            Phone.Prepare();
            _sounds = new Sounds(transform, view);
            _hud = new Hud(transform);
            _hud.Changed = _sounds.Click;

            Prepare(NewSeed(), true);
            _state = State.Title;
            _hud.ShowTitle(_settings.GameName.ToUpperInvariant());

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-autoplay") >= 0) StartDemo();
            _startUpMs = (Time.realtimeSinceStartup - from) * 1000f;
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

        private void Prepare(ulong seed, bool title = false)
        {
            _run = new Run(seed, _settings);
            _pilot = null;
            _endWords = null;
            _effects.Clear();
            _sounds.Begin();
            _endScene = 0;
            _courseView.Begin(_run.Course, seed);
            _runnerView.Begin(title);
            Scenery(0f);
            if (title) _runnerView.DrawTitle(0f);
            else _runnerView.Draw(_run, 1f, 1f);
            _unspent = 0f;
            _hud.Score(0);
            _hud.Danger(0f);
            _hud.Charge(0f);
        }

        private void StartRunning()
        {
            _hud.ShowRun();
            _hud.Charge(0f);
            _state = State.Running;
        }

        private void Resume()
        {
            _hud.ShowRun();
            _sounds.Pause(false);
            _state = State.Running;
        }

        /// <summary>A tap that was not meant for a button.</summary>
        private bool Tapped() { return _swipes.Tapped && !_hud.Tap(_swipes.TapAt); }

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
            Advance(EvenTime(Time.unscaledDeltaTime));
        }

        /// <summary>
        /// The phone shows pictures at an even pace, but reports their timing with small errors, which look like
        /// trembling. So times close to whole pictures are rounded, and what that leaves over is paid back later.
        /// </summary>
        private float EvenTime(float dt)
        {
            float pictures = Mathf.Round(dt * 60f);
            float even = pictures >= 1f && Mathf.Abs(dt * 60f - pictures) < 0.25f ? pictures / 60f : dt;
            _owed += dt - even;
            if (Mathf.Abs(_owed) > 0.012f) { even = Mathf.Max(0f, even + _owed); _owed = 0f; }
            return even;
        }

        private float _owed;

        /// <summary>Everything that moves whether or not the runner does.</summary>
        private void Scenery(float dt)
        {
            _effects.Begin(dt);
            _sky.Animate(_runnerView.CameraYaw, dt, Choices.Calm);
            _courseView.Animate(_run.PositionMm / 1000.0, Time.unscaledTime, dt);
            _rain.Animate(_eye, dt, Choices.Calm);
        }

        private void Advance(float dt)
        {
            if (_state != State.Paused) Scenery(dt);
            _hud.Animate(dt);
            Listen(dt);
            switch (_state)
            {
                case State.Title:
                    _runnerView.DrawTitle(dt);
                    if (Tapped()) { _sounds.Play("start"); StartRunning(); }
                    break;
                case State.Paused:
                    if (Tapped()) Resume();
                    break;
                case State.Running:
                    AdvanceRun(dt);
                    break;
                case State.Ended:
                    _sinceEnd += Mathf.Min(dt, 0.1f);
                    HearEnding();
                    if (_endWords != null && _sinceEnd > WordsDelayAfterEnd)
                    {
                        _hud.ShowEnd(_run.Score, Reason(_run.End), _endWords, _record ? "New best!" : "Best: " + _best + " m", _record);
                        _endWords = null;
                    }
                    _runnerView.Draw(_run, 1f, dt);
                    if (_sinceEnd > TapDelayAfterEnd && Tapped())
                    {
                        Prepare(NewSeed());
                        StartRunning();
                    }
                    break;
            }
        }

        /// <summary>Sets how loud each layer of music and the bolt should be right now.</summary>
        private void Listen(float dt)
        {
            bool running = _state == State.Running;
            float danger = running ? Mathf.Max(_run.StumbleStepsLeft / (float)_settings.StumbleSteps, 1f - _run.StepNumber / 240f) : 0f;
            float speed = Mathf.InverseLerp(_settings.StartSpeed, _settings.TopSpeed, _run.SpeedMmPerSec);
            _sounds.Mix(running ? 1f : _state == State.Ended ? 0.45f : 0.75f, danger > 0f ? 0.55f + 0.45f * danger : 0f, running && _run.Gliding ? 1f : 0f,
                running ? RunnerView.ChargeShown(_run, _settings) : -1f, running ? 0.3f + speed : 0f, dt);
        }

        /// <summary>The cloud takes its bolt back, laughs, and only then is a new record celebrated.</summary>
        private void HearEnding()
        {
            if (_endScene == 0 && _sinceEnd > 0.35f) { _endScene = 1; _sounds.Play("snatch", 0.9f); }
            if (_endScene == 1 && _sinceEnd > 0.8f) { _endScene = 2; _sounds.Play("gloat"); }
            if (_endScene == 2 && _record && _sinceEnd > 1.9f) { _endScene = 3; _sounds.Play("best", 0.8f); Phone.Vibrate(Tap.Success); }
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
                React(_run.Events);
                _sounds.React(_run.Events);
            }

            _courseView.Show(_run.PositionMm / 1000.0);
            if (_run.BoltIsFull && !_hud.Popping) _hud.Pop("Jump to glide!", 1f);
            _hud.Charge(RunnerView.ChargeShown(_run, _settings));
            _runnerView.Draw(_run, Mathf.Clamp01(_unspent / StepTime), dt);
            if (_runnerView.FootDown) { _runnerView.FootDown = false; _sounds.Footstep(_run.SpeedMmPerSec / 1000f); }
            _hud.Score(_run.Score);
            _hud.Danger(_run.StumbleStepsLeft / (float)_settings.StumbleSteps);

            if (_run.End != RunEnd.None) FinishRun();
        }

        private void React(StepEvents e)
        {
            if ((e & StepEvents.GlideStarted) != 0)
            {
                _courseView.GlideStarted(_run.Glide);
                _hud.Pop("", 0f);
            }
            // A bolt that was already full gains nothing, so don't promise a number.
            bool gained = !_run.BoltIsFull || (e & StepEvents.BoltFull) != 0;
            if ((e & StepEvents.NearMiss) != 0) _hud.Pop("Near miss!" + (gained ? "  +" + _settings.NearMissCharge : ""), 0.9f);
            if ((e & StepEvents.PerfectTurn) != 0) _hud.Pop("Perfect turn!" + (gained ? "  +" + _settings.PerfectTurnCharge : ""), 0.9f);
            if ((e & StepEvents.RingTaken) != 0) _hud.Pop("+" + _settings.RingBonusMetres + " m", 0.45f);
            if ((e & StepEvents.BoltFull) != 0) _hud.Pop("Bolt full! Jump to glide", 2.5f);
        }

        private void FinishRun()
        {
            _state = State.Ended;
            _sounds.Ended(_run.End);
            _sinceEnd = 0f;
            bool record = _pilot == null && _run.Score > _best;
            if (record)
            {
                _best = _run.Score;
                PlayerPrefs.SetInt(BestKey, _best);
                PlayerPrefs.Save();
            }
            _hud.Danger(0f);
            _hud.Charge(-1f);
            _hud.Pop("", 0f);
            _record = record;
            _endWords = CloudName + ": " + Taunt(_run);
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

        /// <summary>What the cloud says as it takes its bolt back.</summary>
        private static string Taunt(Run run)
        {
            string[] lines;
            switch (run.End)
            {
                case RunEnd.Crashed: lines = new[] { "Solid effort. Solid wall.", "I go around those.", "That looked very stationary." }; break;
                case RunEnd.FellInGap: lines = new[] { "I float. You don't.", "Mind the everything.", "Islands have edges." }; break;
                case RunEnd.MissedTurn: lines = new[] { "The arrows were a hint.", "Bold choice, straight on.", "Left, right... or down." }; break;
                default: lines = new[] { "Mine. Mine, mine, mine.", "Hug your own lightning.", "Tag. You're bolt-less." }; break;
            }
            return lines[run.StepNumber % lines.Length];
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused || _state != State.Running) return;
            _state = State.Paused;
            _hud.ShowPause();
            _sounds.Pause(true);
        }

        /// <summary>Frames per second and slowest frame, refreshed once a second.</summary>
        private void MeasureFrames()
        {
            _frames++;
            _frameTime += Time.unscaledDeltaTime;
            _worstFrame = Mathf.Max(_worstFrame, Time.unscaledDeltaTime);
            if (_frameTime < 1f) return;
            _hud.Readout("Storm test build    " + Mathf.RoundToInt(_frames / _frameTime) + " fps    slowest "
                + Mathf.RoundToInt(_worstFrame * 1000f) + " ms    " + (_run.SpeedMmPerSec / 1000f).ToString("0.0") + " m/s");
            _frames = 0;
            _frameTime = 0f;
            _worstFrame = 0f;
        }
    }
}
