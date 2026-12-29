using System.Collections.Generic;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>Plain coloured shapes, reused instead of created and destroyed.</summary>
    public sealed class Shapes
    {
        // Hazard colours differ in brightness as well as hue, so they stay
        // distinct with every common type of colour blindness.
        public static readonly Color Sky = Rgb(0x2A, 0x1B, 0x4D);
        public static readonly Color Floor = Rgb(0x5A, 0x4A, 0x86);
        public static readonly Color Cliff = Rgb(0x3A, 0x2C, 0x5F);
        public static readonly Color Stripe = Rgb(0x73, 0x62, 0xA3);
        public static readonly Color Lamp = Rgb(0xFF, 0xC9, 0x7A);
        public static readonly Color Edge = Rgb(0xFF, 0xFF, 0xFF);
        public static readonly Color Low = Rgb(0xF5, 0xE6, 0x42);
        public static readonly Color High = Rgb(0x5B, 0xC4, 0xF5);
        public static readonly Color Block = Rgb(0xE8, 0x5D, 0x0C);
        public static readonly Color Sign = Rgb(0xFF, 0xFF, 0xFF);
        public static readonly Color CornerFloor = Rgb(0x2F, 0x8F, 0x83);
        public static readonly Color Hero = Rgb(0xF2, 0xF0, 0xFF);
        public static readonly Color Bolt = Rgb(0xFF, 0xC4, 0x1F);
        public static readonly Color DullBolt = Rgb(0xB9, 0x8A, 0x2E);
        public static readonly Color FullBolt = Rgb(0xFF, 0xF2, 0x9A);
        public static readonly Color Spark = Rgb(0xFF, 0xD8, 0x4A);
        public static readonly Color Ring = Rgb(0x7D, 0xF5, 0xC8);
        public static readonly Color Bridge = Rgb(0xB0, 0x86, 0x5C);
        public static readonly Color Wing = Rgb(0xFF, 0x8F, 0xB8);
        public static readonly Color Cloud = Rgb(0xA9, 0xA4, 0xBE);

        private const int SpareBoxes = 400;

        private readonly Shader _shader;
        private readonly Mesh[] _meshes = new Mesh[3];
        private readonly Dictionary<Color, Material> _materials = new Dictionary<Color, Material>();
        private readonly Stack<GameObject> _spareBoxes = new Stack<GameObject>();
        private readonly Transform _root;

        // Never read. iPhone builds drop engine parts that no code mentions, and
        // CreatePrimitive needs these three to make its shapes.
        private BoxCollider KeepBox { get; set; }
        private SphereCollider KeepSphere { get; set; }
        private CapsuleCollider KeepCapsule { get; set; }

        public Shapes(Transform root)
        {
            _root = root;
            _shader = Resources.Load<Shader>("Flat");
            _meshes[0] = MeshOf(PrimitiveType.Cube);
            _meshes[1] = MeshOf(PrimitiveType.Sphere);
            _meshes[2] = MeshOf(PrimitiveType.Capsule);
            // Made up front, so the first glide does not have to create its rings in one go.
            for (int i = 0; i < SpareBoxes; i++) ReturnBox(Make(0, Ring, _root));
            Shader.SetGlobalColor("_RunnerSky", Sky);
            Shader.SetGlobalVector("_RunnerHaze", new Vector4(70f, 145f, 0f, 0f));
        }

        private static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f, 1f); }

        private static Mesh MeshOf(PrimitiveType type)
        {
            GameObject temp = GameObject.CreatePrimitive(type);
            Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            Object.Destroy(temp);
            return mesh;
        }

        private Material MaterialFor(Color color)
        {
            Material material;
            if (!_materials.TryGetValue(color, out material))
            {
                material = new Material(_shader);
                material.color = color;
                material.enableInstancing = true;
                _materials.Add(color, material);
            }
            return material;
        }

        /// <summary>A material of its own, for something that changes colour while playing.</summary>
        public Material OwnMaterial(Color color)
        {
            var material = new Material(_shader);
            material.color = color;
            return material;
        }

        private GameObject Make(int mesh, Color color, Transform parent)
        {
            var go = new GameObject("shape");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = _meshes[mesh];
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = MaterialFor(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>A permanent part of a character.</summary>
        public Transform Part(PrimitiveType type, Color color, Transform parent, Vector3 position, Vector3 scale)
        {
            int mesh = type == PrimitiveType.Sphere ? 1 : type == PrimitiveType.Capsule ? 2 : 0;
            Transform t = Make(mesh, color, parent).transform;
            t.localPosition = position;
            t.localScale = scale;
            return t;
        }

        /// <summary>A reusable box for the course.</summary>
        public GameObject TakeBox(Color color, Vector3 position, Quaternion rotation, Vector3 size)
        {
            GameObject go;
            if (_spareBoxes.Count > 0)
            {
                go = _spareBoxes.Pop();
                go.GetComponent<MeshRenderer>().sharedMaterial = MaterialFor(color);
                go.SetActive(true);
            }
            else
            {
                go = Make(0, color, _root);
            }
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = size;
            return go;
        }

        public void ReturnBox(GameObject go)
        {
            go.SetActive(false);
            _spareBoxes.Push(go);
        }
    }
}
