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
        public enum Act { Idle, Run, Jump, Fall, Slide, Glide, Tumble, Sit, Tug }

        // One number per joint. Limbs: degrees swung forwards. Knees and elbows: degrees bent.
        private const int Hip = 0, Lean = 1, Twist = 2, ThighL = 3, KneeL = 4, ThighR = 5, KneeR = 6, ArmL = 7, ElbowL = 8,
            OutL = 9, ArmR = 10, ElbowR = 11, OutR = 12, Nod = 13, Turn = 14, Cape = 15, Joints = 16;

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

        private float _stride, _time;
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
            Set(Act.Run, 0f);
            _goal.CopyTo(_pose, 0);
            Body.localPosition = Vector3.zero;
            Body.localRotation = Quaternion.identity;
            _stride = 0f;
            _scarfLoose = true;
            Apply();
        }

        /// <summary>Moves towards the pose for what is happening now.</summary>
        public void Move(Act act, float metres, float speed, float dt)
        {
            _time += dt;
            // Longer steps at higher speed, as a real runner does.
            _stride += metres * Mathf.PI / Mathf.Lerp(1.95f, 2.9f, Mathf.InverseLerp(9f, 20f, speed));
            Set(act, speed);
            float quick = act == Act.Run ? 22f : act == Act.Glide || act == Act.Idle ? 9f : 26f;
            float follow = 1f - Mathf.Exp(-dt * quick);
            for (int i = 0; i < Joints; i++) _pose[i] = Mathf.Lerp(_pose[i], _goal[i], follow);
            Apply();
        }

        /// <summary>Which foot is about to land: changes sign once per step.</summary>
        public float Step { get { return Mathf.Sin(_stride); } }

        private void Pose(float hip, float lean, float thighL, float kneeL, float thighR, float kneeR, float armL, float elbowL, float outL, float nod, float cape)
        {
            _goal[Hip] = hip; _goal[Lean] = lean; _goal[Twist] = 0f;
            _goal[ThighL] = thighL; _goal[KneeL] = kneeL; _goal[ThighR] = thighR; _goal[KneeR] = kneeR;
            _goal[ArmL] = armL; _goal[ElbowL] = elbowL; _goal[OutL] = outL;
            // The right arm keeps hold of the bolt.
            _goal[ArmR] = 30f; _goal[ElbowR] = 72f; _goal[OutR] = 52f;
            _goal[Nod] = nod; _goal[Turn] = 0f; _goal[Cape] = cape;
        }

        private void Set(Act act, float speed)
        {
            float s = Mathf.Sin(_stride), c = Mathf.Cos(_stride), t = _time;
            switch (act)
            {
                case Act.Run:
                    float fast = Mathf.InverseLerp(9f, 20f, speed), reach = Mathf.Lerp(40f, 52f, fast);
                    Pose(0.90f + 0.055f * Mathf.Abs(c), Mathf.Lerp(13f, 20f, fast),
                        12f + reach * s, 16f + 82f * Mathf.Max(0f, c), 12f - reach * s, 16f + 82f * Mathf.Max(0f, -c),
                        -6f - 48f * s, 82f, 12f, -8f, Mathf.Lerp(34f, 56f, fast) + 7f * Mathf.Sin(t * 13f));
                    _goal[Twist] = -9f * s;
                    break;
                case Act.Jump: Pose(0.98f, 6f, 82f, 92f, 18f, 62f, 125f, 30f, 28f, -4f, 20f + 6f * Mathf.Sin(t * 12f)); break;
                case Act.Fall: Pose(0.96f, 4f, 40f, 50f, -14f, 46f, 95f, 26f, 62f, 8f, 95f + 9f * Mathf.Sin(t * 17f)); break;
                case Act.Slide:
                    Pose(0.27f, -52f, 88f, 12f, 66f, 78f, -62f, 18f, 32f, 42f, 8f);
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
            _hips.localPosition = new Vector3(0f, _pose[Hip], 0f);
            _torso.localRotation = Quaternion.Euler(_pose[Lean], _pose[Twist], 0f);
            _head.localRotation = Quaternion.Euler(-_pose[Lean] * 0.55f + _pose[Nod], _pose[Turn] - _pose[Twist], 0f);
            _thigh[0].localRotation = Quaternion.Euler(-_pose[ThighL], 0f, 0f);
            _thigh[1].localRotation = Quaternion.Euler(-_pose[ThighR], 0f, 0f);
            _shin[0].localRotation = Quaternion.Euler(_pose[KneeL], 0f, 0f);
            _shin[1].localRotation = Quaternion.Euler(_pose[KneeR], 0f, 0f);
            _arm[0].localRotation = Quaternion.Euler(-_pose[ArmL], 0f, -_pose[OutL]);
            _arm[1].localRotation = Quaternion.Euler(-_pose[ArmR], 0f, _pose[OutR]);
            _fore[0].localRotation = Quaternion.Euler(-_pose[ElbowL], 0f, 0f);
            _fore[1].localRotation = Quaternion.Euler(-_pose[ElbowR], -18f, 0f);
            _cape.localRotation = Quaternion.Euler(_pose[Cape] * 0.7f - _pose[Lean] * 0.3f, 0f, 0f);
            _capeEnd.localRotation = Quaternion.Euler(_pose[Cape] * 0.45f, 0f, 0f);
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
