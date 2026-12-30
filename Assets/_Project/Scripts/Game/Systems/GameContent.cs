using System.Collections.Generic;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>Where one piece of debris lies and how large it is.</summary>
    public sealed class DebrisPlacement
    {
        public DebrisDefinition Definition;
        public Vector3 Position;
        public Vector3 Size;
        public Vector3 Euler;
    }

    public sealed class MissionLayout
    {
        public MissionDefinition Definition;
        public List<DebrisPlacement> Pieces;
    }

    /// <summary>
    /// The prototype's three missions and one house. Each mission yields enough material for one
    /// repair step, even with a few sorting mistakes.
    /// </summary>
    public static class GameContent
    {
        public const string HouseId = "green_valley_house_01";
        public const float RecycleSecondsPerUnit = 0.35f;

        public static Building CreateHouse() => new Building(HouseId, new[]
        {
            new Cost(300, wood: 5, concrete: 4),
            new Cost(500, wood: 4, metal: 4, glass: 4),
            new Cost(800, wood: 4, metal: 6, glass: 5, concrete: 5)
        });

        public static List<MissionLayout> CreateMissions() => new List<MissionLayout>
        {
            // Teaches lifting and two containers.
            Mission("gv_01_front_yard", 50f, 2, 400, 100, new[]
            {
                Wood("beam_a", 4, -1.6f, 0.15f, -0.6f, 2.0f, 20),
                Wood("beam_b", 4, 1.5f, 0.15f, -1.2f, 1.8f, -35),
                Concrete("slab_a", 4, 0.0f, 0.22f, 0.5f, 1.2f, 10, "beam_c"),
                Wood("beam_c", 4, 0.1f, 0.6f, 0.5f, 2.1f, -15),
                Concrete("slab_b", 4, 2.1f, 0.22f, 0.7f, 1.1f, 40),
                Concrete("slab_c", 4, -2.3f, 0.22f, 0.9f, 1.0f, -20)
            }),
            // Adds metal and glass.
            Mission("gv_02_fallen_wall", 70f, 3, 600, 160, new[]
            {
                Metal("pipe_a", 4, -1.9f, 0.17f, -0.9f, 1.9f, 30),
                Glass("pane_a", 4, 1.8f, 0.1f, -1.2f, 1.1f, 15),
                Wood("beam_a", 4, 0.0f, 0.15f, -0.2f, 2.2f, 5, "pane_b"),
                Glass("pane_b", 4, 0.1f, 0.38f, -0.2f, 1.1f, -20),
                Metal("pipe_b", 6, 2.0f, 0.17f, 0.7f, 2.0f, -50),
                Wood("beam_b", 6, -2.0f, 0.15f, 0.8f, 1.9f, -10, "pane_c"),
                Glass("pane_c", 4, -2.0f, 0.38f, 0.8f, 1.0f, 40)
            }),
            // Deeper stacks: the order of lifting matters.
            Mission("gv_03_collapsed_shed", 95f, 4, 900, 240, new[]
            {
                Concrete("slab_a", 6, -1.2f, 0.22f, 0.2f, 1.5f, 0, "beam_a", "pipe_a"),
                Wood("beam_a", 5, -1.4f, 0.6f, 0.0f, 2.1f, 70, "pane_a"),
                Metal("pipe_a", 6, -0.9f, 0.62f, 0.5f, 2.0f, 80, "pane_a"),
                Glass("pane_a", 6, -1.1f, 0.86f, 0.2f, 1.2f, 25),
                Concrete("slab_b", 6, 1.6f, 0.22f, 0.3f, 1.4f, 20, "pipe_b"),
                Metal("pipe_b", 5, 1.6f, 0.62f, 0.3f, 2.1f, -30, "beam_b"),
                Wood("beam_b", 5, 1.6f, 0.92f, 0.3f, 1.9f, 35),
                Glass("pane_b", 6, 0.3f, 0.1f, -1.5f, 1.1f, 0),
                Metal("pipe_c", 4, -2.5f, 0.17f, -1.3f, 1.4f, 60),
                Concrete("slab_c", 4, 2.6f, 0.22f, -1.1f, 0.9f, 50)
            })
        };

        private static MissionLayout Mission(string id, float par, int maxWaste, int gold, int xp, DebrisPlacement[] pieces)
        {
            var debris = new List<DebrisDefinition>();
            foreach (DebrisPlacement piece in pieces) debris.Add(piece.Definition);
            return new MissionLayout
            {
                Definition = new MissionDefinition(id, debris, par, maxWaste, gold, xp),
                Pieces = new List<DebrisPlacement>(pieces)
            };
        }

        private static DebrisPlacement Wood(string id, int amount, float x, float y, float z, float length, float yaw, params string[] under) =>
            Place(id, MaterialKind.Wood, amount, new Vector3(x, y, z), new Vector3(length, 0.24f, 0.38f), yaw, under);

        private static DebrisPlacement Metal(string id, int amount, float x, float y, float z, float length, float yaw, params string[] under) =>
            Place(id, MaterialKind.Metal, amount, new Vector3(x, y, z), new Vector3(length, 0.3f, 0.3f), yaw, under);

        private static DebrisPlacement Glass(string id, int amount, float x, float y, float z, float side, float yaw, params string[] under) =>
            Place(id, MaterialKind.Glass, amount, new Vector3(x, y, z), new Vector3(side, 0.1f, side * 0.8f), yaw, under);

        private static DebrisPlacement Concrete(string id, int amount, float x, float y, float z, float side, float yaw, params string[] under) =>
            Place(id, MaterialKind.Concrete, amount, new Vector3(x, y, z), new Vector3(side, 0.42f, side * 0.85f), yaw, under);

        private static DebrisPlacement Place(string id, MaterialKind kind, int amount, Vector3 position, Vector3 size, float yaw, string[] under) =>
            new DebrisPlacement
            {
                Definition = new DebrisDefinition(id, kind, amount, under),
                Position = position,
                Size = size,
                Euler = new Vector3(0f, yaw, 0f)
            };
    }
}
