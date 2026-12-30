using System;
using System.Linq;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>A clearing mission as data: what lies where, what pins what, and the rewards.</summary>
    public sealed class StreetMission : ScriptableObject
    {
        [Serializable]
        public sealed class Piece
        {
            public string id;
            public string debris;
            public Vector3 position;
            public Quaternion rotation;
            public string[] restingUnder;
        }

        /// <summary>One stage of the repair and what it takes.</summary>
        [Serializable]
        public struct Part
        {
            public string id;
            /// <summary>How much of the building stands once this part is done.</summary>
            public float stands;
            public int gold, wood, metal, glass, concrete;
        }

        public string id;
        /// <summary>The place in the city that this mission restores.</summary>
        public string site;
        public Part[] parts = Array.Empty<Part>();
        public float parSeconds;
        public int maxWaste;
        public int gold;
        public int experience;
        public DebrisLibrary library;
        public Piece[] pieces = Array.Empty<Piece>();

        public PartRepair Repair() => new PartRepair(parts.Select(p => new RepairPart(p.id, new Cost(p.gold, p.wood, p.metal, p.glass, p.concrete))).ToArray());

        /// <summary>
        /// A short job that brings just the material that is still missing: whole pieces lying side by side.
        /// </summary>
        public StreetMission Supply(PartRepair repair, PlayerState player, Collider ground)
        {
            var job = CreateInstance<StreetMission>();
            job.id = id + "_supply";
            job.site = site;
            job.parts = parts;
            job.library = library;
            job.maxWaste = 2;
            job.gold = 40;
            job.experience = 20;
            var found = new System.Collections.Generic.List<Piece>();
            foreach (MaterialKind kind in Enum.GetValues(typeof(MaterialKind)))
            {
                DebrisLibrary.Entry entry = library.Find(kind == MaterialKind.Wood ? "Wood_Crate" : kind == MaterialKind.Metal ? "Metal_Barrel" : kind == MaterialKind.Glass ? "Glass_Window" : "Concrete_Block");
                for (int missing = repair.Missing(kind, player) * Recycler.ScrapPerUnit - player.Scrap[kind]; missing > 0; missing -= entry.amount)
                {
                    int i = found.Count;
                    var above = new Vector3(2.7f - i % 5 * 1.25f, 3f, i < 5 ? 4.5f : 5.3f);
                    float floor = ground.Raycast(new Ray(above, Vector3.down), out RaycastHit hit, 5f) ? hit.point.y : 0f;
                    Bounds box = entry.prefab.GetComponent<MeshFilter>().sharedMesh.bounds;
                    found.Add(new Piece { id = $"{kind}_{i}", debris = entry.id, position = new Vector3(above.x, floor - box.min.y, above.z), rotation = Quaternion.Euler(0f, 25f * (i % 3 - 1), 0f), restingUnder = Array.Empty<string>() });
                }
            }
            job.pieces = found.ToArray();
            job.parSeconds = 6f * found.Count;
            return job;
        }

        public MissionDefinition Define() => new MissionDefinition(id, pieces.Select(p =>
        {
            DebrisLibrary.Entry entry = library.Find(p.debris);
            return new DebrisDefinition(p.id, entry.kind, entry.amount, p.restingUnder);
        }).ToList(), parSeconds, maxWaste, gold, experience);
    }
}
