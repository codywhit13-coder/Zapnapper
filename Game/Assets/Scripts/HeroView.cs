using UnityEngine;

namespace Runner.Game
{
    /// <summary>
    /// The thief: a grown-up in a turquoise hood with a long scarf. Moves by
    /// blending between poses, so no animation files are needed.
    /// </summary>
    public sealed class HeroView
    {
        public enum Act { Idle, Run, Jump, Fall, Slide, Glide, Tumble, Sit, Tug }

        // One number per joint. Limbs: degrees swung forwards. Knees and elbows: degrees bent.
        private const int Hip = 0, Lean = 1, Twist = 2, ThighL = 3, KneeL = 4, ThighR = 5, KneeR = 6, ArmL = 7, ElbowL = 8,
            OutL = 9, ArmR = 10, ElbowR = 11, OutR = 12, Nod = 13, Turn = 14, Cape = 15, Joints = 16;

        private const int ScarfParts = 6;
        private const float ScarfPart = 0.17f;

        private static readonly Color Hood = Rgb(0x36D9C6), HoodDark = Rgb(0x1E9C98), Jacket = Rgb(0x4A3A86), Trousers = Rgb(0x5B4A94),
            Boot = Rgb(0xF2B27C), Sole = Rgb(0x6B4436), Skin = Rgb(0xF2C3A0), Coral = Rgb(0xFF6B5E), Glove = Rgb(0xFF8A78), Mask = Rgb(0x2A1B45);

        private readonly float[] _pose = new float[Joints];
        private readonly float[] _goal = new float[Joints];

        public readonly Transform Body;         // turns and tips the whole figure about its feet
        private readonly Transform _hips, _torso, _head, _cape, _capeEnd;
        private readonly Transform[] _thigh = new Transform[2], _shin = new Transform[2], _arm = new Transform[2], _fore = new Transform[2];
        private readonly Transform _neck;
        private readonly Transform[] _scarf = new Transform[ScarfParts * 2];
        private readonly Vector3[] _knots = new Vector3[(ScarfParts + 1) * 2];
        public readonly Transform Hug;          // where the bolt sits
        private readonly Transform _root;

        private float _stride, _time;
        private bool _scarfLoose = true;

        private static Color Rgb(int hex) { return new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f, 1f); }

        public HeroView(Shapes shapes, Transform hero)
        {
            _root = hero;
            Body = Joint(hero, "Body", Vector3.zero);
            _hips = Joint(Body, "Hips", new Vector3(0f, 0.92f, 0f));
            _torso = Joint(_hips, "Torso", Vector3.zero);
            shapes.Part(TorsoMesh(), _torso, Vector3.zero);
            _neck = Joint(_torso, "Neck", new Vector3(0f, 0.6f, -0.02f));
            _head = Joint(_torso, "Head", new Vector3(0f, 0.62f, 0f));
            shapes.Part(HeadMesh(), _head, Vector3.zero);

            _cape = Joint(_torso, "Cape", new Vector3(0f, 0.55f, -0.17f));
            shapes.Part(CapeMesh(0.44f, 0.60f, 0.40f, true), _cape, Vector3.zero);
            _capeEnd = Joint(_cape, "Cape end", new Vector3(0f, -0.38f, 0f));
            shapes.Part(CapeMesh(0.60f, 0.74f, 0.38f, false), _capeEnd, Vector3.zero);

            Mesh thigh = Limb(Trousers, 0.125f, 0.095f, 0.42f), shin = ShinMesh();
            Mesh arm = Limb(Jacket, 0.095f, 0.075f, 0.30f), fore = ForeMesh();
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                _thigh[i] = Joint(_hips, "Thigh", new Vector3(side * 0.125f, 0f, 0f));
                shapes.Part(thigh, _thigh[i], Vector3.zero);
                _shin[i] = Joint(_thigh[i], "Shin", new Vector3(0f, -0.41f, 0f));
                shapes.Part(shin, _shin[i], Vector3.zero);
                _arm[i] = Joint(_torso, "Arm", new Vector3(side * 0.27f, 0.50f, 0f));
                shapes.Part(arm, _arm[i], Vector3.zero);
                _fore[i] = Joint(_arm[i], "Forearm", new Vector3(0f, -0.29f, 0f));
                shapes.Part(fore, _fore[i], Vector3.zero);
            }
            Hug = Joint(_torso, "Hug", new Vector3(0.34f, 0.36f, -0.20f));

            Mesh piece = new Sculpt().Paint(Coral, 0.25f).Box(0f, 0f, 0f, 0.15f, 0.035f, ScarfPart * 1.18f).Done("scarf");
            for (int i = 0; i < _scarf.Length; i++) _scarf[i] = shapes.Part(piece, hero.parent, Vector3.zero);
            Begin();
        }

        private static Transform Joint(Transform parent, string name, Vector3 at)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            return t;
        }

        // ------------------------------------------------------------ parts

        private static Mesh TorsoMesh()
        {
            var s = new Sculpt();
            s.Paint(Trousers).Loft(new[] { Sculpt.Circle(10, 0.17f, 0.13f), Sculpt.Circle(10, 0.20f, 0.15f) }, new[] { -0.10f, 0.08f }, true);
            s.Paint(Rgb(0xE0A24E)).Loft(new[] { Sculpt.Circle(10, 0.21f, 0.16f), Sculpt.Circle(10, 0.21f, 0.16f) }, new[] { 0.05f, 0.11f }, true);
            s.Paint(Jacket).Loft(new[] { Sculpt.Circle(10, 0.19f, 0.145f), Sculpt.Circle(10, 0.25f, 0.17f), Sculpt.Circle(10, 0.26f, 0.17f), Sculpt.Circle(10, 0.12f, 0.11f) },
                new[] { 0.10f, 0.32f, 0.48f, 0.60f }, true);
            // Scarf round the neck.
            s.Paint(Coral, 0.25f).Loft(new[] { Sculpt.Circle(10, 0.15f, 0.14f), Sculpt.Circle(10, 0.20f, 0.19f), Sculpt.Circle(10, 0.15f, 0.14f) }, new[] { 0.53f, 0.60f, 0.67f }, true);
            // A satchel for smaller thefts.
            s.Paint(Rgb(0xC98A4B)).Box(-0.24f, 0.0f, 0.02f, 0.12f, 0.24f, 0.26f, 0.03f);
            return s.Done("torso");
        }

        private static Mesh HeadMesh()
        {
            var s = new Sculpt();
            s.Paint(Skin).Ball(0f, 0.21f, 0.045f, 0.185f, 0.21f, 0.185f, 12);
            // Hood: a big soft ball open at the front, with a droopy point.
            s.Paint(Hood).Ball(0f, 0.235f, -0.045f, 0.245f, 0.255f, 0.235f, 14);
            s.At(0f, 0.40f, -0.16f, -128f).Paint(Hood).Loft(new[] { Sculpt.Circle(9, 0.16f, 0.15f), Sculpt.Circle(9, 0.085f, 0.08f), Sculpt.Circle(9, 0.012f, 0.012f) }, new[] { -0.05f, 0.16f, 0.36f }, true);
            s.At(0f, 0f, 0f).Paint(HoodDark).Loft(new[] { Sculpt.Circle(12, 0.17f, 0.16f), Sculpt.Circle(12, 0.24f, 0.22f), Sculpt.Circle(12, 0.21f, 0.2f) }, new[] { 0.0f, 0.045f, 0.11f }, true);
            // Mask, eyes, nose and a crooked smile, for the moments you see the face.
            s.Paint(Mask).Ball(0f, 0.245f, 0.10f, 0.172f, 0.062f, 0.142f, 10);
            s.Paint(Color.white, 0.6f).Ball(-0.07f, 0.245f, 0.205f, 0.046f, 0.046f, 0.04f, 8).Ball(0.07f, 0.245f, 0.205f, 0.046f, 0.046f, 0.04f, 8);
            s.Paint(Mask).Ball(-0.062f, 0.243f, 0.238f, 0.022f, 0.026f, 0.014f, 6).Ball(0.078f, 0.243f, 0.238f, 0.022f, 0.026f, 0.014f, 6);
            s.Paint(Rgb(0xE5A583)).Ball(0f, 0.185f, 0.235f, 0.034f, 0.034f, 0.04f, 7);
            s.Paint(Rgb(0x8E3B46)).Bar(-0.03f, 0.112f, 0.075f, 0.135f, 0.02f, 0.218f, 0.02f);
            return s.Done("head");
        }

        private static Mesh CapeMesh(float top, float bottom, float length, bool collar)
        {
            var s = new Sculpt();
            int first = s.Count;
            s.Paint(Hood).Loft(new[] { Sculpt.Rect(bottom / 2f, 0.022f), Sculpt.Rect(top / 2f, 0.022f) }, new[] { -length, 0.02f });
            if (collar) s.Paint(HoodDark).Box(0f, 0.02f, 0.02f, top + 0.04f, 0.07f, 0.12f, 0.02f);
            else s.Paint(Rgb(0xF6E3B0)).Box(0f, -length + 0.03f, 0f, bottom, 0.05f, 0.055f);
            s.Fade(first, -length, 0f, collar ? new Color(0.9f, 0.9f, 0.95f) : new Color(0.75f, 0.76f, 0.86f));
            return s.Done("cape");
        }

        /// <summary>Hangs down from its joint.</summary>
        private static Mesh Limb(Color color, float top, float bottom, float length)
        {
            return new Sculpt().Paint(color).Loft(new[]
            {
                Sculpt.Circle(8, bottom * 0.7f, bottom * 0.7f), Sculpt.Circle(8, bottom, bottom), Sculpt.Circle(8, top, top), Sculpt.Circle(8, top * 0.6f, top * 0.6f)
            }, new[] { -length - 0.05f, -length, -0.02f, 0.06f }, true).Done("limb");
        }

        private static Mesh ShinMesh()
        {
            var s = new Sculpt();
            s.Paint(Trousers).Loft(new[] { Sculpt.Circle(8, 0.085f, 0.085f), Sculpt.Circle(8, 0.10f, 0.10f) }, new[] { -0.2f, 0.02f }, true);
            s.Paint(Boot, 0.12f).Loft(new[] { Sculpt.Circle(8, 0.09f, 0.09f), Sculpt.Circle(8, 0.115f, 0.115f), Sculpt.Circle(8, 0.13f, 0.13f) }, new[] { -0.42f, -0.24f, -0.17f }, true);
            s.Box(0f, -0.42f, 0.07f, 0.19f, 0.13f, 0.34f, 0.045f);
            s.Paint(Sole).Box(0f, -0.49f, 0.07f, 0.2f, 0.045f, 0.36f);
            return s.Done("shin");
        }

        private static Mesh ForeMesh()
        {
            var s = new Sculpt();
            s.Paint(Jacket).Loft(new[] { Sculpt.Circle(8, 0.065f, 0.065f), Sculpt.Circle(8, 0.08f, 0.08f) }, new[] { -0.2f, 0.03f }, true);
            s.Paint(Glove, 0.12f).Loft(new[] { Sculpt.Circle(8, 0.07f, 0.07f), Sculpt.Circle(8, 0.09f, 0.09f) }, new[] { -0.24f, -0.17f }, true).Ball(0f, -0.29f, 0.01f, 0.085f, 0.09f, 0.085f, 8);
            return s.Done("forearm");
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

        /// <summary>Lifts the bolt clear of the ground while sliding.</summary>
        public void HoldBolt(Transform bolt, float slide, float air)
        {
            bolt.localPosition = Vector3.Lerp(Vector3.zero, new Vector3(-0.02f, 0.22f, 0.42f), slide) + new Vector3(0.05f, 0.05f, 0f) * air;
        }

        /// <summary>Which foot is about to land: changes sign once per step.</summary>
        public float Step { get { return Mathf.Sin(_stride); } }

        private void Pose(float hip, float lean, float thighL, float kneeL, float thighR, float kneeR, float armL, float elbowL, float outL, float nod, float cape)
        {
            _goal[Hip] = hip; _goal[Lean] = lean; _goal[Twist] = 0f;
            _goal[ThighL] = thighL; _goal[KneeL] = kneeL; _goal[ThighR] = thighR; _goal[KneeR] = kneeR;
            _goal[ArmL] = armL; _goal[ElbowL] = elbowL; _goal[OutL] = outL;
            // The right arm keeps hold of the bolt.
            _goal[ArmR] = 26f; _goal[ElbowR] = 105f; _goal[OutR] = 34f;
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
                Vector3 anchor = neck + right * (tail == 0 ? -0.09f : 0.03f) + back * 0.16f;
                if (_scarfLoose) for (int i = 0; i <= ScarfParts; i++) _knots[first + i] = anchor + back * (ScarfPart * i);
                _knots[first] = anchor;
                for (int i = 1; i <= ScarfParts; i++)
                {
                    float wave = Mathf.Sin(_time * 11f - i * 0.95f + tail * 1.7f);
                    Vector3 wind = back * (1f + speed * 0.55f) + Vector3.down * 2.6f + right * (wave * 1.3f + (tail == 0 ? -0.6f : 0.5f)) + Vector3.up * (wave * 0.9f);
                    Vector3 to = _knots[first + i] + wind * Mathf.Min(dt, 0.05f) - _knots[first + i - 1];
                    if (to.sqrMagnitude < 1e-6f) to = back;
                    _knots[first + i] = _knots[first + i - 1] + to.normalized * ScarfPart;
                    Transform part = _scarf[tail * ScarfParts + i - 1];
                    part.localPosition = (_knots[first + i] + _knots[first + i - 1]) * 0.5f;
                    part.localRotation = Quaternion.LookRotation(_knots[first + i] - _knots[first + i - 1], Vector3.up);
                }
            }
            _scarfLoose = false;
        }
    }
}
