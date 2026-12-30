using System.Collections.Generic;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>The colours, the one material, and models that are reused instead of created and destroyed.</summary>
    public sealed class Shapes
    {
        // Sky and fog. The fog colour itself is set in the Lighting settings of the scene.
        public static readonly Color Zenith = Rgb(0x0C, 0x11, 0x18);
        public static readonly Color Sky = Rgb(0x1E, 0x27, 0x33);

        // The path is quiet, so that hazards are not.
        public static readonly Color Paving = Rgb(0x5C, 0x65, 0x70);
        public static readonly Color Grout = Rgb(0x1C, 0x21, 0x28);
        public static readonly Color Plaza = Rgb(0x9A, 0xA6, 0xB2);
        public static readonly Color Grass = Rgb(0x2C, 0x3D, 0x36);
        public static readonly Color Rock = Rgb(0x3C, 0x42, 0x4B);
        public static readonly Color Edge = Rgb(0xF4, 0xF6, 0xF2);
        public static readonly Color Wood = Rgb(0x66, 0x4E, 0x3A);
        public static readonly Color DarkWood = Rgb(0x33, 0x2A, 0x25);
        public static readonly Color Warm = Rgb(0xFF, 0xA8, 0x4C);
        public static readonly Color Ink = Rgb(0x0E, 0x11, 0x17);

        // Hazard colours differ in brightness as well as hue, and each kind has its
        // own outline and marks, so they stay distinct with every type of colour blindness.
        public static readonly Color Low = Rgb(0xF2, 0xC8, 0x1E);
        public static readonly Color High = Rgb(0x58, 0xB4, 0xEA);
        public static readonly Color Block = Rgb(0xE2, 0x50, 0x16);

        /// <summary>Electric blue, as light.</summary>
        public static readonly Color Bolt = Rgb(0x6A, 0xB4, 0xFF);
        public static readonly Color Spark = Rgb(0xFF, 0xC8, 0x3A);
        public static readonly Color Ring = Rgb(0x6C, 0xF0, 0xC4);
        public static readonly Color Cloud = Rgb(0x6A, 0x72, 0x80);

        private const int Spares = 260;

        private readonly Shader _shader;
        private readonly Material _paint, _dry;
        private readonly Stack<GameObject> _spare = new Stack<GameObject>();
        private readonly Transform _root;

        public readonly Models Models;

        public Shapes(Transform root)
        {
            _root = root;
            _shader = Resources.Load<Shader>("Painted");
            _paint = new Material(_shader) { enableInstancing = true };
            _dry = new Material(_shader) { enableInstancing = true };
            _paint.EnableKeyword("_WET");       // the dry one has no puddles, which would slide over things that move
            _dry.SetFloat("_Smooth", 0.5f);
            Cloth = new Material(Resources.Load<Shader>("Cloth"));
            Models = new Models();
            // Made up front, so nothing has to be created in the middle of a run.
            for (int i = 0; i < Spares; i++) Return(Make(null, _root, _paint));
        }

        private static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f, 1f); }

        /// <summary>What the thief wears.</summary>
        public Material Cloth { get; private set; }

        /// <summary>Storm vapour: a solid heart, or the fraying shell around it.</summary>
        public static Material Vapour(bool shell, bool face)
        {
            var m = new Material(Resources.Load<Shader>("Vapour"));
            m.SetFloat("_Shell", shell ? 1f : 0f);
            m.SetFloat("_Face", face ? 1f : 0f);
            if (!shell) return m;
            m.SetFloat("_Src", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_Dst", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_Write", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 10;     // behind the glows and the bolt
            return m;
        }

        /// <summary>A material of its own, for something that changes colour while playing.</summary>
        public Material OwnMaterial() { return new Material(_dry); }

        private static GameObject Make(Mesh mesh, Transform parent, Material material)
        {
            var go = new GameObject(mesh == null ? "spare" : mesh.name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return go;
        }

        /// <summary>A permanent part of a character.</summary>
        public Transform Part(Mesh mesh, Transform parent, Vector3 position, Material own = null)
        {
            Transform t = Make(mesh, parent, own ?? _dry).transform;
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
