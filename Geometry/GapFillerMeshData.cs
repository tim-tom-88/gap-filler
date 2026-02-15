using System.Collections.Generic;
using UnityEngine;

namespace Gap_Filler.Geometry
{
    public sealed class GapFillerMeshData
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> UV = new List<Vector2>();
        public readonly List<int> Triangles = new List<int>();

        public void Clear()
        {
            Vertices.Clear();
            Normals.Clear();
            UV.Clear();
            Triangles.Clear();
        }
    }
}
