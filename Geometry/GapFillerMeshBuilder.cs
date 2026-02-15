using Gap_Filler.Core;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gap_Filler.Geometry
{
    public sealed class GapFillerMeshBuilder
    {
        public const float DefaultWallUScale = 1f;
        public const float DefaultWallVScale = 1f;
        public const float DefaultTopScale = 0.25f;

        public bool TryBuild(GapFillerShapeDefinition shape, out GapFillerMeshData mesh, out string error)
        {
            mesh = new GapFillerMeshData();
            error = string.Empty;

            if (shape == null || shape.GroundPoints == null)
            {
                error = "Shape is null.";
                return false;
            }

            if (!PolygonValidation.TryValidate(shape.GroundPoints, minEdgeLength: 0.25f, out error))
            {
                return false;
            }

            var orderedGround = EnsureCounterClockwise(shape.GroundPoints);

            var points2D = new List<Vector2>(orderedGround.Count);
            for (var i = 0; i < orderedGround.Count; i++)
            {
                points2D.Add(new Vector2(orderedGround[i].x, orderedGround[i].z));
            }

            if (!EarClipTriangulator.TryTriangulate(points2D, out var topTriangles))
            {
                error = "Triangulation failed.";
                return false;
            }

            BuildWalls(orderedGround, shape.Settings.HeightMeters, mesh);
            BuildTopCap(orderedGround, topTriangles, shape.Settings.HeightMeters, mesh);

            if (shape.Settings.CapBottom)
            {
                BuildBottomCap(orderedGround, topTriangles, mesh);
            }

            return mesh.Vertices.Count > 0;
        }

        private static List<Vector3> EnsureCounterClockwise(IReadOnlyList<Vector3> points)
        {
            var ordered = new List<Vector3>(points.Count);
            for (var i = 0; i < points.Count; i++)
            {
                ordered.Add(points[i]);
            }

            if (ComputeSignedAreaXZ(ordered) < 0f)
            {
                ordered.Reverse();
            }

            return ordered;
        }

        private static float ComputeSignedAreaXZ(IReadOnlyList<Vector3> points)
        {
            if (points == null || points.Count < 3)
            {
                return 0f;
            }

            var area = 0f;
            for (var i = 0; i < points.Count; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Count];
                area += (a.x * b.z) - (b.x * a.z);
            }

            return area * 0.5f;
        }

        private static void BuildWalls(IReadOnlyList<Vector3> ground, float height, GapFillerMeshData mesh)
        {
            var cumulativeU = 0f;
            for (var i = 0; i < ground.Count; i++)
            {
                var a = ground[i];
                var b = ground[(i + 1) % ground.Count];

                var length = Vector3.Distance(a, b);
                if (length < 0.001f)
                {
                    continue;
                }

                var aTop = a + Vector3.up * height;
                var bTop = b + Vector3.up * height;

                var edge = (b - a).normalized;
                var outward = Vector3.Cross(Vector3.up, edge).normalized;

                var baseIndex = mesh.Vertices.Count;
                mesh.Vertices.Add(a);
                mesh.Vertices.Add(b);
                mesh.Vertices.Add(bTop);
                mesh.Vertices.Add(aTop);

                mesh.Normals.Add(outward);
                mesh.Normals.Add(outward);
                mesh.Normals.Add(outward);
                mesh.Normals.Add(outward);

                var u0 = cumulativeU * DefaultWallUScale;
                var u1 = (cumulativeU + length) * DefaultWallUScale;
                var v0 = 0f;
                var v1 = height * DefaultWallVScale;

                mesh.UV.Add(new Vector2(u0, v0));
                mesh.UV.Add(new Vector2(u1, v0));
                mesh.UV.Add(new Vector2(u1, v1));
                mesh.UV.Add(new Vector2(u0, v1));

                // Wind outward for front-face visibility from outside the polygon.
                mesh.Triangles.Add(baseIndex + 0);
                mesh.Triangles.Add(baseIndex + 2);
                mesh.Triangles.Add(baseIndex + 1);

                mesh.Triangles.Add(baseIndex + 0);
                mesh.Triangles.Add(baseIndex + 3);
                mesh.Triangles.Add(baseIndex + 2);

                cumulativeU += length;
            }
        }

        private static void BuildTopCap(IReadOnlyList<Vector3> ground, IReadOnlyList<int> triangulation, float height, GapFillerMeshData mesh)
        {
            var baseIndex = mesh.Vertices.Count;
            for (var i = 0; i < ground.Count; i++)
            {
                var top = ground[i] + Vector3.up * height;
                mesh.Vertices.Add(top);
                mesh.Normals.Add(Vector3.up);
                mesh.UV.Add(new Vector2(top.x * DefaultTopScale, top.z * DefaultTopScale));
            }

            for (var i = 0; i < triangulation.Count; i += 3)
            {
                var i0 = baseIndex + triangulation[i + 0];
                var i1 = baseIndex + triangulation[i + 1];
                var i2 = baseIndex + triangulation[i + 2];

                var a = mesh.Vertices[i0];
                var b = mesh.Vertices[i1];
                var c = mesh.Vertices[i2];
                var n = Vector3.Cross(b - a, c - a);
                if (n.y < 0f)
                {
                    // Ensure top cap faces upward.
                    mesh.Triangles.Add(i0);
                    mesh.Triangles.Add(i2);
                    mesh.Triangles.Add(i1);
                }
                else
                {
                    mesh.Triangles.Add(i0);
                    mesh.Triangles.Add(i1);
                    mesh.Triangles.Add(i2);
                }
            }
        }

        private static void BuildBottomCap(IReadOnlyList<Vector3> ground, IReadOnlyList<int> triangulation, GapFillerMeshData mesh)
        {
            var baseIndex = mesh.Vertices.Count;
            for (var i = 0; i < ground.Count; i++)
            {
                var bottom = ground[i];
                mesh.Vertices.Add(bottom);
                mesh.Normals.Add(Vector3.down);
                mesh.UV.Add(new Vector2(bottom.x * DefaultTopScale, bottom.z * DefaultTopScale));
            }

            for (var i = 0; i < triangulation.Count; i += 3)
            {
                var i0 = baseIndex + triangulation[i + 0];
                var i1 = baseIndex + triangulation[i + 1];
                var i2 = baseIndex + triangulation[i + 2];

                var a = mesh.Vertices[i0];
                var b = mesh.Vertices[i1];
                var c = mesh.Vertices[i2];
                var n = Vector3.Cross(b - a, c - a);
                if (n.y > 0f)
                {
                    // Ensure bottom cap faces downward.
                    mesh.Triangles.Add(i0);
                    mesh.Triangles.Add(i2);
                    mesh.Triangles.Add(i1);
                }
                else
                {
                    mesh.Triangles.Add(i0);
                    mesh.Triangles.Add(i1);
                    mesh.Triangles.Add(i2);
                }
            }
        }
    }
}
