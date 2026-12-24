using Runner.Rules;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>Draws the runner, the bolt, a stand-in cloud, and moves the camera.</summary>
    public sealed class RunnerView
    {
        private readonly Settings _s;
        private readonly PathMap _path;
        private readonly Camera _camera;
        private readonly Transform _hero;
        private readonly Transform _body;
        private readonly Transform _bolt;
        private readonly Transform _cloud;

        // Rules positions before and after the latest step, to draw smoothly in between.
        private double _fromMetres, _toMetres;
        private float _fromSide, _toSide, _fromHeight, _toHeight;

        private float _cameraYaw, _cameraYawSpeed, _cameraSide, _cameraSideSpeed;
        private bool _turnWasReady;
        private Vector3 _lateTurnOffset;
        private float _cloudCloseness;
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

            _cloud = new GameObject("Cloud").transform;
            _cloud.SetParent(root, false);
            shapes.Part(PrimitiveType.Sphere, Shapes.Cloud, _cloud, new Vector3(0f, 0f, 0f), new Vector3(2.2f, 1.5f, 1.6f));
            shapes.Part(PrimitiveType.Sphere, Shapes.Cloud, _cloud, new Vector3(-1.1f, -0.15f, 0.1f), new Vector3(1.5f, 1.1f, 1.3f));
            shapes.Part(PrimitiveType.Sphere, Shapes.Cloud, _cloud, new Vector3(1.1f, -0.1f, 0.1f), new Vector3(1.6f, 1.2f, 1.3f));
        }

        public void Begin()
        {
            _fromMetres = _toMetres = 0;
            _fromSide = _toSide = _fromHeight = _toHeight = 0f;
            _cameraYaw = _cameraYawSpeed = _cameraSide = _cameraSideSpeed = 0f;
            _turnWasReady = false;
            _lateTurnOffset = Vector3.zero;
            _cloudCloseness = 0f;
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
            Quaternion pose = Quaternion.Euler(run.Sliding ? -20f : run.InAir ? 12f : 6f, 0f, roll);
            Vector3 size = run.Sliding ? new Vector3(1.25f, 0.42f, 1.35f) : Vector3.one;
            float follow = 1f - Mathf.Exp(-dt * 24f);
            _body.localRotation = Quaternion.Slerp(_body.localRotation, pose, follow);
            _body.localScale = Vector3.Lerp(_body.localScale, size, follow);
            float bob = run.InAir || run.Sliding ? 0f : Mathf.Abs(Mathf.Sin((float)(metres * 1.3))) * 0.12f;
            _body.localPosition = new Vector3(0f, bob, 0f);

            MoveCamera(position, side, yaw, dt);
            MoveCloud(run, position, yaw, dt);
            _endPosition = position;
            _endYaw = yaw;
        }

        private void MoveCamera(Vector3 position, float side, float yaw, float dt)
        {
            _cameraYaw = Mathf.SmoothDampAngle(_cameraYaw, yaw, ref _cameraYawSpeed, 0.10f, Mathf.Infinity, dt);
            _cameraSide = Mathf.SmoothDamp(_cameraSide, side, ref _cameraSideSpeed, 0.10f, Mathf.Infinity, dt);

            // Follow most, not all, of a lane change, and little of a jump.
            Vector3 focus = position - PathMap.Right(yaw) * side + PathMap.Right(_cameraYaw) * (_cameraSide * 0.65f);
            focus.y = Mathf.Max(0f, position.y) * 0.25f;
            Vector3 forward = PathMap.Forward(_cameraYaw);
            _camera.transform.localPosition = focus - forward * 7.2f + Vector3.up * 5.0f;
            _camera.transform.LookAt(focus + forward * 6.5f + Vector3.up * 0.8f);

            // Tall phones get a taller view so the side lanes still fit; wider windows, as on an iPad, need less.
            float wanted = 2f * Mathf.Atan(Mathf.Tan(21f * Mathf.Deg2Rad) / _camera.aspect) * Mathf.Rad2Deg;
            _camera.fieldOfView = Mathf.Clamp(wanted, 55f, 78f);
        }

        private void MoveCloud(Run run, Vector3 position, float yaw, float dt)
        {
            float wanted = run.StumbleStepsLeft > 0 ? 1f : 0f;
            _cloudCloseness = Mathf.MoveTowards(_cloudCloseness, wanted, dt * (wanted > 0f ? 4f : 1.2f));
            // Low and behind the runner, so it never hides the course ahead.
            float back = Mathf.Lerp(12f, 2.6f, _cloudCloseness);
            float bounce = Mathf.Sin(Time.unscaledTime * 7f) * 0.12f;
            Vector3 p = position - PathMap.Forward(yaw) * back;
            p.y = 0.75f + bounce;
            _cloud.localPosition = p;
            _cloud.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        /// <summary>Short stand-in for the ending: a tumble, then the cloud takes its bolt back.</summary>
        private void DrawEnding(Run run, float dt)
        {
            if (_endTime == 0f)
            {
                _bolt.SetParent(_hero.parent, true);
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
            Vector3 away = Vector3.up * (Mathf.Max(0f, t - 1.1f) * 2.2f);
            _bolt.localPosition = Vector3.Lerp(_endPosition + Vector3.up * 1.2f, meet, rise) + away;
            _bolt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 20f) * 25f);
            Vector3 cloudGoal = meet + Vector3.up * 0.5f + away;
            _cloud.localPosition = Vector3.Lerp(_cloud.localPosition, cloudGoal, 1f - Mathf.Exp(-dt * 7f));
        }
    }
}
