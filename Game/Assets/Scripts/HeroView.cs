using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// The thief: hooded, masked, in a long rain-soaked coat with a red scarf. One continuous
    /// body, sculpted by Art/make_models.py and bent by the joints below. Moves by blending
    /// between poses, so no animation files are needed.
    /// </summary>
    public sealed class HeroView
    {
        public enum Act { Idle, Run, Jump, Slide, Glide, Tumble, Sit, Tug }

        // One number per joint. Limbs: degrees swung forwards. Knees and elbows: degrees bent.
        private const int Hip = 0, Lean = 1, Twist = 2, ThighL = 3, KneeL = 4, ThighR = 5, KneeR = 6, ArmL = 7, ElbowL = 8,
            OutL = 9, ArmR = 10, ElbowR = 11, OutR = 12, Nod = 13, Turn = 14, Cape = 15,
            Swing = 16, Sway = 17, Joints = 18;      // hips: turned, tipped

        private const int ScarfParts = 6, ScarfSlices = 16;
        private const float ScarfPart = 0.17f;

        private readonly float[] _pose = new float[Joints];
        private readonly float[] _goal = new float[Joints];

        public readonly Transform Body;         // turns and tips the whole figure about its feet
        private readonly Transform _hips, _torso, _head, _cape, _capeEnd;
        private readonly Transform[] _thigh = new Transform[2], _shin = new Transform[2], _arm = new Transform[2], _fore = new Transform[2];
        private readonly Transform _neck;
        private readonly Mesh _scarf;
        private readonly Vector3[] _scarfPoints = new Vector3[ScarfSlices * 4 * 2], _scarfNormals = new Vector3[ScarfSlices * 4 * 2];
        private readonly Vector3[] _knots = new Vector3[(ScarfParts + 1) * 2];
        public readonly Transform Hand;         // the right hand; it holds the bolt
        private readonly Transform _root;

        // Left-over difference from the last pose, and how fast it is changing. It dies away smoothly after every
        // change of move, so nothing ever snaps and the run itself is never blurred.
        private readonly float[] _rest = new float[Joints], _restSpeed = new float[Joints], _was = new float[Joints];
        private Act _act;
        private float _since;           // seconds in this move
        private bool _rightLeads;       // which knee drives a jump
        private float _sink, _sinkSpeed;    // knees giving after a landing
        private float _tail, _tailSpeed, _tailSide, _tailSideSpeed;     // coat tails swing on after the body

        /// <summary>Sideways speed in metres a second; the coat tails trail away from it.</summary>
        public float Drift;

        private float _stride, _time;       // _stride: 0 = left foot lands, 0.5 = right foot lands, 1 = left again
        private bool _scarfLoose = true;

        public HeroView(Shapes shapes, Transform hero)
        {
            _root = hero;
            Body = Joint(hero, "Body", Vector3.zero);
            _hips = Joint(Body, "Hips", new Vector3(0f, 0.92f, 0f));
            _torso = Joint(_hips, "Torso", Vector3.zero);
            _neck = Joint(_torso, "Neck", new Vector3(0f, 0.57f, -0.10f));
            _head = Joint(_torso, "Head", new Vector3(0f, 0.62f, 0f));
            _cape = Joint(_torso, "Coat tails", new Vector3(0f, 0.12f, -0.07f));
            _capeEnd = Joint(_cape, "Coat hem", new Vector3(0f, -0.27f, 0f));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                _thigh[i] = Joint(_hips, "Thigh", new Vector3(side * 0.09f, 0f, 0f));
                _shin[i] = Joint(_thigh[i], "Shin", new Vector3(0f, -0.41f, 0f));
                _arm[i] = Joint(_torso, "Arm", new Vector3(side * 0.195f, 0.50f, 0f));
                _fore[i] = Joint(_arm[i], "Forearm", new Vector3(0f, -0.29f, 0f));
            }
            Hand = Joint(_fore[1], "Hand", new Vector3(0f, -0.35f, 0.02f));
            Dress(shapes);
            _scarf = ScarfMesh(shapes, hero.parent);
            Begin();
        }

        /// <summary>Puts the sculpted body on the joints. It was sculpted standing, with both arms lifted 60 degrees.</summary>
        private void Dress(Shapes shapes)
        {
            Mesh mesh = ModelFile.Read("thief", true, true);
            Transform[] bones = { _hips, _torso, _head, _thigh[0], _shin[0], _thigh[1], _shin[1], _arm[0], _fore[0], _arm[1], _fore[1], _cape, _capeEnd };
            _arm[0].localRotation = Quaternion.Euler(0f, 0f, -60f);
            _arm[1].localRotation = Quaternion.Euler(0f, 0f, 60f);
            var rest = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++) rest[i] = bones[i].worldToLocalMatrix * _root.localToWorldMatrix;
            mesh.bindposes = rest;
            _body = mesh;
            _dyed = mesh.colors32;
            mesh.UploadMeshData(false);

            var skin = new GameObject("Thief").AddComponent<SkinnedMeshRenderer>();
            skin.transform.SetParent(_root, false);
            skin.sharedMesh = mesh;
            skin.bones = bones;
            skin.rootBone = _hips;
            skin.quality = SkinQuality.Bone4;
            skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 3.2f);
            skin.sharedMaterial = shapes.Cloth;
            skin.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            skin.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        private Mesh _body;
        private Color32[] _dyed;        // as sculpted, with the shade in the folds

        /// <summary>Dyes the coat and the scarf. Everything else keeps its own colour. Not for use in a run.</summary>
        public void Wear(Color coat, Color scarf)
        {
            // As sculpted: the coat is smooth 51 and grey; the scarf is smooth 46 and red.
            var colors = (Color32[])_dyed.Clone();
            for (int i = 0; i < colors.Length; i++)
            {
                Color32 c = _dyed[i];
                if (c.a == 51) colors[i] = Dye(coat, c.g / 87f, c.a);
                else if (c.a == 46 && c.r > c.g * 1.7f) colors[i] = Dye(scarf, c.r / 142f, c.a);
            }
            _body.colors32 = colors;
            var ends = new Color32[ScarfSlices * 4 * 2];
            for (int i = 0; i < ends.Length; i++)
            {
                Color c = scarf * (0.92f + 0.08f * Mathf.Sin(i / 4 * 1.9f));
                c.a = 0.40f;
                ends[i] = c;
            }
            _scarf.colors32 = ends;
        }

        private static Color32 Dye(Color c, float shade, byte smooth)
        {
            c *= Mathf.Min(shade, 1.35f);
            Color32 dyed = c;
            dyed.a = smooth;
            return dyed;
        }

        private static Mesh ScarfMesh(Shapes shapes, Transform root)
        {
            const int corners = ScarfSlices * 4 * 2;
            var colors = new Color32[corners];
            var places = new Vector3[corners];
            var triangles = new int[(ScarfSlices - 1) * 4 * 6 * 2];
            int t = 0;
            for (int i = 0; i < corners; i++)
            {
                float shade = 0.92f + 0.08f * Mathf.Sin(i / 4 * 1.9f);
                colors[i] = new Color(0.60f * shade, 0.12f * shade, 0.09f * shade, 0.40f);
                places[i] = new Vector3(i % 4 / 2 * 0.12f, i / 4 * 0.066f, 0f);
            }
            for (int tail = 0; tail < 2; tail++)
                for (int k = 0; k + 1 < ScarfSlices; k++)
                    for (int c = 0; c < 4; c++)
                    {
                        int a = (tail * ScarfSlices + k) * 4 + c, b = (tail * ScarfSlices + k) * 4 + (c + 1) % 4;
                        triangles[t++] = a; triangles[t++] = b + 4; triangles[t++] = b;
                        triangles[t++] = a; triangles[t++] = a + 4; triangles[t++] = b + 4;
                    }
            var mesh = new Mesh { name = "scarf" };
            mesh.MarkDynamic();
            mesh.vertices = new Vector3[corners];
            mesh.normals = new Vector3[corners];
            mesh.colors32 = colors;
            mesh.SetUVs(0, places);
            mesh.triangles = triangles;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            shapes.Part(mesh, root, Vector3.zero, shapes.Cloth);
            return mesh;
        }

        private static Transform Joint(Transform parent, string name, Vector3 at)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        // ------------------------------------------------------------ movement

        public void Begin()
        {
            _act = Act.Run;
            _since = _stride = _sink = _sinkSpeed = _tailSpeed = _tailSide = _tailSideSpeed = Drift = _cut = _cutSpeed = _part = 0f;
            Set(Act.Run, 0f);
            for (int i = 0; i < Joints; i++) { _pose[i] = _was[i] = _goal[i]; _rest[i] = _restSpeed[i] = 0f; }
            _tail = _pose[Cape];
            Body.localPosition = Vector3.zero;
            Body.localRotation = Quaternion.identity;
            _scarfLoose = true;
            Apply();
        }

        /// <summary>Knees give on touching down. Hard: metres a second.</summary>
        public void Land(float hard) { _sinkSpeed -= hard; }

        /// <summary>Follows the move that is happening now.</summary>
        /// <param name="part">How far through a jump or slide, 0 to 1.</param>
        public void Move(Act act, float metres, float speed, float dt, float part = 0f)
        {
            _part = part;
            _time += dt;
            _since += dt;
            // Longer steps at higher speed, as a real runner does.
            _stride = Mathf.Repeat(_stride + metres / Mathf.Lerp(4.6f, 7.2f, Mathf.InverseLerp(9f, 22f, speed)), 1f);
            if (act != _act) Switch(act, speed, dt);
            Set(act, speed);

            float quick = Settle(act), left = Mathf.Exp(-quick * dt);
            for (int i = 0; i < Joints; i++)
            {
                float push = _restSpeed[i] + quick * _rest[i];
                _rest[i] = (_rest[i] + push * dt) * left;
                _restSpeed[i] = (_restSpeed[i] - quick * push * dt) * left;
                _was[i] = _pose[i];
                _pose[i] = _goal[i] + _rest[i];
            }
            _lastTime = dt;

            // Springs, in small steps so that a slow frame cannot upset them.
            int steps = Mathf.Clamp(Mathf.CeilToInt(dt / 0.009f), 1, 12);
            float h = Mathf.Min(dt, 0.1f) / steps;
            for (int i = 0; i < steps; i++)
            {
                Spring(ref _sink, ref _sinkSpeed, 0f, 17f, 0.72f, h);
                Spring(ref _cut, ref _cutSpeed, Drift / (6f + Mathf.Abs(Drift)), 26f, 0.62f, h);
                Spring(ref _tail, ref _tailSpeed, _pose[Cape], 13f, 0.42f, h);
                Spring(ref _tailSide, ref _tailSideSpeed, Mathf.Clamp(Drift * 1.7f, -30f, 30f), 11f, 0.42f, h);
            }
            Apply();
        }

        private float _lastTime, _part;

        // Sideways steps: which way and how hard the thief is cutting across, -1 to 1.
        private float _cut, _cutSpeed;

        private static void Spring(ref float at, ref float speed, float to, float quick, float damp, float dt)
        {
            speed += ((to - at) * quick * quick - 2f * damp * quick * speed) * dt;
            at += speed * dt;
        }

        private static float Settle(Act act)
        {
            switch (act)
            {
                case Act.Jump: return 30f;
                case Act.Slide: return 32f;
                case Act.Run: return 21f;
                case Act.Glide: return 9f;
                case Act.Idle: return 8f;
                default: return 18f;
            }
        }

        /// <summary>Starts a new move from exactly where the body is, at the speed it is moving.</summary>
        private void Switch(Act act, float speed, float dt)
        {
            if (act == Act.Jump || act == Act.Glide) _rightLeads = _pose[ThighR] > _pose[ThighL];
            // Come down running, on the leg that was reaching for the ground.
            if (act == Act.Run && (_act == Act.Jump || _act == Act.Glide)) _stride = _rightLeads ? 0.5f : 0f;
            else if (act == Act.Run && _act == Act.Slide) _stride = 0.70f;
            _act = act;
            _since = 0f;
            Set(act, speed);
            for (int i = 0; i < Joints; i++)
            {
                _rest[i] = _pose[i] - _goal[i];
                _restSpeed[i] = _lastTime > 0.0001f ? Mathf.Clamp((_pose[i] - _was[i]) / _lastTime, -900f, 900f) : 0f;
            }
        }

        /// <summary>Changes sign each time a foot lands.</summary>
        public float Step { get { return _stride < 0.5f ? 1f : -1f; } }

        // One leg through a whole sprinting stride: lands, passes under, pushes off, folds up, drives forward, reaches.
        private static readonly float[] StrideAt = { 0f, 0.12f, 0.27f, 0.41f, 0.55f, 0.70f, 0.85f };
        private static readonly float[] StrideThigh = { 27f, 6f, -24f, -13f, 22f, 57f, 50f };
        private static readonly float[] StrideKnee = { 20f, 34f, 14f, 74f, 108f, 88f, 34f };

        /// <summary>A smooth, endless curve through the points.</summary>
        private static float Cycle(float[] v, float at)
        {
            int n = v.Length, i = n - 1;
            while (i > 0 && StrideAt[i] > at) i--;
            int j = (i + 1) % n, h = (i + n - 1) % n, k = (i + 2) % n;
            float a = StrideAt[i], b = j > i ? StrideAt[j] : 1f, before = h < i ? StrideAt[h] : StrideAt[h] - 1f, after = k > j ? StrideAt[k] : StrideAt[k] + 1f;
            if (j == 0) after = 1f + StrideAt[k];
            float wide = b - a, t = (at - a) / wide, t2 = t * t, t3 = t2 * t;
            float m0 = (v[j] - v[h]) / (b - before) * wide, m1 = (v[k] - v[i]) / (after - a) * wide;
            return (2f * t3 - 3f * t2 + 1f) * v[i] + (t3 - 2f * t2 + t) * m0 + (3f * t2 - 2f * t3) * v[j] + (t3 - t2) * m1;
        }

        // The jump, from push-off (0) to touching down (1). It ends in the pose in which a running stride begins.
        private static readonly float[] JumpAt = { 0f, 0.14f, 0.34f, 0.56f, 0.80f, 1f };
        private static readonly float[] JumpHip = { 0.84f, 0.98f, 0.98f, 0.97f, 0.95f, 0.89f };
        private static readonly float[] JumpLean = { 21f, 9f, 17f, 25f, 20f, 15f };
        private static readonly float[] LeadThigh = { 52f, 86f, 92f, 80f, 48f, 27f };
        private static readonly float[] LeadKnee = { 94f, 92f, 62f, 34f, 14f, 20f };
        private static readonly float[] TrailThigh = { -18f, -38f, -20f, 4f, 6f, 8f };
        private static readonly float[] TrailKnee = { 24f, 10f, 62f, 104f, 108f, 98f };
        private static readonly float[] ArmAhead = { -10f, 48f, 62f, 54f, 30f, 7f };
        private static readonly float[] ElbowAhead = { 80f, 70f, 52f, 48f, 66f, 82f };
        private static readonly float[] ArmBehind = { 10f, -34f, -50f, -44f, -28f, -14f };
        private static readonly float[] ElbowBehind = { 84f, 62f, 44f, 42f, 60f, 80f };

        /// <summary>A smooth curve through the points, from the first to the last.</summary>
        private static float Along(float[] at, float[] v, float p)
        {
            int n = at.Length, i = 0;
            p = Mathf.Clamp(p, at[0], at[n - 1]);
            while (i < n - 2 && p > at[i + 1]) i++;
            float wide = at[i + 1] - at[i], t = (p - at[i]) / wide, t2 = t * t, t3 = t2 * t;
            float m0 = i > 0 ? (v[i + 1] - v[i - 1]) / (at[i + 1] - at[i - 1]) * wide : v[1] - v[0];
            float m1 = i + 2 < n ? (v[i + 2] - v[i]) / (at[i + 2] - at[i]) * wide : v[n - 1] - v[n - 2];
            return (2f * t3 - 3f * t2 + 1f) * v[i] + (t3 - 2f * t2 + t) * m0 + (3f * t2 - 2f * t3) * v[i + 1] + (t3 - t2) * m1;
        }

        private static float Soft(float from, float to, float at) { return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, at)); }

        private void Pose(float hip, float lean, float thighL, float kneeL, float thighR, float kneeR, float armL, float elbowL, float outL, float nod, float cape)
        {
            _goal[Hip] = hip; _goal[Lean] = lean; _goal[Twist] = 0f;
            _goal[ThighL] = thighL; _goal[KneeL] = kneeL; _goal[ThighR] = thighR; _goal[KneeR] = kneeR;
            _goal[ArmL] = armL; _goal[ElbowL] = elbowL; _goal[OutL] = outL;
            // The right arm keeps hold of the bolt.
            _goal[ArmR] = 30f; _goal[ElbowR] = 72f; _goal[OutR] = 38f;
            _goal[Nod] = nod; _goal[Turn] = 0f; _goal[Cape] = cape;
            _goal[Swing] = _goal[Sway] = 0f;
        }

        /// <summary>Lets the right leg do what was written for the left.</summary>
        private void SwapLegs()
        {
            float thigh = _goal[ThighL], knee = _goal[KneeL];
            _goal[ThighL] = _goal[ThighR]; _goal[KneeL] = _goal[KneeR];
            _goal[ThighR] = thigh; _goal[KneeR] = knee;
        }

        private void Set(Act act, float speed)
        {
            float t = _time, u = _since;
            switch (act)
            {
                case Act.Run:
                    float fast = Mathf.InverseLerp(9f, 22f, speed), big = Mathf.Lerp(0.92f, 1.12f, fast), other = Mathf.Repeat(_stride + 0.5f, 1f);
                    float left = Cycle(StrideThigh, _stride) * big, right = Cycle(StrideThigh, other) * big;
                    float apart = (left - right) / 80f;
                    // Lowest while a foot is under the body, highest in the moment both feet are off the ground.
                    float rise = 0.5f - 0.5f * Mathf.Cos((_stride - 0.13f) * 4f * Mathf.PI);
                    Pose(0.862f + 0.066f * rise * big, Mathf.Lerp(13f, 21f, fast) - 2.5f * rise,
                        left, Cycle(StrideKnee, _stride), right, Cycle(StrideKnee, other),
                        -4f - 44f * apart, 86f - 20f * apart, 12f, -7f, Mathf.Lerp(34f, 56f, fast) + 6f * rise);
                    _goal[Twist] = -19f * apart;
                    _goal[Swing] = 8f * apart;
                    _goal[Sway] = -3.5f * Mathf.Cos((_stride - 0.13f) * 2f * Mathf.PI);
                    // The arm with the bolt pumps too, but less, so that the bolt stays steady.
                    _goal[ArmR] = 30f + 13f * apart; _goal[ElbowR] = 74f + 9f * apart;
                    break;
                case Act.Jump:
                    // One flowing hurdle that follows the jump itself: push off, lead knee up and out over the
                    // obstacle, trailing foot folded behind, then the lead foot reaches down into the next stride.
                    float p = _part;
                    Pose(Along(JumpAt, JumpHip, p), Along(JumpAt, JumpLean, p), Along(JumpAt, LeadThigh, p), Along(JumpAt, LeadKnee, p), Along(JumpAt, TrailThigh, p), Along(JumpAt, TrailKnee, p),
                        Along(JumpAt, _rightLeads ? ArmAhead : ArmBehind, p), Along(JumpAt, _rightLeads ? ElbowAhead : ElbowBehind, p), 14f + 20f * Mathf.Sin(p * Mathf.PI),
                        -5f + 9f * p, Mathf.Lerp(16f, 78f, Soft(0.15f, 0.85f, p)));
                    if (_rightLeads) SwapLegs();
                    float over = Mathf.Sin(p * Mathf.PI);
                    _goal[Twist] = (_rightLeads ? 12f : -12f) * over;
                    _goal[Swing] = (_rightLeads ? -7f : 7f) * over;
                    _goal[ArmR] = 32f + 22f * over; _goal[ElbowR] = 72f - 14f * over; _goal[OutR] = 38f + 10f * over;
                    break;
                case Act.Slide:
                    // Down on one hip, lead leg out in front, the other folded under, a hand trailing on the stones.
                    // The last part gathers the feet, so that the first stride comes out of it by itself. The head stays
                    // below 1.25 m until the slide is over, because there may still be a sheet above it.
                    float up = Soft(0.72f, 1f, _part), shiver = Choices.Calm ? 0f : Mathf.Sin(t * 31f) * (1f - up);
                    Pose(Mathf.Lerp(0.235f, 0.40f, up) + 0.006f * shiver, Mathf.Lerp(-40f, 14f, up) + 3f * Mathf.Sin(u * 7f) * (1f - up), Mathf.Lerp(84f, 88f, up) + 1.5f * shiver, Mathf.Lerp(7f, 110f, up),
                        Mathf.Lerp(66f, 22f, up), Mathf.Lerp(104f, 108f, up), Mathf.Lerp(-58f, -20f, up), Mathf.Lerp(16f, 70f, up) + 2f * shiver, Mathf.Lerp(38f, 14f, up),
                        Mathf.Lerp(30f, -4f, up), Mathf.Lerp(96f, 44f, up));
                    _goal[Swing] = 20f * (1f - up); _goal[Twist] = -12f * (1f - up); _goal[Sway] = -7f * (1f - up);
                    _goal[ArmR] = Mathf.Lerp(48f, 30f, up); _goal[ElbowR] = Mathf.Lerp(46f, 74f, up);
                    break;
                case Act.Glide:
                    float kick = Mathf.Sin(t * 5f) * 9f;
                    Pose(0.95f, 22f, -26f + kick, 24f, -34f - kick, 30f, 158f, 14f, 24f, -20f, 58f + 10f * Mathf.Sin(t * 14f));
                    break;
                case Act.Tumble:
                    Pose(0.92f, 10f, 45f + 40f * Mathf.Sin(t * 17f), 40f, 30f - 45f * Mathf.Sin(t * 19f), 50f, 150f + 30f * Mathf.Sin(t * 21f), 20f, 60f, 0f, 90f);
                    FreeArm(145f + 32f * Mathf.Cos(t * 20f), 20f, 60f);
                    break;
                case Act.Sit:
                    Pose(0.17f, -12f + 3f * Mathf.Sin(t * 2.2f), 78f, 18f, 88f, 40f, -34f, 8f, 28f, 14f + 6f * Mathf.Sin(t * 2.2f), 6f);
                    FreeArm(-34f, 8f, 28f);
                    _goal[Turn] = 16f * Mathf.Sin(t * 1.6f);
                    break;
                case Act.Tug:
                    Pose(0.80f, -16f + 5f * Mathf.Sin(t * 15f), 40f, 40f, -10f, 42f, 142f, 14f, 14f, -34f, 8f);
                    FreeArm(142f, 14f, 14f);
                    break;
                default:
                    // Standing still, breathing, with a look over the shoulder now and then.
                    Pose(0.90f + 0.012f * Mathf.Sin(t * 2.4f), 5f, 14f, 18f, -8f, 10f, 4f + 3f * Mathf.Sin(t * 2.4f), 26f, 14f, 0f, 10f + 4f * Mathf.Sin(t * 1.7f));
                    _goal[Turn] = 26f * Mathf.SmoothStep(-1f, 1f, 0.5f + Mathf.Sin(t * 0.9f));
                    break;
            }
        }

        private void FreeArm(float swing, float elbow, float sideways) { _goal[ArmR] = swing; _goal[ElbowR] = elbow; _goal[OutR] = sideways; }

        private void Apply()
        {
            float sink = Mathf.Clamp(-_sink, 0f, 0.22f), thigh = sink * 230f, knee = sink * 470f;
            // Crossing lanes: a bound to the side. The leading leg reaches for the new lane, the other pushes away
            // from the old one, the chest turns with it, and the head stays level.
            float cut = Mathf.Clamp(_cut, -1f, 1f), hard = Mathf.Abs(cut), right = Mathf.Max(0f, cut), left = Mathf.Max(0f, -cut);
            _hips.localPosition = new Vector3(0f, _pose[Hip] + _sink + 0.035f * hard, 0f);
            _hips.localRotation = Quaternion.Euler(0f, _pose[Swing], _pose[Sway]);
            _torso.localRotation = Quaternion.Euler(_pose[Lean] + sink * 70f, _pose[Twist] + 14f * cut, -_pose[Sway] * 1.4f + 5f * cut);
            _head.localRotation = Quaternion.Euler(-_pose[Lean] * 0.55f + _pose[Nod] - sink * 45f, _pose[Turn] - _pose[Twist] - _pose[Swing] - 8f * cut, 9f * cut);
            _thigh[0].localRotation = Quaternion.Euler(-_pose[ThighL] - thigh, 0f, -26f * left - 13f * right);
            _thigh[1].localRotation = Quaternion.Euler(-_pose[ThighR] - thigh, 0f, 26f * right + 13f * left);
            _shin[0].localRotation = Quaternion.Euler(_pose[KneeL] + knee, 0f, 0f);
            _shin[1].localRotation = Quaternion.Euler(_pose[KneeR] + knee, 0f, 0f);
            _arm[0].localRotation = Quaternion.Euler(-_pose[ArmL], 0f, -_pose[OutL] - 24f * hard);
            _arm[1].localRotation = Quaternion.Euler(-_pose[ArmR], 0f, _pose[OutR]);
            _fore[0].localRotation = Quaternion.Euler(-_pose[ElbowL], 0f, 0f);
            _fore[1].localRotation = Quaternion.Euler(-_pose[ElbowR], -18f, 0f);
            _cape.localRotation = Quaternion.Euler(_tail * 0.7f - _pose[Lean] * 0.3f, _tailSide * 0.8f, 0f);
            _capeEnd.localRotation = Quaternion.Euler(_tail * 0.45f + _tailSpeed * 0.02f, _tailSide * 0.7f, 0f);
        }

        /// <summary>Two scarf ends trail behind like ribbons. Call after the hero has been placed.</summary>
        public void Trail(Vector3 back, float speed, float dt)
        {
            Vector3 neck = _neck.position - _root.parent.position;
            Vector3 right = Vector3.Cross(Vector3.up, -back);
            for (int tail = 0; tail < 2; tail++)
            {
                int first = tail * (ScarfParts + 1);
                Vector3 anchor = neck + right * (tail == 0 ? -0.06f : 0.05f) + back * 0.04f;
                if (_scarfLoose) for (int i = 0; i <= ScarfParts; i++) _knots[first + i] = anchor + back * (ScarfPart * i);
                _knots[first] = anchor;
                for (int i = 1; i <= ScarfParts; i++)
                {
                    float wave = Mathf.Sin(_time * 11f - i * 0.95f + tail * 1.7f);
                    Vector3 wind = back * (1f + speed * 0.55f) + Vector3.down * 2.6f + right * (wave * 1.3f + (tail == 0 ? -0.6f : 0.5f)) + Vector3.up * (wave * 0.9f);
                    Vector3 to = _knots[first + i] + wind * Mathf.Min(dt, 0.05f) - _knots[first + i - 1];
                    if (to.sqrMagnitude < 1e-6f) to = back;
                    _knots[first + i] = _knots[first + i - 1] + to.normalized * ScarfPart;
                }
            }
            _scarfLoose = false;
            Weave(right);
        }

        /// <summary>Draws both scarf ends as smooth, tapering ribbons through their knots.</summary>
        private void Weave(Vector3 right)
        {
            Vector3 low = Vector3.positiveInfinity, high = Vector3.negativeInfinity;
            for (int tail = 0; tail < 2; tail++)
            {
                int first = tail * (ScarfParts + 1);
                for (int k = 0; k < ScarfSlices; k++)
                {
                    float at = k / (float)(ScarfSlices - 1) * ScarfParts;
                    int i = Mathf.Min((int)at, ScarfParts - 1);
                    float t = at - i;
                    Vector3 b = _knots[first + i], c = _knots[first + i + 1];
                    Vector3 a = i > 0 ? _knots[first + i - 1] : b * 2f - c, d = i + 2 <= ScarfParts ? _knots[first + i + 2] : c * 2f - b;
                    Vector3 p = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
                    Vector3 way = 0.5f * (c - a + (4f * a - 10f * b + 8f * c - 2f * d) * t + (9f * b - 3f * a - 9f * c + 3f * d) * (t * t));
                    float roll = Mathf.Sin(_time * 7f - k * 0.55f + tail * 2f) * 0.5f;      // the cloth twists as it streams
                    Vector3 up = Vector3.Cross(way, right).normalized;
                    Vector3 across = (right * Mathf.Cos(roll) + up * Mathf.Sin(roll)).normalized;
                    up = Vector3.Cross(way, across).normalized;
                    float wide = Mathf.Lerp(0.045f, 0.075f, k / (float)ScarfSlices), thin = 0.011f;
                    int v = (tail * ScarfSlices + k) * 4;
                    Put(v, p, -across * wide, up * thin);
                    Put(v + 1, p, -across * wide, -up * thin);
                    Put(v + 2, p, across * wide, -up * thin);
                    Put(v + 3, p, across * wide, up * thin);
                    low = Vector3.Min(low, p);
                    high = Vector3.Max(high, p);
                }
            }
            _scarf.vertices = _scarfPoints;
            _scarf.normals = _scarfNormals;
            _scarf.bounds = new Bounds((low + high) * 0.5f, high - low + Vector3.one * 0.4f);
        }

        private void Put(int corner, Vector3 middle, Vector3 sideways, Vector3 off)
        {
            _scarfPoints[corner] = middle + sideways + off;
            _scarfNormals[corner] = (sideways * 4f + off * 60f).normalized;
        }
    }
}
