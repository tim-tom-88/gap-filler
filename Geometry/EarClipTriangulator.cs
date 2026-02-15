using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gap_Filler.Geometry
{
    public static class EarClipTriangulator
    {
        public static bool TryTriangulate(IReadOnlyList<Vector2> polygon, out List<int> indices)
        {
            indices = new List<int>();
            if (polygon == null || polygon.Count < 3)
            {
                return false;
            }

            var verts = new List<int>(polygon.Count);
            for (var i = 0; i < polygon.Count; i++)
            {
                verts.Add(i);
            }

            if (PolygonValidation.IsClockwise(polygon))
            {
                verts.Reverse();
            }

            var guard = 0;
            while (verts.Count > 3 && guard < 4096)
            {
                guard++;
                var earFound = false;

                for (var i = 0; i < verts.Count; i++)
                {
                    var prev = verts[(i - 1 + verts.Count) % verts.Count];
                    var curr = verts[i];
                    var next = verts[(i + 1) % verts.Count];

                    if (!IsConvex(polygon[prev], polygon[curr], polygon[next]))
                    {
                        continue;
                    }

                    var contains = false;
                    for (var j = 0; j < verts.Count; j++)
                    {
                        var test = verts[j];
                        if (test == prev || test == curr || test == next)
                        {
                            continue;
                        }

                        if (PointInTriangle(polygon[test], polygon[prev], polygon[curr], polygon[next]))
                        {
                            contains = true;
                            break;
                        }
                    }

                    if (contains)
                    {
                        continue;
                    }

                    indices.Add(prev);
                    indices.Add(curr);
                    indices.Add(next);
                    verts.RemoveAt(i);
                    earFound = true;
                    break;
                }

                if (!earFound)
                {
                    return false;
                }
            }

            if (verts.Count == 3)
            {
                indices.Add(verts[0]);
                indices.Add(verts[1]);
                indices.Add(verts[2]);
                return true;
            }

            return false;
        }

        private static bool IsConvex(Vector2 a, Vector2 b, Vector2 c)
        {
            var cross = ((b.x - a.x) * (c.y - a.y)) - ((b.y - a.y) * (c.x - a.x));
            return cross > 0f;
        }

        private static bool PointInTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            var s1 = Sign(p, a, b);
            var s2 = Sign(p, b, c);
            var s3 = Sign(p, c, a);
            var hasNeg = (s1 < 0f) || (s2 < 0f) || (s3 < 0f);
            var hasPos = (s1 > 0f) || (s2 > 0f) || (s3 > 0f);
            return !(hasNeg && hasPos);
        }

        private static float Sign(Vector2 p1, Vector2 p2, Vector2 p3)
        {
            return (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);
        }
    }
}
