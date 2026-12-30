using System.Collections.Generic;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Creates coloured parts. One material is shared per colour, so the SRP Batcher can group them.</summary>
    public sealed class Props
    {
        private readonly ArtLibrary art;
        private readonly Dictionary<(Material, Color), Material> materials = new Dictionary<(Material, Color), Material>();

        public Props(ArtLibrary art) => this.art = art;

        public ArtLibrary Art => art;

        public static Color ColorOf(MaterialKind kind)
        {
            switch (kind)
            {
                case MaterialKind.Wood: return Hex(0xC98B4F);
                case MaterialKind.Metal: return Hex(0x6E8FB0);
                case MaterialKind.Glass: return Hex(0x5CC9C0);
                default: return Hex(0xB9B2A6);
            }
        }

        public static Color Hex(int rgb) =>
            new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);

        public Material Opaque(Color color) => Get(art.opaque, color);
        public Material Transparent(Color color) => Get(art.transparent, color);

        public Material Glowing(Color color)
        {
            Material material = Get(art.emissive, color);
            material.SetColor("_EmissionColor", color * 1.6f);
            return material;
        }

        private Material Get(Material source, Color color)
        {
            if (materials.TryGetValue((source, color), out Material found)) return found;
            var created = new Material(source) { color = color };
            materials.Add((source, color), created);
            return created;
        }

        public GameObject Part(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Vector3 euler = default)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localEulerAngles = euler;
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part;
        }

        public GameObject Box(Transform parent, string name, Vector3 size, Color color, Vector3 position, Vector3 euler = default, float bevel = 0.04f) =>
            Part(parent, name, MeshBuilder.Box(size, bevel), Opaque(color), position, euler);

        public GameObject Tree(Transform parent, Vector3 position, float height, Color leaves, int seed)
        {
            var root = new GameObject("Tree");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            Part(root.transform, "Trunk", MeshBuilder.Cylinder(0.13f, 0.08f, height * 0.5f, 7), Opaque(Hex(0x7A5638)), Vector3.zero);
            Part(root.transform, "Leaves", MeshBuilder.Ball(height * 0.32f, 0.12f, seed), Opaque(leaves), new Vector3(0f, height * 0.62f, 0f));
            Part(root.transform, "Crown", MeshBuilder.Ball(height * 0.22f, 0.12f, seed + 1), Opaque(leaves * 1.08f), new Vector3(height * 0.1f, height * 0.86f, 0f));
            return root;
        }

        public GameObject DeadTree(Transform parent, Vector3 position, float height)
        {
            var root = new GameObject("DeadTree");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            Material bark = Opaque(Hex(0x6B5D50));
            Part(root.transform, "Trunk", MeshBuilder.Cylinder(0.13f, 0.05f, height * 0.75f, 6), bark, Vector3.zero, new Vector3(0, 0, 4));
            Part(root.transform, "Branch", MeshBuilder.Cylinder(0.05f, 0.02f, height * 0.35f, 5), bark, new Vector3(0, height * 0.45f, 0), new Vector3(0, 0, 48));
            Part(root.transform, "Branch", MeshBuilder.Cylinder(0.05f, 0.02f, height * 0.3f, 5), bark, new Vector3(0, height * 0.55f, 0), new Vector3(35, 0, -40));
            return root;
        }
    }
}
