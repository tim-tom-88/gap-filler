using System;
using System.Collections.Generic;
using UnityEngine;

namespace Gap_Filler.Geometry
{
    public static class PolygonValidation
    {
        public static bool TryValidate(IReadOnlyList<Vector3> points, float minEdgeLength, out string reason)
        {
            reason = string.Empty;
            if (points == null || points.Count < 3)
            {
                reason = "Polygon needs at least 3 points.";
                return false;
            }

            var planar = new List<Vector2>(points.Count);
            for (var i = 0; i < points.Count; i++)
            {
                planar.Add(new Vector2(points[i].x, points[i].z));
            }

            for (var i = 0; i < planar.Count; i++)
            {
                var a = planar[i];
                var b = planar[(i + 1) % planar.Count];
                if ((b - a).sqrMagnitude < minEdgeLength * minEdgeLength)
                {
                    reason = $"Edge {i} is too short.";
                    return false;
                }
            }

            if (HasSelfIntersection(planar))
            {
                reason = "Polygon is self-intersecting.";
                return false;
            }

            if (Mathf.Abs(SignedArea(planar)) < 0.0001f)
            {
                reason = "Polygon area is too small.";
                return false;
            }

            return true;
        }

        public static float SignedArea(IReadOnlyList<Vector2> points)
        {
            var area = 0f;
            for (var i = 0; i < points.Count; i++)
            {
                var a = points[i];
                var b = points[(i + 1) % points.Count];
                area += (a.x * b.y) - (b.x * a.y);
            }

            return area * 0.5f;
        }

        public static bool IsClockwise(IReadOnlyList<Vector2> points)
        {
            return SignedArea(points) < 0f;
        }

        private static bool HasSelfIntersection(IReadOnlyList<Vector2> points)
        {
            for (var i = 0; i < points.Count; i++)
            {
                var a1 = points[i];
                var a2 = points[(i + 1) % points.Count];

                for (var j = i + 1; j < points.Count; j++)
                {
                    var b1 = points[j];
                    var b2 = points[(j + 1) % points.Count];

                    if (i == j) continue;
                    if ((i + 1) % points.Count == j) continue;
                    if (i == (j + 1) % points.Count) continue;

                    if (SegmentsIntersect(a1, a2, b1, b2))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool SegmentsIntersect(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2)
        {
            var o1 = Orientation(p1, p2, q1);
            var o2 = Orientation(p1, p2, q2);
            var o3 = Orientation(q1, q2, p1);
            var o4 = Orientation(q1, q2, p2);

            if (o1 != o2 && o3 != o4)
            {
                return true;
            }

            return false;
        }

        private static int Orientation(Vector2 a, Vector2 b, Vector2 c)
        {
            var value = ((b.y - a.y) * (c.x - b.x)) - ((b.x - a.x) * (c.y - b.y));
            if (Math.Abs(value) < 0.00001f) return 0;
            return value > 0f ? 1 : 2;
        }
    }
}
