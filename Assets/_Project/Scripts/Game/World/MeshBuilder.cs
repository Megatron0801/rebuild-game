using System.Collections.Generic;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Builds small flat-shaded meshes. Every shape is convex, so faces can be turned outwards automatically.</summary>
    public sealed class MeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();

        private void Face(Vector3 centre, params Vector3[] loop)
        {
            Vector3 normal = Vector3.zero, middle = Vector3.zero;
            for (int i = 0; i < loop.Length; i++)
            {
                // Newell's method copes with faces that are not perfectly flat.
                normal += Vector3.Cross(loop[i], loop[(i + 1) % loop.Length]);
                middle += loop[i];
            }
            if (normal.sqrMagnitude < 1e-12f) return;
            normal.Normalize();
            bool flip = Vector3.Dot(normal, middle / loop.Length - centre) < 0f;
            if (flip) normal = -normal;
            int first = vertices.Count;
            foreach (Vector3 point in loop)
            {
                vertices.Add(point);
                normals.Add(normal);
            }
            for (int i = 1; i < loop.Length - 1; i++)
            {
                triangles.Add(first);
                triangles.Add(first + (flip ? i + 1 : i));
                triangles.Add(first + (flip ? i : i + 1));
            }
        }

        private Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A box with cut edges. Jitter moves its corners, for broken concrete.</summary>
        public static Mesh Box(Vector3 size, float bevel, float jitter = 0f, int seed = 0)
        {
            var builder = new MeshBuilder();
            var random = new System.Random(seed);
            float Next() => (float)(random.NextDouble() * 2.0 - 1.0) * jitter;
            bevel = Mathf.Min(bevel, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * 0.45f);

            // points[corner, axis] is the corner's vertex on the face that looks along axis.
            var points = new Vector3[8, 3];
            for (int c = 0; c < 8; c++)
            {
                var sign = new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1);
                Vector3 corner = Vector3.Scale(size * 0.5f, sign) +
                    new Vector3(Next() * size.x, Next() * size.y, Next() * size.z);
                for (int axis = 0; axis < 3; axis++)
                {
                    Vector3 inset = sign * bevel;
                    inset[axis] = 0f;
                    points[c, axis] = corner - inset;
                }
            }
            for (int axis = 0; axis < 3; axis++)
            {
                int u = 1 << ((axis + 1) % 3), v = 1 << ((axis + 2) % 3), w = 1 << axis;
                for (int side = 0; side < 2; side++)
                {
                    int c = side * w;
                    builder.Face(Vector3.zero, points[c, axis], points[c | u, axis], points[c | u | v, axis], points[c | v, axis]);
                }
                // The four edges that run along this axis.
                int a1 = (axis + 1) % 3, a2 = (axis + 2) % 3;
                foreach (int c in new[] { 0, u, v, u | v })
                    builder.Face(Vector3.zero, points[c, a1], points[c | w, a1], points[c | w, a2], points[c, a2]);
            }
            for (int c = 0; c < 8; c++)
                builder.Face(Vector3.zero, points[c, 0], points[c, 1], points[c, 2]);
            return builder.Build("Box");
        }

        /// <summary>An upright cylinder, or a cone when topRadius is 0. The base sits at y = 0.</summary>
        public static Mesh Cylinder(float bottomRadius, float topRadius, float height, int sides)
        {
            var builder = new MeshBuilder();
            var bottom = new Vector3[sides];
            var top = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * Mathf.PI * 2f / sides;
                var around = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                bottom[i] = around * bottomRadius;
                top[i] = around * topRadius + Vector3.up * height;
            }
            var centre = new Vector3(0f, height * 0.4f, 0f);
            builder.Face(centre, bottom);
            if (topRadius > 0f) builder.Face(centre, top);
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                if (topRadius > 0f) builder.Face(centre, bottom[i], bottom[next], top[next], top[i]);
                else builder.Face(centre, bottom[i], bottom[next], top[i]);
            }
            return builder.Build("Cylinder");
        }

        /// <summary>A gable roof. The ridge runs along x and the base sits at y = 0.</summary>
        public static Mesh Roof(float width, float height, float depth)
        {
            var builder = new MeshBuilder();
            float x = width * 0.5f, z = depth * 0.5f;
            Vector3 a = new Vector3(-x, 0, -z), b = new Vector3(x, 0, -z), c = new Vector3(x, 0, z), d = new Vector3(-x, 0, z);
            Vector3 e = new Vector3(-x, height, 0), f = new Vector3(x, height, 0);
            var centre = new Vector3(0f, height * 0.3f, 0f);
            builder.Face(centre, a, b, c, d);
            builder.Face(centre, a, b, f, e);
            builder.Face(centre, d, c, f, e);
            builder.Face(centre, a, d, e);
            builder.Face(centre, b, c, f);
            return builder.Build("Roof");
        }

        /// <summary>A faceted ball, for leaves and heads.</summary>
        public static Mesh Ball(float radius, float jitter = 0f, int seed = 0)
        {
            var builder = new MeshBuilder();
            var random = new System.Random(seed);
            const int rings = 5, sides = 8;
            var grid = new Vector3[rings + 1, sides];
            for (int r = 0; r <= rings; r++)
            {
                float polar = Mathf.PI * r / rings;
                for (int s = 0; s < sides; s++)
                {
                    float angle = (s + (r % 2) * 0.5f) * Mathf.PI * 2f / sides;
                    bool pole = r == 0 || r == rings;
                    float reach = radius * (1f + (pole ? 0f : (float)(random.NextDouble() * 2 - 1) * jitter));
                    grid[r, s] = new Vector3(Mathf.Sin(polar) * Mathf.Cos(angle), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(angle)) * reach;
                }
            }
            for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int n = (s + 1) % sides;
                    Vector3 a = grid[r, s], b = grid[r, n], c = grid[r + 1, s], d = grid[r + 1, n];
                    if (r % 2 == 0) { builder.Face(Vector3.zero, a, b, c); builder.Face(Vector3.zero, b, d, c); }
                    else { builder.Face(Vector3.zero, a, b, d); builder.Face(Vector3.zero, a, d, c); }
                }
            return builder.Build("Ball");
        }
    }
}
