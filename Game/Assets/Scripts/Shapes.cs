using System.Collections.Generic;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>The colours, the one material, and models that are reused instead of created and destroyed.</summary>
    public sealed class Shapes
    {
        // Sky and haze.
        public static readonly Color Zenith = Rgb(0x15, 0x0B, 0x33);
        public static readonly Color Sky = Rgb(0x35, 0x1F, 0x66);
        public static readonly Color Horizon = Rgb(0x8A, 0x4B, 0x93);
        public static readonly Color Deep = Rgb(0x33, 0x1F, 0x5C);

        // The path is quiet, so that hazards are not.
        public static readonly Color Paving = Rgb(0x6E, 0x62, 0x98);
        public static readonly Color Grout = Rgb(0x36, 0x2A, 0x5C);
        public static readonly Color Plaza = Rgb(0xC9, 0xBE, 0xDC);
        public static readonly Color Grass = Rgb(0x38, 0x78, 0x72);
        public static readonly Color Rock = Rgb(0x6A, 0x54, 0x92);
        public static readonly Color Edge = Rgb(0xFF, 0xF8, 0xEC);
        public static readonly Color Wood = Rgb(0xA8, 0x76, 0x4E);
        public static readonly Color DarkWood = Rgb(0x5C, 0x3D, 0x3F);
        public static readonly Color Warm = Rgb(0xFF, 0xB8, 0x5C);
        public static readonly Color Ink = Rgb(0x23, 0x15, 0x3D);

        // Hazard colours differ in brightness as well as hue, and each kind has its
        // own outline and marks, so they stay distinct with every type of colour blindness.
        public static readonly Color Low = Rgb(0xFF, 0xE9, 0x3B);
        public static readonly Color High = Rgb(0x6F, 0xD0, 0xFF);
        public static readonly Color Block = Rgb(0xF0, 0x5F, 0x1E);

        public static readonly Color Bolt = Rgb(0xFF, 0xC4, 0x1F);
        public static readonly Color DullBolt = Rgb(0xD0, 0x98, 0x2C);
        public static readonly Color FullBolt = Rgb(0xFF, 0xF2, 0x9A);
        public static readonly Color Spark = Rgb(0xFF, 0xD8, 0x4A);
        public static readonly Color Ring = Rgb(0x7D, 0xF5, 0xC8);
        public static readonly Color Cloud = Rgb(0xA9, 0xA4, 0xBE);

        private const int Spares = 260;

        private readonly Shader _shader;
        private readonly Material _paint;
        private readonly Stack<GameObject> _spare = new Stack<GameObject>();
        private readonly Transform _root;

        public readonly Models Models;

        public Shapes(Transform root)
        {
            _root = root;
            _shader = Resources.Load<Shader>("Painted");
            _paint = new Material(_shader) { enableInstancing = true };
            Models = new Models();
            // Made up front, so nothing has to be created in the middle of a run.
            for (int i = 0; i < Spares; i++) Return(Make(null, _root, _paint));
        }

        private static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f, 1f); }

        /// <summary>A material of its own, for something that changes colour while playing.</summary>
        public Material OwnMaterial() { return new Material(_shader); }

        private static GameObject Make(Mesh mesh, Transform parent, Material material)
        {
            var go = new GameObject(mesh == null ? "spare" : mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        /// <summary>A permanent part of a character.</summary>
        public Transform Part(Mesh mesh, Transform parent, Vector3 position, Material own = null)
        {
            Transform t = Make(mesh, parent, own ?? _paint).transform;
            t.localPosition = position;
            return t;
        }

        /// <summary>A reusable piece of the course or the scenery.</summary>
        public GameObject Take(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 size)
        {
            GameObject go = _spare.Count > 0 ? _spare.Pop() : Make(null, _root, _paint);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = size;
            go.SetActive(true);
            return go;
        }

        public void Return(GameObject go)
        {
            go.SetActive(false);
            _spare.Push(go);
        }
    }
}
