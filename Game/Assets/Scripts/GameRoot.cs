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
        private const string PlainCloud = "The Cloud";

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
        private int _toBeat;            // the best before this run, or 0
        private bool _beaten, _passedBest, _resting;
        private string _endWords;       // waiting to be shown, or null
        private bool _endGift;          // they tell of something new in the stash
        private Bests _bests;
        private Online _online;
        private string _cloudName = PlainCloud;     // on the weekly course the name of the player ranked just below; only for show
        private int _toldRank;          // the state of the ranks that the end card has shown
        private Shapes _shapes;
        private Goals _goals;
        private Lesson _lesson;         // the lesson this run began with, or null
        private bool _lessonDone;
        private int _reachedBefore;     // goals reached before this run
        private float _backIn;          // seconds of countdown left before a paused run goes on
        private const float CountEach = 0.45f;
        private long _week = Practice;  // the week whose course this run is on
        private const long Practice = long.MinValue;
        private Func<long> _clock = () => (DateTime.UtcNow.Ticks - UnixTicks) / TimeSpan.TicksPerMillisecond;
        private const long UnixTicks = 621355968000000000L;     // 1 January 1970
        private long _minuteShown = -1;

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
            bool remember = Array.IndexOf(Environment.GetCommandLineArgs(), "-check") < 0;
            _bests = new Bests(_settings, remember);
            string address = Resources.Load<TextAsset>("Server").text;
            AdjustServer(ref address);
            _online = new Online(_settings, remember, address, () => _clock());
            _goals = new Goals(remember);
            if (!remember) Looks.Forget();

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

            var shapes = _shapes = new Shapes(transform);
            _effects = new Effects(transform, view);
            _sky = new SkyView(view);
            _rain = new RainView(_effects);
            _eye = view.transform;
            _path = new PathMap(_settings);
            _courseView = new CourseView(shapes, _path, _settings, _effects);
            _runnerView = new RunnerView(shapes, _path, _settings, view, transform, _effects);
            Phone.Prepare();
            _sounds = new Sounds(transform, view);
            _hud = new Hud(transform, _online);
            _hud.Changed = _sounds.Click;
            _hud.Switched = Switch;
            _hud.Paused = Pause;
            _hud.GoneHome = GoHome;
            _hud.Skipped = SkipLesson;
            _hud.Lessoned = () => { _sounds.Play("start"); StartLesson(_state == State.Title); };
            _hud.Dressed = kind => { _runnerView.Wear(); _runnerView.ShowWing = kind == Looks.Wing; };

            ShowTitle();

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-autoplay") >= 0) StartDemo();
            _startUpMs = (Time.realtimeSinceStartup - from) * 1000f;
            StartCheck();
        }

        // Filled in by ScreenCheck.cs on a PC; on an iPhone these do nothing.
        partial void StartCheck();
        partial void AdjustSafeArea(ref Rect area);
        partial void AdjustServer(ref string address);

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

        private void Prepare(ulong seed, bool title = false, Lesson lesson = null)
        {
            _lesson = lesson;
            _lessonDone = false;
            _backIn = 0f;
            _run = lesson != null ? lesson.Begin(seed) : new Run(seed, _settings);
            _pilot = null;
            _endWords = null;
            _effects.Clear();
            _sounds.Begin();
            _endScene = 0;
            _courseView.Begin(_run.Course, seed, title);
            _runnerView.Begin(title);
            Scenery(0f);
            if (title) _runnerView.DrawTitle(0f);
            else _runnerView.Draw(_run, 1f, 1f);
            _unspent = 0f;
            _hud.Score(0);
            _hud.Danger(0f);
            _hud.Charge(0f);
        }

        // ------------------------------------------------ weekly course and practice

        private bool Practising { get { return _week == Practice; } }

        /// <summary>The time, set right by the server's clock once it has been heard from.</summary>
        private long Now { get { return _clock() + _online.ClockError; } }

        /// <summary>The first screen, set on this week's course.</summary>
        private void ShowTitle()
        {
            _week = Weekly.WeekAt(Now);
            Prepare(_online.SeedOf(_week), true);
            _state = State.Title;
            _online.Refresh();
            _goals.Renew();
            _hud.ShowGoals(_goals);
            _hud.ShowTitle(_settings.GameName.ToUpperInvariant());
            _minuteShown = -1;
            TellWeek();
        }

        /// <summary>Keeps the title's best run and time left up to date, also when the phone slept over the change.</summary>
        private void TellWeek()
        {
            long now = Now, minute = now / 60000;
            if (minute == _minuteShown) return;
            _minuteShown = minute;
            long week = Weekly.WeekAt(now);
            _hud.Week(_bests.Week(week, _online.SeedOf(week)), TimeLeft(Weekly.StartsAt(week + 1) - now));
        }

        /// <summary>Rounded down, so nobody is promised more time than there is.</summary>
        private static string TimeLeft(long ms)
        {
            long minutes = ms / 60000, hours = minutes / 60, days = hours / 24;
            if (days > 0) return days + (days == 1 ? " day" : " days");
            if (hours > 0) return hours + (hours == 1 ? " hour" : " hours");
            return minutes > 1 ? minutes + " minutes" : "a minute";
        }

        /// <summary>A run on this week's course. The week is read again each time, so Monday's course starts at once.</summary>
        private void StartWeekly(bool fromTitle)
        {
            long week = Weekly.WeekAt(Now);
            ulong seed = _online.SeedOf(week);
            // The title already stands on this week's course, unless it has just changed.
            if (!fromTitle || week != _week || _run.Seed != seed) Prepare(seed, fromTitle);
            _week = week;
            StartRunning();
            _hud.Pop(_online.On && !_online.Knows(week) ? _online.Outdated ? "Old version: not ranked" : "Offline: not ranked" : _online.Below != null ? _online.Below + " is after you!"
                : _bests.Week(week, seed) == 0 ? "New weekly course!" : "Weekly course", 1.5f);
        }

        private void StartPractice(bool fromTitle)
        {
            _week = Practice;
            Prepare(NewSeed(), fromTitle);
            StartRunning();
            _hud.Pop("Practice", 1.5f);
        }

        /// <summary>The first run, which teaches one move at a time. It counts for nothing, and a weekly run follows.</summary>
        private void StartLesson(bool fromTitle)
        {
            _sounds.Pause(false);
            _week = Weekly.WeekAt(Now);
            Prepare(NewSeed(), fromTitle, new Lesson(_settings));
            StartRunning();
        }

        private void SkipLesson()
        {
            Choices.Learned = true;
            _sounds.Click();
            StartWeekly(false);
        }

        private struct Advice { public string Words, Why; public Vector2 Way; }

        // In the order of Lesson.Step.
        private static readonly Advice[] Lines =
        {
            new Advice { Words = "Swipe right", Why = "Red blocks the way. Go around.", Way = Vector2.right },
            new Advice { Words = "Swipe left", Why = "And back again.", Way = Vector2.left },
            new Advice { Words = "Swipe up", Why = "Low and yellow: jump over it.", Way = Vector2.up },
            new Advice { Words = "Swipe down", Why = "High and blue: slide under it.", Way = Vector2.down },
            new Advice { Words = "Swipe up", Why = "Jump over gaps too.", Way = Vector2.up },
            new Advice { Words = "Swipe right", Why = "Arrows mean a turn. Go with them.", Way = Vector2.right },
            new Advice { Words = "Swipe left", Why = "Lightning strikes the rings. Get out!", Way = Vector2.left },
            new Advice { Words = "Swipe up", Why = "Sparks filled your bolt. Take off!", Way = Vector2.up }
        };

        /// <summary>Shows the lesson's advice, and slows time down while a swipe is waited for. Returns the pace, 0 to 1.</summary>
        private float Teach()
        {
            for (int i = 0; i < _swipes.Swipes.Count && !_lesson.Over; i++)
                if (_lesson.Offer(_swipes.Swipes[i], _run)) _sounds.Click();
            if (_lesson.Over)
            {
                if (_run.Gliding && _run.GlideTick > 12 && _run.GlideTick < _settings.GlideSteps - 60)
                    _hud.Hint("Steer!", "Swipe left and right to fly through the rings.", Vector2.zero);
                else _hud.Hint(null, null, Vector2.zero);
                if (_run.Glide != null && !_run.Gliding && !_lessonDone)
                {
                    _lessonDone = Choices.Learned = true;
                    _hud.ShowRun();
                    _hud.Pop("You've got it. Run!", 2.4f);
                    _sounds.Play("perfect");
                }
                return 1f;
            }
            if (!_lesson.Advising(_run) || _lesson.Swiped) { _hud.Hint(null, null, Vector2.zero); return 1f; }
            Advice advice = Lines[(int)_lesson.Next.Step];
            _hud.Hint(advice.Words, advice.Why, advice.Way);
            float left = (_lesson.Next.AtMm - _run.PositionMm) / 1000f;
            return Mathf.Clamp(left / 9f, 0.12f, 1f);
        }

        /// <summary>The button that starts the other kind of run.</summary>
        private void Switch()
        {
            bool title = _state == State.Title;
            if (title) _sounds.Play("start");
            if (Practising) StartWeekly(title); else StartPractice(title);
        }

        private void StartRunning()
        {
            _hud.ShowRun(_lesson != null);
            _courseView.Posing = false;
            _goals.Renew();
            _cloudName = Practising || _lesson != null || _online.Below == null ? PlainCloud : _online.Below;
            _reachedBefore = _goals.Reached;
            _toBeat = _lesson != null ? 0 : Practising ? _bests.Practice : _bests.Week(_week, _run.Seed);
            _beaten = _passedBest = _resting = false;
            _place = 0;
            _courseView.MarkBest(Practising || _lesson != null ? 0 : _bests.WeekPlace(_week, _run.Seed));
            _hud.Charge(0f);
            _state = State.Running;
        }

        private void Pause()
        {
            if (_state != State.Running && !(_state == State.Paused && _backIn > 0f)) return;
            _state = State.Paused;
            _backIn = 0f;
            if (Counting) _goals.Keep();
            _hud.ShowGoals(_goals);
            _hud.ShowPause();
            _sounds.Pause(true);
        }

        /// <summary>From the end of a run, or giving up a paused one. What was reached still counts.</summary>
        private void GoHome()
        {
            if (_state == State.Paused && Counting) SaveBest();
            _sounds.Pause(false);
            ShowTitle();
        }

        /// <summary>Lessons and simulated players win nothing.</summary>
        private bool Counting { get { return _pilot == null && _lesson == null; } }

        private bool SaveBest()
        {
            if (Practising) return _bests.TryPractice(_run.Score);
            _online.RunOver(_week, _run, _settings);
            return _bests.TryWeek(_week, _run.Seed, _run.Score, _run.Metres);
        }

        private void Resume()
        {
            _backIn = 0f;
            _hud.ShowRun(_lesson != null && !_lessonDone);
            _sounds.Pause(false);
            _state = State.Running;
        }

        /// <summary>A tap that was not meant for a button.</summary>
        private bool Tapped() { return _swipes.Tapped && !_hud.Tap(_swipes.TapAt); }

        /// <summary>Lets the simulated player run a fixed course, for checking the game without hands.</summary>
        private void StartDemo()
        {
            _week = Practice;
            Prepare(7);
            _pilot = new Pilot(_run, _settings, 0, 0);
            StartRunning();
        }

        private void Update()
        {
            FitHud();
            _online.Tick();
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
            _sky.Travel(_run.PositionMm, _settings);
            _sky.Animate(_runnerView.CameraYaw, dt, Choices.Calm);
            _courseView.Dangers.Speed = _run.SpeedMmPerSec / 1000f;
            _courseView.Dangers.Source = _runnerView.CloudAt + Vector3.down * 1.6f;
            _courseView.Dangers.Flying = _run.Gliding || _run.End != RunEnd.None;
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
                    if (!_online.Knows(Weekly.WeekAt(Now))) _online.Refresh();
                    // The server has just said which course this week has.
                    if (_online.On && _run.Seed != _online.SeedOf(Weekly.WeekAt(Now)) && !_hud.RanksOpen && !_hud.StashOpen && !_hud.SettingsOpen) ShowTitle();
                    TellWeek();
                    Leaf();
                    if (Tapped()) { _sounds.Play("start"); if (Choices.Learned) StartWeekly(true); else StartLesson(true); }
                    break;
                case State.Paused:
                    if (_backIn > 0f)
                    {
                        // 3, 2, 1, so nobody is thrown straight into an obstacle.
                        if (_swipes.Tapped && _hud.Tap(_swipes.TapAt)) break;
                        _backIn -= Mathf.Min(dt, 0.1f);
                        if (_backIn <= 0f) Resume();
                        else _hud.Countdown(Mathf.CeilToInt(_backIn / CountEach));
                    }
                    else if (Tapped()) { _sounds.Click(); _backIn = 3f * CountEach; _hud.Countdown(3); }
                    break;
                case State.Running:
                    if (_swipes.Tapped && _hud.Tap(_swipes.TapAt)) break;
                    AdvanceRun(dt);
                    break;
                case State.Ended:
                    _sinceEnd += Mathf.Min(dt, 0.1f);
                    HearEnding();
                    if (_endWords != null && _sinceEnd > WordsDelayAfterEnd)
                    {
                        _hud.ShowEnd(_run.Score, Reason(_run), _endGift ? "New in your stash" : _cloudName, _endWords, _endGift, BestWords(), _record, Practising ? "Weekly course" : "Practice", _toBeat);
                        _endWords = null;
                        _toldRank = -1;
                    }
                    if (_endWords == null) TellRank();
                    // The week may change while this card is open, and the next run starts from here.
                    if (!_online.Knows(Weekly.WeekAt(Now))) _online.Refresh();
                    Leaf();
                    _runnerView.Draw(_run, 1f, dt);
                    if (_sinceEnd > TapDelayAfterEnd && Tapped())
                    {
                        if (Practising) StartPractice(false); else StartWeekly(false);
                    }
                    break;
            }
        }

        /// <summary>A swipe up or down leafs through the ranks.</summary>
        private void Leaf()
        {
            for (int i = 0; i < _swipes.Swipes.Count; i++)
                if (_swipes.Swipes[i] == Swipe.Up) _hud.Leaf(1); else if (_swipes.Swipes[i] == Swipe.Down) _hud.Leaf(-1);
        }

        /// <summary>The rank arrives a moment after the end of a run, or not at all.</summary>
        private void TellRank()
        {
            if (!_online.On || Practising || _lesson != null || !_record || _toldRank == _online.Version) return;
            _toldRank = _online.Version;
            if (!_online.Knows(_week)) _hud.EndBest(_online.Outdated ? "New best! Update the game to be ranked." : "New best! Offline, so not ranked.");
            else if (!_online.SignedIn) _hud.EndBest("New best this week! See Ranks to join.");
            else if (_online.Score == _run.Score && _online.Rank > 0) _hud.EndBest("New best this week! Rank " + _online.Rank);
        }

        /// <summary>Sets how loud each layer of music and the bolt should be right now.</summary>
        private void Listen(float dt)
        {
            bool running = _state == State.Running;
            float danger = running ? Mathf.Max(_run.StumbleStepsLeft / (float)_settings.StumbleSteps, 1f - _run.StepNumber / 240f) : 0f;
            float speed = Mathf.InverseLerp(_settings.StartSpeed, _settings.TopSpeed, _run.SpeedMmPerSec);
            _sounds.Mix(running ? (_resting ? 0.5f : 1f) : _state == State.Ended ? 0.45f : 0.75f, danger > 0f ? 0.55f + 0.45f * danger : 0f, running && _run.Gliding ? 1f : 0f,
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
            bool taught = _lesson != null && !_lesson.Over;
            if (_lesson != null) dt *= Teach();
            if (!taught) for (int i = 0; i < _swipes.Swipes.Count; i++) _run.Input(_swipes.Swipes[i]);

            // After a hiccup, slow down briefly instead of leaping ahead.
            _unspent += Mathf.Min(dt, 0.1f);
            while (_unspent >= StepTime && _run.End == RunEnd.None)
            {
                if (_lesson != null && !_lesson.MayStep(_run)) { _unspent = 0f; dt = 0.0001f; break; }
                _unspent -= StepTime;
                if (_pilot != null) _pilot.Think();
                _run.Step();
                _runnerView.Stepped(_run);
                React(_run.Events);
                _sounds.React(_run.Events);
                if (Counting) WatchGoals();
            }

            _courseView.Show(_run.PositionMm / 1000.0);
            if (_courseView.Dangers.Thunder) _sounds.Play("thunder", 0.75f, 0.92f + 0.05f * (_run.NextRowIndex % 4));
            WatchPlace();
            WatchBest();
            WatchRest();
            // Waiting pays until the rings are worth the most, so only then is there no reason not to jump.
            if (_run.RingWorth == 3 && !_run.InAir && !_hud.Popping) _hud.Pop("Jump to glide!", 1f);
            _hud.RingWorth(_run.BoltIsFull ? _run.RingWorth : _run.Gliding ? _run.Glide.RingWorth : 0);
            _hud.Charge(RunnerView.ChargeShown(_run, _settings));
            _runnerView.Draw(_run, Mathf.Clamp01(_unspent / StepTime), dt);
            if (_runnerView.FootDown) { _runnerView.FootDown = false; _sounds.Footstep(_run.SpeedMmPerSec / 1000f); }
            _hud.Score(_run.Score);
            _hud.Danger(_run.StumbleStepsLeft / (float)_settings.StumbleSteps);

            if (_run.End != RunEnd.None) FinishRun();
        }

        private void WatchGoals()
        {
            for (int reached = _goals.Watch(_run, _settings); reached >= 0; reached = _goals.Watch(_run, _settings))
            {
                _hud.Banner("Goal! " + _goals.Words(reached));
                _sounds.Play("best", 0.5f, 1.25f);
                Phone.Vibrate(Tap.Success);
            }
        }

        private void React(StepEvents e)
        {
            if ((e & StepEvents.GlideStarted) != 0)
            {
                _courseView.GlideStarted(_run.Glide);
                _hud.Pop("", 0f);
            }
            // A bolt that was already full gains nothing, so don't promise a number.
            bool gained = _run.Charge < _settings.TripleRingsAt || (e & StepEvents.RingsRaised) != 0;
            if ((e & StepEvents.NearMiss) != 0) _hud.Pop("Near miss!" + (gained ? "  +" + _settings.NearMissCharge : ""), 0.9f);
            if ((e & StepEvents.PerfectTurn) != 0) _hud.Pop("Perfect turn!" + (gained ? "  +" + _settings.PerfectTurnCharge : ""), 0.9f);
            if ((e & StepEvents.RingTaken) != 0) _hud.Pop("+" + _settings.RingBonusMetres * _run.Glide.RingWorth + " m", 0.45f);
            if ((e & StepEvents.BigSparkTaken) != 0) _hud.Pop("Big spark!  +" + _settings.BigSparkCharge, 1.1f);
            if ((e & StepEvents.BoltFull) != 0) _hud.Pop("Bolt full! Jump or wait", 2.2f);
            if ((e & StepEvents.RingsRaised) != 0) _hud.Pop(_run.RingWorth == 3 ? "Rings x3! Jump now!" : "Rings x2! Jump or wait", 1.8f);
            if ((e & StepEvents.AttackStarted) != 0) { _hud.Warn("The cloud attacks!"); _sounds.Play("grumble", 1f, 0.8f); Phone.Vibrate(Tap.Heavy); }
            if ((e & StepEvents.AttackSurvived) != 0) { _hud.Pop("All dodged!" + (gained ? "  +" + _settings.AttackCharge : ""), 1.6f); _sounds.Play("perfect"); Phone.Vibrate(Tap.Success); }
            if ((e & StepEvents.ChargeSpilled) != 0) _hud.Pop("Extra charge spilled!", 1.6f);
        }

        private void FinishRun()
        {
            _state = State.Ended;
            _sounds.Ended(_run.End);
            _sinceEnd = 0f;
            // A run counts for the week it started in, even if it ends after the change.
            bool record = Counting && SaveBest();
            _goals.Bank();
            _hud.ShowGoals(_goals);
            _hud.RunOver();
            _hud.Danger(0f);
            _hud.Charge(-1f);
            _hud.Pop("", 0f);
            _record = record;
            string opened = Looks.Opened(_reachedBefore, _goals.Reached);
            _endGift = opened != null;
            _endWords = _endGift ? opened + "!" : Taunt(_run);
        }

        private string BestWords()
        {
            if (_lesson != null) return "Now try this week's course!";
            if (Practising) return _record ? "New practice best!" : "Practice best: " + _bests.Practice + " m";
            return _record ? "New best this week!" : "Best this week: " + _bests.Week(_week, _run.Seed) + " m";
        }

        /// <summary>Tells the player when they pass where their best run ended, and when they beat it.</summary>
        private void WatchBest()
        {
            if (_toBeat <= 0 || _beaten) return;
            if (_run.Score > _toBeat)
            {
                _beaten = true;
                _hud.Pop("New best!", 1.2f);
                _sounds.Play("perfect", 0.8f);
            }
            else if (!Practising && !_passedBest && _run.Metres > _bests.WeekPlace(_week, _run.Seed))
            {
                _passedBest = true;
                _hud.Pop("Your best ended here", 1.2f);
            }
        }

        /// <summary>Each wave ends in a short rest with softer music. The cloud's grumble says that it is over.</summary>
        private void WatchRest()
        {
            bool rest = _settings.RestAt(_run.PositionMm);
            if (_resting && !rest) _sounds.Play("grumble", 0.55f);
            _resting = rest;
        }

        private static readonly string[] PlaceNames = { "Lantern Cliffs", "Windmill Reach", "Airship Graveyard", "Heart of the Storm" };
        private int _place;

        /// <summary>Says where you are when you reach a new place.</summary>
        private void WatchPlace()
        {
            int place = _settings.PlaceAt(_run.PositionMm);
            if (place == _place) return;
            _place = place;
            _hud.Pop(PlaceNames[place], 2.2f);
            _sounds.Play("full", 0.6f, 0.75f);
        }

        /// <summary>What the runner hit, if that is how the run ended.</summary>
        private Danger Hit(Run run)
        {
            Row row = run.Course[run.NextRowIndex];
            if (row.Danger != Danger.Strike && row.Danger != Danger.Cargo) return row.Danger;
            // Only the blocked lanes hold the lightning or the cargo; beside them stands something ordinary.
            int half = _settings.LaneWidthMm / 2, slot = run.SideMm < -half ? 0 : run.SideMm > half ? 2 : 1;
            return row.Hazards[slot] == Hazard.Low || row.Hazards[slot] == Hazard.High ? Danger.Usual : row.Danger;
        }

        private string Reason(Run run)
        {
            switch (run.End)
            {
                case RunEnd.Crashed:
                    switch (Hit(run))
                    {
                        case Danger.Strike: return "Struck by lightning.";
                        case Danger.Gust: return "Hit a wall of lightning.";
                        case Danger.Sail: return "Swatted by a windmill.";
                        case Danger.Cargo: return "Met some runaway cargo.";
                        default: return "Ran straight into it.";
                    }
                case RunEnd.FellInGap: return "Missed the jump.";
                case RunEnd.MissedTurn: return "Missed the turn.";
                default: return "Two stumbles. " + _cloudName + " caught you.";
            }
        }

        /// <summary>What the cloud says as it takes its bolt back.</summary>
        private string Taunt(Run run)
        {
            string[] lines;
            switch (run.End)
            {
                case RunEnd.Crashed when Hit(run) == Danger.Strike || Hit(run) == Danger.Gust: lines = new[] { "Told you to look up.", "I aimed for the other one.", "Special delivery." }; break;
                case RunEnd.Crashed: lines = new[] { "Solid effort. Solid wall.", "I go around those.", "That looked very stationary." }; break;
                case RunEnd.FellInGap: lines = new[] { "I float. You don't.", "Mind the everything.", "Islands have edges." }; break;
                case RunEnd.MissedTurn: lines = new[] { "The arrows were a hint.", "Bold choice, straight on.", "Left, right... or down." }; break;
                default: lines = new[] { "Mine. Mine, mine, mine.", "Hug your own lightning.", "Tag. You're bolt-less." }; break;
            }
            return lines[run.StepNumber % lines.Length];
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Pause();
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
