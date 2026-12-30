using System;
using System.IO;
using UnityEngine;

namespace Runner.Game
{
    /// <summary>Reads the models that Art/make_models.py sculpts (Resources/Models/*.bytes).</summary>
    public static class ModelFile
    {
        /// <summary>With keepPlace, uv holds where each corner was when modelled, so that patterns move with a body.</summary>
        public static Mesh Read(string name, bool skinned, bool keepPlace)
        {
            using (var file = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Models/" + name).bytes)))
            {
                if (file.ReadInt32() != 1) throw new Exception("Unknown kind of model file: " + name);
                int corners = file.ReadInt32(), order = file.ReadInt32();
                var points = new Vector3[corners];
                var normals = new Vector3[corners];
                var colors = new Color32[corners];
                var weights = new BoneWeight[corners];
                for (int i = 0; i < corners; i++) points[i] = new Vector3(file.ReadSingle(), file.ReadSingle(), file.ReadSingle());
                for (int i = 0; i < corners; i++) normals[i] = new Vector3(file.ReadSByte(), file.ReadSByte(), file.ReadSByte()).normalized;
                for (int i = 0; i < corners; i++) colors[i] = new Color32(file.ReadByte(), file.ReadByte(), file.ReadByte(), file.ReadByte());
                for (int i = 0; i < corners; i++)
                    weights[i] = new BoneWeight { boneIndex0 = file.ReadByte(), boneIndex1 = file.ReadByte(), boneIndex2 = file.ReadByte(), boneIndex3 = file.ReadByte() };
                for (int i = 0; i < corners; i++)
                {
                    float a = file.ReadByte(), b = file.ReadByte(), c = file.ReadByte(), d = file.ReadByte(), all = a + b + c + d;
                    BoneWeight w = weights[i];
                    w.weight0 = a / all; w.weight1 = b / all; w.weight2 = c / all; w.weight3 = d / all;
                    weights[i] = w;
                }
                var triangles = new int[order];
                for (int i = 0; i < order; i++) triangles[i] = file.ReadUInt16();
                var mesh = new Mesh { name = name, vertices = points, normals = normals, colors32 = colors };
                if (skinned) mesh.boneWeights = weights;
                if (keepPlace) mesh.SetUVs(0, points);
                mesh.triangles = triangles;
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
