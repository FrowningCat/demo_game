using System.Collections.Generic;
using UnityEngine;

namespace MiniatureStudio
{
    // One closed surface. The face, back and narrow edge occupy separate UV charts.
    internal static class ShieldMesh
    {
        const int Segments = 128;
        static readonly Vector2[] RightEdge = {
            new(0, .50f), new(.12f, .445f), new(.25f, .445f), new(.36f, .48f),
            new(.37f, .23f), new(.355f, .02f), new(.315f, -.15f),
            new(.235f, -.30f), new(.12f, -.425f), new(0, -.51f)
        };

        // Distance to the intersection between a radial ray and the outline.
        static float Perimeter(Vector2 direction)
        {
            var ray = new Vector2(Mathf.Abs(direction.x), direction.y);
            for (int i = 1; i < RightEdge.Length; i++)
            {
                var a = RightEdge[i - 1];
                var edge = RightEdge[i] - a;
                float det = ray.x * edge.y - ray.y * edge.x;
                if (Mathf.Abs(det) < 0.000001f) continue;
                float fraction = (a.x * ray.y - a.y * ray.x) / det;
                if (fraction >= -0.00001f && fraction <= 1.00001f)
                    return (a + Mathf.Clamp01(fraction) * edge).magnitude;
            }
            return ray.y > 0 ? .50f : .51f;
        }

        static float StarRadius(int corner)
        {
            if ((corner & 1) != 0) return .052f;
            return (corner & 3) == 0 ? .203f : .132f;
        }

        public static Mesh Create()
        {
            var points = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new List<int>();
            var directions = new Vector2[Segments];
            var outline = new float[Segments];
            var star = new float[Segments];
            for (int i = 0; i < Segments; i++)
            {
                float angle = 2 * Mathf.PI * i / Segments;
                directions[i] = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
                outline[i] = Perimeter(directions[i]);
                // Exact straight flanks between the alternating points of the compass rose.
                const float sector = Mathf.PI / 8;
                int corner = i / (Segments / 16);
                float t = (i % (Segments / 16)) * (2 * Mathf.PI / Segments);
                star[i] = Mathf.Sin(sector) / (Mathf.Sin(sector - t) / StarRadius(corner)
                    + Mathf.Sin(t) / StarRadius(corner + 1));
            }

            int Vertex(Vector3 p, Vector2 tex)
            {
                points.Add(p);
                uv.Add(tex);
                return points.Count - 1;
            }

            int FaceVertex(Vector3 p, bool back)
            {
                var tex = back ? new Vector2(.808f - p.x * .48f, .53f + p.y * .83f)
                    : new Vector2(.31f + p.x * .78f, .53f + p.y * .86f);
                return Vertex(p, tex);
            }

            void Triangle(int a, int b, int c, bool reverse)
            {
                triangles.Add(a);
                triangles.Add(reverse ? c : b);
                triangles.Add(reverse ? b : c);
            }

            int centre = FaceVertex(new Vector3(0, 0, -.152f), false);
            int previous = -1;
            int Ring(System.Func<int, float> radius, System.Func<int, float> depth, bool back = false)
            {
                int start = points.Count;
                for (int i = 0; i < Segments; i++)
                {
                    Vector2 xy = directions[i] * radius(i);
                    FaceVertex(new Vector3(xy.x, xy.y, depth(i)), back);
                }
                for (int i = 0; i < Segments; i++)
                {
                    int next = (i + 1) % Segments;
                    if (previous < 0) Triangle(centre, start + i, start + next, back);
                    else
                    {
                        Triangle(previous + i, start + i, start + next, back);
                        Triangle(previous + i, start + next, previous + next, back);
                    }
                }
                previous = start;
                return start;
            }

            // Raised compass, its recessed setting, the domed field and its double-bevelled rim.
            Ring(i => star[i] * .87f, i => -.106f - .023f * Mathf.Cos(i * 16 * Mathf.PI / Segments));
            Ring(i => star[i], i => -.093f);
            Ring(i => star[i] + .006f, i => -.076f);
            Ring(i => .211f, i => -.076f);
            Ring(i => .218f, i => -.091f);
            Ring(i => .225f, i => -.091f);
            Ring(i => .234f, i => -.070f);
            Ring(i => outline[i] * .84f, i => -.053f);
            Ring(i => outline[i] * .865f, i => -.043f);
            Ring(i => outline[i] * .882f, i => -.043f);
            Ring(i => outline[i] * .912f, i => -.065f);
            Ring(i => outline[i] * .964f, i => -.065f);
            int frontEdge = Ring(i => outline[i], i => -.037f);
            centre = FaceVertex(new Vector3(0, 0, .024f), true);
            previous = -1;
            Ring(i => outline[i] * .92f, i => .043f, true);
            int backEdge = Ring(i => outline[i], i => .029f, true);

            int wall = points.Count;
            for (int i = 0; i <= Segments; i++)
            {
                int j = i % Segments;
                float u = .01f + .98f * i / Segments;
                Vertex(points[frontEdge + j], new Vector2(u, .018f));
                Vertex(points[backEdge + j], new Vector2(u, .060f));
                if (i == Segments) break;
                int k = wall + 2 * i;
                Triangle(k, k + 1, k + 2, false);
                Triangle(k + 2, k + 1, k + 3, false);
            }
            var mesh = new Mesh { name = "Compass shield" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
