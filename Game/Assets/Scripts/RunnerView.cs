using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>Places the thief, the bolt, the kite wing, the cloud and the camera.</summary>
    public sealed class RunnerView
    {
        private const float TitleSwing = 0.75f;     // seconds the camera takes from the title view to behind the runner

        private readonly Settings _s;
        private readonly PathMap _path;
        private readonly Camera _camera;
        private readonly Effects _effects;
        private readonly Transform _hero;
        private readonly HeroView _figure;
        private readonly StolenBolt _bolt;
        private readonly Transform _root;
        private readonly Transform _wing;
        private readonly CloudView _cloud;

        // Rules positions before and after the latest step, to draw smoothly in between.
        private double _fromMetres, _toMetres, _lastMetres;
        private float _toSide, _fromHeight, _toHeight;

        private float _cameraYaw, _cameraYawSpeed, _cameraSide, _cameraSideSpeed;
        // Lane changes are drawn as one smooth sweep, easing in and out, from wherever the thief is.
        private float _laneFrom, _laneFromSpeed, _laneTo, _laneTime = 1f, _sideSpeed;
        private const float Sweep = 0.23f;
        private float _cross, _crossSpeed;          // turning towards the new lane
        private float _lift, _liftSpeed;            // how high the camera follows a jump
        private float _bank, _bankSpeed;            // leaning into corners and lane changes
        private float _face, _faceSpeed;            // where the thief looks, softened at the ends of a bend
        private float _dip, _dipSpeed;              // the camera gives a little on landing
        private float _tilt, _tiltSpeed, _wide, _wideSpeed;     // camera roll, and a wider view at speed
        private float _title;           // 1 = title view, 0 = behind the runner
        private float _shake;
        private bool _turnWasReady;
        private Vector3 _lateTurnOffset;
        private float _glide;           // 0 = on the ground, 1 = fully in the air
        private float _roll;
        private float _wobble;
        private float _low;             // 1 = sliding
        private float _endTime;
        private float _tick;
        private bool _footWasUp;
        private Vector3 _place;         // where the runner was last drawn
        private float _yaw;

        /// <summary>Set when a foot lands. Whoever plays the sound clears it.</summary>
        public bool FootDown;

        /// <summary>How lively the bolt is on the title screen.</summary>
        public float TitleCharge = 0.4f;

        /// <summary>How far left or right the thief is drawn, in metres. For the motion check.</summary>
        public float DrawnSide { get; private set; }

        public float CameraYaw { get { return _camera.transform.localEulerAngles.y; } }

        public RunnerView(Shapes shapes, PathMap path, Settings settings, Camera camera, Transform root, Effects effects)
        {
            _s = settings;
            _path = path;
            _camera = camera;
            _effects = effects;

            _hero = new GameObject("Hero").transform;
            _hero.SetParent(root, false);
            _figure = new HeroView(shapes, _hero);
            _root = root;
            _bolt = Object.Instantiate(Resources.Load<StolenBolt>("StolenBolt"), _figure.Hand, false);     // once, at start-up
            _wing = shapes.Part(null, _hero, Vector3.zero, shapes.Fabric);
            _cloud = new CloudView(shapes, root, effects);
            Wear();
        }

        private Color _glow = Shapes.Bolt, _burst = new Color(1.0f, 2.0f, 4.0f, 0f);
        private int _wingWorn = -1;

        /// <summary>Puts on the chosen looks. Never during a run: it makes a new wing.</summary>
        public void Wear()
        {
            Looks.Look bolt = Looks.Get(Looks.Bolt, Looks.Chosen(Looks.Bolt)), outfit = Looks.Get(Looks.Outfit, Looks.Chosen(Looks.Outfit));
            _bolt.Wear(bolt.Main, bolt.Second);
            _glow = bolt.Second;
            _burst = new Color(0.8f + 3.2f * bolt.Main.linear.r, 0.8f + 2.8f * bolt.Main.linear.g, 0.8f + 3.2f * bolt.Main.linear.b, 0f);
            _figure.Wear(outfit.Main, outfit.Second);
            int wing = Looks.Chosen(Looks.Wing);
            if (wing == _wingWorn) return;
            _wingWorn = wing;
            var filter = _wing.GetComponent<MeshFilter>();
            if (filter.sharedMesh != null) Object.Destroy(filter.sharedMesh);
            filter.sharedMesh = WingMesh(Looks.Get(Looks.Wing, wing).Main, Looks.Get(Looks.Wing, wing).Second);
        }

        /// <summary>Opens the wing on the title screen, to show what it looks like.</summary>
        public bool ShowWing;
        private float _shown;

        /// <summary>A patched sailcloth wing on bent ribs, which opens for a glide.</summary>
        private static Mesh WingMesh(Color red, Color cream)
        {
            Color rib = new Color(0.17f, 0.13f, 0.10f);
            var s = new Sculpt();
            for (int side = -1; side <= 1; side += 2)
            {
                s.At(0f, 0f, 0f);
                int way = side;
                // a = from the spine to the tip, b = from the front to the back.
                System.Func<float, float, Vector3> cloth = (a, b) =>
                {
                    float between = Mathf.Abs(Mathf.Sin(a * 3f * Mathf.PI));
                    float front = 0.80f - 0.12f * a - 0.95f * a * a, back = -0.66f + 0.20f * between + 0.10f * a;
                    return new Vector3(way * 1.9f * a, 0.40f * a - 0.10f * a * a + Mathf.Sin(b * Mathf.PI) * (0.07f + 0.09f * between), Mathf.Lerp(front, back, b));
                };
                s.Stuff(Sculpt.Of.Cloth);
                for (int panel = 0; panel < 3; panel++)
                {
                    float from = panel / 3f;
                    System.Func<float, float, Vector3> piece = (a, b) => cloth(from + a / 3f, b);
                    s.Paint(panel == 1 ? cream : red).Sheet(5, 5, piece, (a, b) => Vector3.up).Sheet(5, 5, piece, (a, b) => Vector3.down);
                }
                s.Stuff(Sculpt.Of.Boards).Paint(rib);
                for (int k = 0; k <= 3; k++)
                    for (int i = 0; i < 4; i++) Rod(s, cloth(k / 3f, i / 4f), cloth(k / 3f, (i + 1) / 4f), 0.045f);
                for (int i = 0; i < 6; i++) Rod(s, cloth(i / 6f, 0f), cloth((i + 1) / 6f, 0f), 0.06f);
            }
            return s.At(0f, 0f, 0f).Done("wing");
        }

        private static void Rod(Sculpt s, Vector3 from, Vector3 to, float thick)
        {
            s.Place = Matrix4x4.TRS(from, Quaternion.LookRotation(to - from), Vector3.one);
            float length = (to - from).magnitude;
            s.Box(0f, 0f, length / 2f, thick, thick, length + 0.02f);
        }

        public void Begin(bool title)
        {
            _fromMetres = _toMetres = _lastMetres = 0;
            _toSide = _fromHeight = _toHeight = 0f;
            _cameraYaw = _cameraYawSpeed = _cameraSide = _cameraSideSpeed = 0f;
            _title = title ? 1f : 0f;
            _laneFrom = _laneTo = _laneFromSpeed = _sideSpeed = _bank = _bankSpeed = _face = _faceSpeed = _dip = _dipSpeed = _tilt = _tiltSpeed = _wide = _wideSpeed = _cross = _crossSpeed = _lift = _liftSpeed = 0f;
            _laneTime = 1f;
            _shake = 0f;
            _turnWasReady = false;
            _lateTurnOffset = Vector3.zero;
            _glide = _roll = _wobble = _low = _endTime = 0f;
            _cloud.Begin();
            _bolt.Swallowed = 0f;
            _figure.Begin();
            _bolt.transform.SetParent(_figure.Hand, false);
            Hold(0f);
        }

        /// <summary>Call after every rules step.</summary>
        public void Stepped(Run run)
        {
            _fromMetres = _toMetres;
            _fromHeight = _toHeight;
            _toMetres = run.PositionMm / 1000.0;
            _toSide = run.SideMm / 1000f;
            _toHeight = run.HeightMm / 1000f - DipPastEdge(run);

            if (run.TurnReady && !_turnWasReady)
            {
                // A late turn starts beyond the bend, so slide onto it instead of jumping.
                float ignored;
                _lateTurnOffset = _path.At(_toMetres, _toSide, true, out ignored)
                                - _path.At(_toMetres, _toSide, false, out ignored);
            }
            _turnWasReady = run.TurnReady;
            float lane = run.TargetLane * _s.LaneWidthMm / 1000f;
            if (lane != _laneTo) { _laneFrom = DrawnSide; _laneFromSpeed = _sideSpeed; _laneTo = lane; _laneTime = 0f; }
            if (run.Events != StepEvents.None) React(run.Events);
        }

        private void React(StepEvents e)
        {
            Vector3 feet = _place + Vector3.up * 0.1f, chest = _place + Vector3.up * 1.2f;
            var dust = new Color(0.20f, 0.23f, 0.27f, 0.45f);     // spray from the wet stone
            var gold = new Color(1.6f, 1.1f, 0.35f, 0f);
            Color blue = _burst;
            if ((e & StepEvents.Stumbled) != 0)
            {
                _wobble = 1f;
                _shake = 1f;
                _effects.Burst(chest, 10, 4f, 0.05f, new Color(1f, 0.6f, 0.4f, 0f));
            }
            if ((e & StepEvents.Landed) != 0)
            {
                bool glided = (e & StepEvents.GlideEnded) != 0;
                _figure.Land(glided ? 3.0f : 1.9f);
                _dipSpeed -= glided ? 3.2f : 1.7f;
            }
            if ((e & (StepEvents.Jumped | StepEvents.Landed)) != 0)
                for (int i = 0; i < 7; i++)
                    _effects.Throw(feet, new Vector3(_effects.Random(-2f, 2f), _effects.Random(0.2f, 1.2f), _effects.Random(-2f, 2f)), 0.38f, 0.16f, dust, 0f, 0.9f);
            if ((e & StepEvents.SparkTaken) != 0) _effects.Burst(chest, 5, 3f, 0.045f, gold, 0.3f);
            if ((e & StepEvents.RingTaken) != 0) _effects.Burst(chest, 14, 5.5f, 0.05f, new Color(0.45f, 1f, 0.8f, 0f), 0.5f);
            if ((e & StepEvents.NearMiss) != 0) _effects.Burst(chest, 12, 5f, 0.045f, new Color(0.75f, 0.85f, 1f, 0f));
            if ((e & StepEvents.PerfectTurn) != 0) _effects.Burst(feet, 16, 6f, 0.055f, gold, 0.55f);
            if ((e & StepEvents.BoltFull) != 0) _effects.Burst(chest, 26, 6.5f, 0.04f, blue, 0.7f);
            if ((e & StepEvents.GlideStarted) != 0) _effects.Burst(feet, 34, 9f, 0.045f, blue, 0.8f);
            if ((e & StepEvents.GlideEnded) != 0) { _shake = Mathf.Max(_shake, 0.35f); _effects.Burst(feet, 14, 5f, 0.04f, blue); }
        }

        /// <summary>Feet sink a little while there is still time for a late jump.</summary>
        private static float DipPastEdge(Run run)
        {
            float t = run.StepsPastEdge / 60f;
            return 12f * t * t;
        }

        public Vector3 CloudAt { get { return _cloud.Centre; } }

        /// <summary>The thief catches a breath while the cloud looms behind.</summary>
        public void DrawTitle(float dt)
        {
            _hero.localPosition = _place = Vector3.zero;
            _hero.localRotation = Quaternion.identity;
            _shown = Mathf.MoveTowards(_shown, ShowWing ? 1f : 0f, dt * 3f);
            float open = Mathf.SmoothStep(0f, 1f, _shown);
            _wing.gameObject.SetActive(open > 0.01f);
            _wing.localScale = new Vector3(open, 1f, Mathf.Lerp(0.4f, 1f, open)) * 0.8f;
            _wing.localPosition = new Vector3(0f, 2.25f, -0.35f);
            _wing.localRotation = Quaternion.Euler(-48f, 0f, 0f);
            _figure.Move(HeroView.Act.Idle, 0f, 0f, dt);
            _figure.Trail(new Vector3(0.25f, 0f, -1f).normalized, 4f, dt);
            _bolt.Animate(TitleCharge, 0f, dt, Choices.Calm);
            Hold(0f);
            _bolt.Trail(_effects, _root.position, Vector3.forward, 0f, 0.4f, dt, Choices.Calm);
            BoltLight(0.6f);
            Shadow(Vector3.zero, 0f, true);
            _cameraYaw = 0f;
            MoveCamera(Vector3.zero, 0f, 0f, 0f, dt);
            _cloud.Loom(new Vector3(-2.3f, 3.9f, -7.9f), _camera.transform.localPosition, dt);
        }

        public void Draw(Run run, float between, float dt)
        {
            if (run.End != RunEnd.None)
            {
                DrawEnding(run, dt);
                return;
            }
            if (_title > 0f)
            {
                _title = Choices.Calm ? 0f : Mathf.MoveTowards(_title, 0f, dt / TitleSwing);
            }

            double metres = _fromMetres + (_toMetres - _fromMetres) * between;
            float height = Mathf.Lerp(_fromHeight, _toHeight, between);
            float side = Across(dt);
            float speed = run.SpeedMmPerSec / 1000f;

            float yaw;
            Row next = run.Course[run.NextRowIndex];
            bool straightOn = !run.TurnReady && next.Kind == RowKind.Corner;
            Vector3 position = _path.At(metres, side, straightOn, out yaw);
            _lateTurnOffset = Vector3.MoveTowards(_lateTurnOffset, Vector3.zero, dt * 25f);
            position += _lateTurnOffset;
            position.y = height;

            _hero.localPosition = _place = position;
            // The view and the body start into a bend a moment early, once it is certain.
            float ahead;
            _path.At(metres + speed * 0.09f, 0f, straightOn, out ahead);
            float before = _face;
            if (dt > 0f) _face = Mathf.SmoothDampAngle(_face, ahead, ref _faceSpeed, 0.075f, Mathf.Infinity, dt);
            float turning = dt > 0f ? Mathf.DeltaAngle(before, _face) / dt : 0f;
            if (dt > 0f) _cross = Mathf.SmoothDamp(_cross, 26f * _sideSpeed / (9f + Mathf.Abs(_sideSpeed)), ref _crossSpeed, 0.035f, Mathf.Infinity, dt);
            _hero.localRotation = Quaternion.Euler(0f, _face + (run.Gliding ? 0.4f : 1f) * _cross, 0f);
            _yaw = yaw;

            // Lean into lane changes, wobble after a stumble.
            float lean = _sideSpeed + turning * 0.075f;
            lean = 27f * lean / (11f + Mathf.Abs(lean));        // never quite reaches its limit, so it never sticks there
            if (dt > 0f) _bank = Mathf.SmoothDamp(_bank, -lean, ref _bankSpeed, 0.045f, Mathf.Infinity, dt);
            _roll = _bank;
            _figure.Drift = _sideSpeed + turning * 0.035f;
            _wobble = Mathf.MoveTowards(_wobble, 0f, dt * 1.6f);
            float stagger = Mathf.Sin(_wobble * 22f) * 22f * _wobble;
            _glide = Mathf.MoveTowards(_glide, run.Gliding ? 1f : 0f, dt * (run.Gliding ? 3f : 2f));
            float open = Mathf.SmoothStep(0f, 1f, _glide);
            _figure.Body.localRotation = Quaternion.Euler(open * 26f, 0f, _roll + stagger);

            HeroView.Act act = run.Gliding ? HeroView.Act.Glide : run.Sliding ? HeroView.Act.Slide
                : run.InAir ? HeroView.Act.Jump : HeroView.Act.Run;
            // "between" runs from the last step to this one, so the move is that much less far along.
            float part = act == HeroView.Act.Jump ? (run.JumpTick - 1f + between) / _s.JumpSteps : act == HeroView.Act.Slide ? (run.SlideTick - 1f + between) / _s.SlideSteps : 0f;
            _figure.Move(act, (float)(metres - _lastMetres), speed, dt, Mathf.Clamp01(part));
            _lastMetres = metres;
            _figure.Trail(-PathMap.Forward(yaw), speed, dt);

            bool footUp = _figure.Step > 0f;
            if (footUp != _footWasUp && act == HeroView.Act.Run)
            {
                FootDown = true;
                _effects.Throw(position + Vector3.up * 0.06f, new Vector3(_effects.Random(-0.5f, 0.5f), 0.5f, _effects.Random(-0.5f, 0.5f)), 0.28f, 0.1f, new Color(0.18f, 0.21f, 0.25f, 0.38f), 0f, 0.7f);
            }
            _footWasUp = footUp;

            _wing.gameObject.SetActive(open > 0.01f);
            _wing.localScale = new Vector3(open, 1f, Mathf.Lerp(0.4f, 1f, open));
            _wing.localPosition = new Vector3(0f, 2.15f, 0.8f);
            _wing.localRotation = Quaternion.Euler(-27f, 0f, _roll * 1.2f + (Choices.Calm ? 0f : Mathf.Sin(Time.unscaledTime * 6f) * 2f));

            _low = Mathf.MoveTowards(_low, run.Sliding ? 1f : 0f, dt * 12f);
            float charge = ChargeShown(run, _s);
            _bolt.Animate(charge, 0f, dt, Choices.Calm);
            Hold(_low);
            _bolt.Trail(_effects, _root.position, PathMap.Forward(yaw), speed, charge, dt, Choices.Calm);
            BoltLight(charge);
            bool overGap = next.Kind == RowKind.Gap && !next.Cleared && run.PositionMm > next.StartMm && run.PositionMm < next.EndMm;
            if (!overGap) Shadow(position, height, false);
            Trails(run, act, charge, position, yaw, dt);

            Rush(position, yaw, speed, dt);
            MoveCamera(position, side, _face, speed, dt);
            _cloud.Chase(run, _s, position, yaw, _camera.transform.localPosition, dt);
        }

        /// <summary>Sideways place, easing out of one lane and into the next.</summary>
        private float Across(float dt)
        {
            _laneTime += dt;
            // Off quickly, then settling softly: fastest a third of the way through.
            float t = Mathf.Clamp01(_laneTime / Sweep), rest = 1f - t, rest2 = rest * rest;
            float start = _laneFromSpeed * Sweep;
            DrawnSide = _laneTo + (_laneFrom - _laneTo) * rest2 * rest * (1f + 3f * t) + start * t * rest2 * rest;
            _sideSpeed = ((_laneTo - _laneFrom) * 12f * t * rest2 + start * rest2 * (1f - 4f * t)) / Sweep;
            return DrawnSide;
        }

        /// <summary>Rain and spray streak past low on both sides, more with speed.</summary>
        private void Rush(Vector3 position, float yaw, float speed, float dt)
        {
            float fast = Mathf.InverseLerp(11f, 22f, speed);
            if (Choices.Calm || fast <= 0f) return;
            _rush -= dt * Mathf.Lerp(4f, 26f, fast);
            while (_rush < 0f)
            {
                _rush += 1f;
                Vector3 forward = PathMap.Forward(yaw), right = PathMap.Right(yaw);
                float edge = (_effects.Random(0f, 1f) < 0.5f ? -1f : 1f) * _effects.Random(4.2f, 7.5f);
                _effects.Throw(position + forward * 24f + right * edge - Vector3.up * (position.y - _effects.Random(0.2f, 3.6f)), -forward * (speed * 0.45f), 0.8f, 0.022f,
                    new Color(0.24f, 0.29f, 0.36f, 0f) * Mathf.Lerp(0.5f, 1f, fast), 0f, 0f, true);
            }
        }

        private float _rush;

        /// <summary>The bolt sits in the thief's fist but keeps upright, however the arm swings.</summary>
        private void Hold(float low)
        {
            Transform bolt = _bolt.transform;
            bolt.rotation = _hero.rotation * Quaternion.Euler(Mathf.Lerp(-10f, 62f, low), 0f, Mathf.Lerp(-13f, -6f, low) + _roll * 0.5f);
            bolt.position = _figure.Hand.position + bolt.rotation * new Vector3(0f, Mathf.Lerp(0.16f, 0.34f, low), 0f);
        }

        private void Shadow(Vector3 at, float height, bool wide)
        {
            float size = Mathf.Lerp(0.85f, 1.5f, height / 7f);
            _effects.Ground(new Vector3(at.x, 0.04f, at.z), wide ? 1f : size, new Color(0.02f, 0.025f, 0.035f), Mathf.Lerp(0.6f, 0.3f, height / 5f), false);
            // Darkest right under the feet, and gone as soon as they leave the ground.
            float touching = 1f - Mathf.Clamp01(height / 0.5f);
            if (touching > 0f) _effects.Ground(new Vector3(at.x, 0.045f, at.z), 0.5f, new Color(0.01f, 0.012f, 0.018f), 0.6f * touching, false);
        }

        /// <summary>The bolt lights up its surroundings as it charges.</summary>
        private void BoltLight(float charge)
        {
            _effects.Glow(_bolt.transform.position - _root.position, Mathf.Lerp(0.9f, 1.7f, charge), _glow, Mathf.Lerp(0.16f, 0.34f, charge));
        }

        private void Trails(Run run, HeroView.Act act, float charge, Vector3 position, float yaw, float dt)
        {
            _tick -= dt;
            if (_tick > 0f) return;
            _tick = 0.045f;
            Vector3 forward = PathMap.Forward(yaw), right = PathMap.Right(yaw);
            if (act == HeroView.Act.Slide)
                _effects.Throw(position + Vector3.up * 0.1f + right * _effects.Random(-0.3f, 0.3f), forward * 2f + Vector3.up * _effects.Random(0.5f, 1.4f), 0.35f, 0.14f, new Color(0.22f, 0.25f, 0.29f, 0.5f), 0f, 1f);
            if (!run.Gliding) return;
            for (int side = -1; side <= 1; side += 2)
                _effects.Throw(position + right * (side * 1.75f) + Vector3.up * 1.95f, forward * 5f, 0.4f, 0.05f, new Color(0.5f, 0.6f, 0.7f, 0f), 0f, 0f, true);
            if (Choices.Calm) return;
            // Streaks of air rushing past.
            Vector3 ahead = position + forward * 26f + right * _effects.Random(-9f, 9f) + Vector3.up * _effects.Random(-4f, 5f);
            _effects.Throw(ahead, -forward * 22f, 0.9f, 0.03f, new Color(0.35f, 0.40f, 0.48f, 0f), 0f, 0f, true);
        }

        /// <summary>Bolt charge: 1 = full, more = held on to. A glide drains it, ready for landing.</summary>
        public static float ChargeShown(Run run, Settings settings)
        {
            if (run.Gliding) return 1f - run.GlideTick / (float)settings.GlideSteps;
            return run.Charge / (float)settings.FullCharge;
        }

        private static float Ease(float t) { return t * t * (3f - 2f * t); }

        private void MoveCamera(Vector3 position, float side, float yaw, float speed, float dt)
        {
            dt = Mathf.Max(dt, 0.0001f);     // smoothing divides by it
            _cameraYaw = Mathf.SmoothDampAngle(_cameraYaw, yaw, ref _cameraYawSpeed, 0.09f, Mathf.Infinity, dt);
            _cameraSide = Mathf.SmoothDamp(_cameraSide, side, ref _cameraSideSpeed, 0.075f, Mathf.Infinity, dt);

            // Little answers to what the thief does: a dip on landing, a slight roll, a wider view at speed.
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.009f), 1, 12);
            float h = Mathf.Min(dt, 0.1f) / steps;
            for (int i = 0; i < steps; i++)
            {
                _dipSpeed += (-_dip * 13f * 13f - 2f * 0.6f * 13f * _dipSpeed) * h;
                _dip += _dipSpeed * h;
            }
            bool calm = Choices.Calm;
            _tilt = Mathf.SmoothDamp(_tilt, calm ? 0f : Mathf.Clamp(_bank * 0.16f, -3f, 3f), ref _tiltSpeed, 0.12f, Mathf.Infinity, dt);
            _wide = Mathf.SmoothDamp(_wide, calm ? 0f : Mathf.InverseLerp(10f, 22f, speed) * 0.09f + _glide * 0.05f, ref _wideSpeed, 0.35f, Mathf.Infinity, dt);

            // Follow most, not all, of a lane change, and little of a jump.
            Vector3 focus = position - PathMap.Right(yaw) * side + PathMap.Right(_cameraYaw) * (Mathf.Lerp(_cameraSide * 0.74f, side, Ease(_title)));
            float air = Mathf.SmoothStep(0f, 1f, _glide), title = Ease(_title);
            _lift = Mathf.SmoothDamp(_lift, Mathf.Max(0f, position.y) * Mathf.Lerp(0.36f, 0.9f, air), ref _liftSpeed, 0.05f, Mathf.Infinity, dt);
            focus.y = _lift;

            // On the title screen the camera is in front, low and close. It swings round when the run starts.
            float orbit = _cameraYaw + 196f * title;
            Vector3 eye = focus - PathMap.Forward(orbit) * Mathf.Lerp(Mathf.Lerp(6.9f, 9.5f, air), 5.6f, title)
                + Vector3.up * (Mathf.Lerp(Mathf.Lerp(4.45f, 4.2f, air), 1.25f, title) + (calm ? 0f : _dip * (1f - title)));
            Vector3 look = focus + PathMap.Forward(orbit) * (6.5f * (1f - title)) + Vector3.up * Mathf.Lerp(0.8f, 1.45f, title);

            _shake = Mathf.MoveTowards(_shake, 0f, dt * 2.8f);
            if (_shake > 0f && !Choices.Calm)
            {
                float t = Time.unscaledTime * 38f, by = _shake * _shake * 0.22f;
                eye += new Vector3(Mathf.Sin(t), Mathf.Sin(t * 1.3f + 1f), Mathf.Sin(t * 0.8f + 2f)) * by;
            }
            _camera.transform.localPosition = eye;
            _camera.transform.LookAt(look);
            _camera.transform.localRotation *= Quaternion.Euler(0f, 0f, _tilt * (1f - title));

            // Tall phones get a taller view so the side lanes still fit; wider windows, as on an iPad, need less.
            float wanted = 2f * Mathf.Atan(Mathf.Tan(21f * Mathf.Deg2Rad) / _camera.aspect) * Mathf.Rad2Deg;
            _camera.fieldOfView = Mathf.Clamp(wanted, 55f, 78f) * Mathf.Lerp(1f + _wide, 0.82f, title);
        }

        /// <summary>A tumble, then the cloud swoops in, takes its bolt back and enjoys it.</summary>
        private void DrawEnding(Run run, float dt)
        {
            if (_endTime == 0f)
            {
                _bolt.transform.SetParent(_hero.parent, true);
                _wing.gameObject.SetActive(false);
                _shake = run.End == RunEnd.Crashed ? 1f : 0f;
                if (run.End == RunEnd.Crashed)
                    for (int i = 0; i < 9; i++)
                        _effects.Throw(_place + Vector3.up, new Vector3(_effects.Random(-3f, 3f), _effects.Random(0f, 3f), _effects.Random(-3f, 3f)), 0.55f, 0.3f, new Color(0.24f, 0.26f, 0.30f, 0.6f), 0f, 1.4f);
            }
            _endTime += dt;
            float t = _endTime;
            Vector3 forward = PathMap.Forward(_yaw);
            Vector3 hero = _place;
            HeroView.Act act = HeroView.Act.Sit;
            Quaternion tip = Quaternion.identity;
            bool grounded = true;
            switch (run.End)
            {
                case RunEnd.MissedTurn:
                case RunEnd.FellInGap:
                    float speed = run.SpeedMmPerSec / 1000f * 0.6f;
                    hero += forward * (speed * Mathf.Min(t, 1.2f)) + Vector3.down * (14f * t * t);
                    tip = Quaternion.Euler(t * 260f, 0f, 0f);
                    act = HeroView.Act.Tumble;
                    grounded = false;
                    break;
                case RunEnd.Crashed:
                    // Bounces off, lands sitting down, and sees stars.
                    float bounce = Mathf.Min(t / 0.5f, 1f);
                    hero += forward * (-1.9f * bounce) + Vector3.up * (Mathf.Sin(bounce * Mathf.PI) * 0.9f);
                    hero.y = Mathf.Max(0f, Mathf.Lerp(hero.y, 0f, bounce));
                    tip = Quaternion.Euler(-34f * Mathf.Sin(bounce * Mathf.PI), 0f, 0f);
                    act = bounce < 1f ? HeroView.Act.Tumble : HeroView.Act.Sit;
                    break;
                default:
                    // Hangs on to the bolt for a moment, then sits down with a bump.
                    hero.y = Mathf.Max(0f, hero.y - t * 5f);
                    act = t < 0.6f ? HeroView.Act.Tug : HeroView.Act.Sit;
                    break;
            }
            _hero.localPosition = hero;
            _figure.Body.localRotation = tip;
            _figure.Move(act, 0f, 0f, dt);
            _figure.Trail(grounded ? new Vector3(0.2f, -0.6f, 0f) - forward : Vector3.up - forward * 0.4f, grounded ? 0.5f : 6f, dt);
            if (grounded)
            {
                Shadow(hero, hero.y, true);
                Vector3 head = hero + Vector3.up * 1.25f;
                if (act == HeroView.Act.Sit) DizzyStars(head, t);
            }

            // Bolt floats up; the cloud swoops over, swallows it and drifts off, pleased with itself.
            float rise = Mathf.SmoothStep(0f, 1f, t / 0.7f);
            Vector3 meet = _place + Vector3.up * 3.2f;
            meet.y = Mathf.Max(meet.y, 3.2f);
            Vector3 away = Vector3.up * (Mathf.SmoothStep(0f, 1f, (t - 0.9f) / 1.2f) * 0.5f);
            float fed = Mathf.SmoothStep(0f, 1f, (t - 0.62f) / 0.33f);
            _cloud.Snatch(meet + Vector3.up * 1.0f + away, _camera.transform.localPosition, fed, dt);
            _bolt.transform.localPosition = Vector3.Lerp(_place + Vector3.up * 1.2f, _cloud.Mouth, rise);
            _bolt.transform.localRotation = Quaternion.LookRotation(_bolt.transform.localPosition - _camera.transform.localPosition) * Quaternion.Euler(0f, 0f, Choices.Calm ? 0f : Mathf.Sin(t * 14f) * 14f * Mathf.Clamp01(2f - t));
            _bolt.Swallowed = fed;
            _bolt.Animate(0.7f, rise, dt, Choices.Calm);
            if (fed < 1f) BoltLight(0.5f * (1f - fed));

            // The camera keeps still, apart from the bump.
            _shake = Mathf.MoveTowards(_shake, 0f, dt * 2.8f);
            if (_shake > 0f && !Choices.Calm)
                _camera.transform.localPosition += Vector3.up * (Mathf.Sin(t * 60f) * _shake * _shake * 0.05f);
        }

        private void DizzyStars(Vector3 head, float t)
        {
            for (int i = 0; i < 4; i++)
            {
                float a = t * 4f + i * Mathf.PI / 2f;
                Vector3 p = head + new Vector3(Mathf.Cos(a) * 0.5f, 0.08f * Mathf.Sin(a * 2f), Mathf.Sin(a) * 0.5f);
                _effects.Glow(p, 0.2f, Shapes.Spark, 1f);
                _effects.Glow(p, 0.08f, Color.white, 1f);
            }
        }
    }
}
