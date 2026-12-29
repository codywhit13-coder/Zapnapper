using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>Draws the runner and the bolt, tells the cloud where to be, and moves the camera.</summary>
    public sealed class RunnerView
    {
        private readonly Settings _s;
        private readonly PathMap _path;
        private readonly Camera _camera;
        private readonly Transform _hero;
        private readonly Transform _body;
        private readonly Transform _bolt;
        private readonly Transform _wing;
        private readonly Material _boltSkin;
        private readonly CloudView _cloud;

        // Rules positions before and after the latest step, to draw smoothly in between.
        private double _fromMetres, _toMetres;
        private float _fromSide, _toSide, _fromHeight, _toHeight;

        private float _cameraYaw, _cameraYawSpeed, _cameraSide, _cameraSideSpeed;
        private bool _turnWasReady;
        private Vector3 _lateTurnOffset;
        private float _glide;           // 0 = on the ground, 1 = fully in the air
        private float _boltTime;
        private float _wobble;
        private float _endTime;
        private Vector3 _endPosition;
        private float _endYaw;

        public RunnerView(Shapes shapes, PathMap path, Settings settings, Camera camera, Transform root)
        {
            _s = settings;
            _path = path;
            _camera = camera;

            _hero = new GameObject("Hero").transform;
            _hero.SetParent(root, false);
            _body = new GameObject("Body").transform;
            _body.SetParent(_hero, false);
            shapes.Part(PrimitiveType.Capsule, Shapes.Hero, _body, new Vector3(0f, 0.9f, 0f), new Vector3(0.75f, 0.9f, 0.75f));
            _bolt = shapes.Part(PrimitiveType.Cube, Shapes.Bolt, _body, new Vector3(0.38f, 1.15f, -0.1f), new Vector3(0.22f, 1.1f, 0.22f));

            _boltSkin = shapes.OwnMaterial(Shapes.DullBolt);
            _bolt.GetComponent<MeshRenderer>().sharedMaterial = _boltSkin;

            // A kite-like wing that only opens for a glide.
            _wing = new GameObject("Wing").transform;
            _wing.SetParent(_hero, false);
            for (int side = -1; side <= 1; side += 2)
                shapes.Part(PrimitiveType.Cube, Shapes.Wing, _wing, new Vector3(side * 0.85f, 0f, -0.15f), new Vector3(1.75f, 0.06f, 0.75f))
                    .localRotation = Quaternion.Euler(0f, side * 18f, side * 14f);

            _cloud = new CloudView(shapes, root);
        }

        public void Begin()
        {
            _fromMetres = _toMetres = 0;
            _fromSide = _toSide = _fromHeight = _toHeight = 0f;
            _cameraYaw = _cameraYawSpeed = _cameraSide = _cameraSideSpeed = 0f;
            _turnWasReady = false;
            _lateTurnOffset = Vector3.zero;
            _glide = 0f;
            _cloud.Begin();
            _wobble = 0f;
            _endTime = 0f;
            _bolt.SetParent(_body, false);
            _bolt.localPosition = new Vector3(0.38f, 1.15f, -0.1f);
            _bolt.localRotation = Quaternion.identity;
            _body.localRotation = Quaternion.identity;
            _body.localPosition = Vector3.zero;
            _body.localScale = Vector3.one;
        }

        /// <summary>Call after every rules step.</summary>
        public void Stepped(Run run)
        {
            _fromMetres = _toMetres;
            _fromSide = _toSide;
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
            if ((run.Events & StepEvents.Stumbled) != 0) _wobble = 1f;
        }

        /// <summary>Feet sink a little while there is still time for a late jump.</summary>
        private static float DipPastEdge(Run run)
        {
            float t = run.StepsPastEdge / 60f;
            return 12f * t * t;
        }

        public void Draw(Run run, float between, float dt)
        {
            if (run.End != RunEnd.None)
            {
                DrawEnding(run, dt);
                return;
            }

            double metres = _fromMetres + (_toMetres - _fromMetres) * between;
            float side = Mathf.Lerp(_fromSide, _toSide, between);
            float height = Mathf.Lerp(_fromHeight, _toHeight, between);

            float yaw;
            bool straightOn = !run.TurnReady && run.Course[run.NextRowIndex].Kind == RowKind.Corner;
            Vector3 position = _path.At(metres, side, straightOn, out yaw);
            _lateTurnOffset = Vector3.MoveTowards(_lateTurnOffset, Vector3.zero, dt * 25f);
            position += _lateTurnOffset;
            position.y = height;

            _hero.localPosition = position;
            _hero.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // Lean into lane changes, squash into slides, bob while running, wobble after a stumble.
            float lean = Mathf.Clamp((_toSide - _fromSide) * 60f, -20f, 20f);
            _wobble = Mathf.MoveTowards(_wobble, 0f, dt * 1.6f);
            float roll = -lean + Mathf.Sin(_wobble * 22f) * 22f * _wobble;
            Quaternion pose = Quaternion.Euler(run.Sliding ? -20f : run.Gliding ? 62f : run.InAir ? 12f : 6f, 0f, roll);
            Vector3 size = run.Sliding ? new Vector3(1.25f, 0.42f, 1.35f) : Vector3.one;
            float follow = 1f - Mathf.Exp(-dt * 24f);
            _body.localRotation = Quaternion.Slerp(_body.localRotation, pose, follow);
            _body.localScale = Vector3.Lerp(_body.localScale, size, follow);
            float bob = run.InAir || run.Sliding ? 0f : Mathf.Abs(Mathf.Sin((float)(metres * 1.3))) * 0.12f;
            _body.localPosition = new Vector3(0f, bob, 0f);

            _glide = Mathf.MoveTowards(_glide, run.Gliding ? 1f : 0f, dt * (run.Gliding ? 3f : 2f));
            float open = Mathf.SmoothStep(0f, 1f, _glide);
            _wing.gameObject.SetActive(open > 0.01f);
            _wing.localScale = new Vector3(open, 1f, open);
            _wing.localPosition = new Vector3(0f, 1.75f, 0.35f);
            _wing.localRotation = Quaternion.Euler(-8f, 0f, -lean * 1.2f);

            DrawBolt(run, dt);
            MoveCamera(position, side, yaw, dt);
            _cloud.Chase(run, _s, position, yaw, _camera.transform.localPosition, dt);
            _endPosition = position;
            _endYaw = yaw;
        }

        /// <summary>The bolt grows, brightens and wriggles more as it charges, and calms down over a glide.</summary>
        private void DrawBolt(Run run, float dt)
        {
            float charge = ChargeShown(run, _s);
            _boltTime += dt * Mathf.Lerp(5f, 17f, charge);
            _boltSkin.color = charge < 0.5f
                ? Color.Lerp(Shapes.DullBolt, Shapes.Bolt, charge * 2f)
                : Color.Lerp(Shapes.Bolt, Shapes.FullBolt, charge * 2f - 1f);
            float size = Mathf.Lerp(0.9f, 1.55f, charge);
            _bolt.localScale = new Vector3(0.22f * size, 1.1f * size, 0.22f * size);
            _bolt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_boltTime) * Mathf.Lerp(5f, 16f, charge));
        }

        /// <summary>Bolt charge from 0 to 1. A glide drains it, ready for landing.</summary>
        public static float ChargeShown(Run run, Settings settings)
        {
            if (run.Gliding) return 1f - run.GlideTick / (float)settings.GlideSteps;
            return run.Charge / (float)settings.FullCharge;
        }

        private void MoveCamera(Vector3 position, float side, float yaw, float dt)
        {
            _cameraYaw = Mathf.SmoothDampAngle(_cameraYaw, yaw, ref _cameraYawSpeed, 0.10f, Mathf.Infinity, dt);
            _cameraSide = Mathf.SmoothDamp(_cameraSide, side, ref _cameraSideSpeed, 0.10f, Mathf.Infinity, dt);

            // Follow most, not all, of a lane change, and little of a jump.
            Vector3 focus = position - PathMap.Right(yaw) * side + PathMap.Right(_cameraYaw) * (_cameraSide * 0.65f);
            float air = Mathf.SmoothStep(0f, 1f, _glide);
            focus.y = Mathf.Max(0f, position.y) * Mathf.Lerp(0.25f, 0.9f, air);
            Vector3 forward = PathMap.Forward(_cameraYaw);
            _camera.transform.localPosition = focus - forward * Mathf.Lerp(7.2f, 9.5f, air) + Vector3.up * Mathf.Lerp(5.0f, 4.2f, air);
            _camera.transform.LookAt(focus + forward * 6.5f + Vector3.up * 0.8f);

            // Tall phones get a taller view so the side lanes still fit; wider windows, as on an iPad, need less.
            float wanted = 2f * Mathf.Atan(Mathf.Tan(21f * Mathf.Deg2Rad) / _camera.aspect) * Mathf.Rad2Deg;
            _camera.fieldOfView = Mathf.Clamp(wanted, 55f, 78f);
        }

        /// <summary>Short stand-in for the ending: a tumble, then the cloud takes its bolt back.</summary>
        private void DrawEnding(Run run, float dt)
        {
            if (_endTime == 0f)
            {
                _bolt.SetParent(_hero.parent, true);
                _wing.gameObject.SetActive(false);
            }
            _endTime += dt;
            float t = _endTime;
            Vector3 forward = PathMap.Forward(_endYaw);
            Vector3 hero = _endPosition;
            switch (run.End)
            {
                case RunEnd.MissedTurn:
                case RunEnd.FellInGap:
                    float speed = run.SpeedMmPerSec / 1000f * 0.6f;
                    hero += forward * (speed * Mathf.Min(t, 1.2f)) + Vector3.down * (14f * t * t);
                    _body.localRotation = Quaternion.Euler(t * 260f, 0f, 0f);
                    break;
                case RunEnd.Crashed:
                    float bounce = Mathf.Min(t / 0.45f, 1f);
                    hero += forward * (-1.3f * bounce) + Vector3.up * (Mathf.Sin(bounce * Mathf.PI) * 0.8f);
                    hero.y = Mathf.Max(hero.y, 0.35f);
                    _body.localRotation = Quaternion.Euler(-85f * bounce, 0f, 0f);
                    break;
                default:
                    _body.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 14f) * 12f);
                    break;
            }
            _hero.localPosition = hero;
            _body.localScale = Vector3.Lerp(_body.localScale, Vector3.one, 1f - Mathf.Exp(-dt * 12f));

            // Bolt floats up; cloud swoops over, collects it and drifts off, pleased with itself.
            float rise = Mathf.SmoothStep(0f, 1f, t / 0.7f);
            Vector3 meet = _endPosition + Vector3.up * 3.2f;
            meet.y = Mathf.Max(meet.y, 3.2f);
            Vector3 away = Vector3.up * (Mathf.SmoothStep(0f, 1f, (t - 0.9f) / 1.2f) * 0.5f);
            _bolt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 20f) * 25f);
            _cloud.Snatch(meet + Vector3.up * 0.7f + away, _camera.transform.localPosition, dt);
            _bolt.localPosition = Vector3.Lerp(_endPosition + Vector3.up * 1.2f, _cloud.Grip, rise);
        }
    }
}
