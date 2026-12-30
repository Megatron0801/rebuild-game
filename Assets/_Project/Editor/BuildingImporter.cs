using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Rebuild.EditorTools
{
    /// <summary>
    /// Finds the separate parts of a building model (tiles, bricks, planks) while it is imported and
    /// stores on every vertex which part it belongs to, for the Rebuild/Assemble shader.
    /// </summary>
    public sealed class BuildingImporter : AssetPostprocessor
    {
        private const float WallSize = 3f, FlatHeight = 0.5f;

        public override uint GetVersion() => 4;

        private void OnPostprocessModel(GameObject root)
        {
            bool city = assetPath.StartsWith("Assets/_Project/Art/City/City_");
            if (!city && !assetPath.StartsWith("Assets/_Project/Art/Buildings/")) return;
            var filters = root.GetComponentsInChildren<MeshFilter>();
            float top = 0f;
            foreach (MeshFilter filter in filters)
            {
                if (Vector3.Angle(filter.transform.up, Vector3.up) > 0.1f) context.LogImportWarning($"'{filter.name}' does not stand upright, so its parts will move sideways.");
                top = Mathf.Max(top, filter.sharedMesh.bounds.max.y);
            }
            foreach (MeshFilter filter in filters) Mark(filter.sharedMesh, city ? filter.sharedMesh.bounds.max.y : top);
        }

        private static void Mark(Mesh mesh, float top)
        {
            Vector3[] vertices = mesh.vertices;
            int[] triangles = mesh.triangles;
            var parent = new int[vertices.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            int Find(int i)
            {
                while (parent[i] != i) i = parent[i] = parent[parent[i]];
                return i;
            }

            // Vertices split for hard edges share a position, so weld by position first.
            var first = new Dictionary<Vector3, int>();
            for (int i = 0; i < vertices.Length; i++)
            {
                var key = new Vector3(Mathf.Round(vertices[i].x * 5000f), Mathf.Round(vertices[i].y * 5000f), Mathf.Round(vertices[i].z * 5000f));
                if (first.TryGetValue(key, out int same)) parent[Find(i)] = Find(same);
                else first.Add(key, i);
            }
            for (int i = 0; i < triangles.Length; i += 3)
            {
                parent[Find(triangles[i])] = Find(triangles[i + 1]);
                parent[Find(triangles[i + 1])] = Find(triangles[i + 2]);
            }

            var parts = new Dictionary<int, Bounds>();
            for (int i = 0; i < vertices.Length; i++)
            {
                int part = Find(i);
                if (parts.TryGetValue(part, out Bounds bounds)) bounds.Encapsulate(vertices[i]);
                else bounds = new Bounds(vertices[i], Vector3.zero);
                parts[part] = bounds;
            }

            var centres = new Vector4[vertices.Length];
            var motions = new Vector2[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                int part = Find(i);
                Bounds bounds = parts[part];
                bool large = Mathf.Max(bounds.size.x, bounds.size.z) > WallSize || bounds.size.y > WallSize;
                // Flat ground cannot shrink without leaving a hole, so it switches at once.
                float move = !large ? 0f : bounds.size.y < FlatHeight ? 2f : 1f;
                float turn = Mathf.Clamp01((large ? bounds.min.y : bounds.center.y) / top) * 0.88f + new System.Random(part).Next(1000) * 0.00012f;
                centres[i] = new Vector4(bounds.center.x, bounds.center.y, bounds.center.z, turn);
                motions[i] = new Vector2(move, bounds.min.y);
            }
            mesh.SetUVs(2, centres);
            mesh.SetUVs(3, motions);
            Debug.Log($"STREET {mesh.name}: {parts.Count} parts.");
        }
    }
}
