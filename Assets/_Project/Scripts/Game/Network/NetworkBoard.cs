using System.Collections;
using System.Collections.Generic;
using Rebuild.Core;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>
    /// Shows a network and lets its tiles turn. Water or power is seen running along the lines, tile
    /// after tile, up to the houses. The rules decide what is reached; this only draws it.
    /// </summary>
    public sealed class NetworkBoard : MonoBehaviour
    {
        private sealed class Tile
        {
            public Transform root;
            public int turns;
            public Vector3 rest;
            /// <summary>The strip of every open side, by the side it has in the model; null where it is closed.</summary>
            public readonly MeshRenderer[] strips = new MeshRenderer[4];
            public bool reached;
            public float since, fill;
            /// <summary>The side the flow comes in by; -1 at the source.</summary>
            public int entry;
        }

        private const float Width = 9.4f, StepDelay = 0.07f, FillSeconds = 0.2f, TurnSeconds = 0.17f;
        private static readonly int Fill = Shader.PropertyToID("_Fill"), Inward = Shader.PropertyToID("_Inward");

        private NetworkModels models;
        private NetworkPuzzle puzzle;
        private Tile[,] tiles;
        private bool isWater;
        private float cell, height;
        private MaterialPropertyBlock block;
        private MeshRenderer feed;
        private readonly Dictionary<(int, int), (MeshRenderer stub, MeshRenderer window, Transform house)> houses = new Dictionary<(int, int), (MeshRenderer, MeshRenderer, Transform)>();
        private readonly HashSet<(int, int)> lit = new HashSet<(int, int)>();

        /// <summary>A house has just been reached.</summary>
        public event System.Action<Vector3> Arrived;

        public float Depth => (puzzle.Height + 2) * cell;
        /// <summary>True while the flow is still on its way.</summary>
        public bool Running { get; private set; }

        public void Build(NetworkPuzzle network, NetworkModels library, bool water)
        {
            (puzzle, models, isWater) = (network, library, water);
            foreach (Transform old in transform) Destroy(old.gameObject);
            houses.Clear();
            lit.Clear();
            block = new MaterialPropertyBlock();
            cell = Width / Mathf.Max(4, network.Width);
            height = (water ? 0.425f : 0.285f) * cell;
            tiles = new Tile[network.Width, network.Height];

            Slab("Frame", models.frame, new Vector3(0f, -0.16f, 0f), new Vector3(network.Width * cell + 0.7f, 0.24f, Depth + 0.4f));
            Slab("Board", models.board, new Vector3(0f, -0.1f, 0f), new Vector3(network.Width * cell + 0.3f, 0.2f, Depth));
            for (int x = 0; x < network.Width; x++)
                for (int y = 0; y < network.Height; y++)
                    if (network[x, y] != Sides.None) tiles[x, y] = Place(x, y);

            (int sx, int sy) = network.Source;
            Part(water ? models.pump : models.generator, "Source", Local(sx, sy - 1), 1f, models.material);
            Outlet(sx, sy, 2);
            feed = Strip(transform, Local(sx, sy), 2, false);
            feed.transform.localScale = new Vector3(feed.transform.localScale.x, 1f, cell * 0.55f);
            Draw(feed, 1f, true);
            foreach ((int tx, int ty) in network.Targets)
            {
                Transform house = Part(models.house, "House", Local(tx, ty + 1), 1f, models.material).transform;
                MeshRenderer window = Part(models.window, "Window", Vector3.zero, 1f, models.dark);
                window.transform.SetParent(house, false);
                window.transform.localScale = Vector3.one;
                // Seen from the middle of the house, in the axes of the model file.
                window.transform.localPosition = new Vector3(-0.14f, -0.06f, 0.21f);
                Outlet(tx, ty, 0);
                MeshRenderer stub = Strip(transform, Local(tx, ty), 0, false);
                stub.transform.localScale = new Vector3(stub.transform.localScale.x, 1f, cell * 0.55f);
                Draw(stub, 0f, false);
                houses[(tx, ty)] = (stub, window, house);
            }
            Spread(true);
        }

        private Vector3 Local(int x, int y) => new Vector3(((puzzle.Width - 1) / 2f - x) * cell, 0f, ((puzzle.Height - 1) / 2f - y) * cell);

        /// <summary>The middle of a tile.</summary>
        public Vector3 At(int x, int y) => transform.TransformPoint(Local(x, y));

        /// <summary>The tile under a point of the board, or null beside it.</summary>
        public (int x, int y)? TileAt(Vector3 point)
        {
            Vector3 local = transform.InverseTransformPoint(point);
            int x = Mathf.RoundToInt((puzzle.Width - 1) / 2f - local.x / cell), y = Mathf.RoundToInt((puzzle.Height - 1) / 2f - local.z / cell);
            return x >= 0 && y >= 0 && x < puzzle.Width && y < puzzle.Height && tiles[x, y] != null ? (x, y) : ((int, int)?)null;
        }

        /// <summary>The open ends as they are shown, for comparison with the rules.</summary>
        public Quaternion Rotation(int x, int y) => tiles[x, y].root.localRotation;

        private Tile Place(int x, int y)
        {
            (int shape, int turns) = NetworkModels.Fit(puzzle[x, y]);
            MeshRenderer body = Part((isWater ? models.pipes : models.cables)[shape], $"Tile {x} {y}", Local(x, y), 1f, puzzle.IsLocked(x, y) ? models.rusted : models.material);
            var tile = new Tile { root = body.transform, turns = turns, rest = body.transform.localPosition };
            tile.root.localRotation = NetworkModels.Turned(turns);
            for (int side = 0; side < 4; side++)
            {
                if (((int)NetworkModels.Shapes[shape] & 1 << side) == 0) continue;
                tile.strips[side] = Strip(tile.root, Vector3.zero, side, true);
            }
            return tile;
        }

        private MeshRenderer Part(Mesh mesh, string name, Vector3 at, float size, Material material)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            part.transform.SetParent(transform, false);
            part.transform.localScale = Vector3.one * (cell * size);
            // The meshes are centred, so they are lifted by half their height.
            part.transform.localPosition = at + Vector3.up * (mesh.bounds.extents.y * cell * size);
            part.GetComponent<MeshFilter>().sharedMesh = mesh;
            var skin = part.GetComponent<MeshRenderer>();
            skin.sharedMaterial = material;
            return skin;
        }

        /// <summary>The short piece from a tile to the source or a house. It never turns; the tile lies over it.</summary>
        private void Outlet(int x, int y, int side) =>
            Part((isWater ? models.pipes : models.cables)[0], "Outlet", Local(x, y), 0.985f, models.material).transform.localRotation = NetworkModels.Turned(side);

        private void Slab(string name, Material material, Vector3 at, Vector3 size)
        {
            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = name;
            Destroy(slab.GetComponent<Collider>());
            slab.transform.SetParent(transform, false);
            slab.transform.localPosition = at;
            slab.transform.localScale = size;
            slab.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>A band from the middle of a tile to one of its sides. The mesh reaches one metre along +z.</summary>
        private MeshRenderer Strip(Transform parent, Vector3 at, int side, bool onTile)
        {
            var strip = new GameObject("Strip", typeof(MeshFilter), typeof(MeshRenderer));
            strip.transform.SetParent(parent, false);
            float unit = onTile ? 1f : cell; // A tile is already scaled to its cell.
            float lift = onTile ? height / cell - parent.localPosition.y / cell : height;
            strip.transform.localPosition = at + Vector3.up * lift;
            strip.transform.localRotation = Quaternion.LookRotation(NetworkModels.Direction(side));
            strip.transform.localScale = new Vector3(0.13f * unit, 1f, 0.5f * unit);
            strip.GetComponent<MeshFilter>().sharedMesh = models.strip;
            var skin = strip.GetComponent<MeshRenderer>();
            skin.sharedMaterial = isWater ? models.water : models.power;
            skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return skin;
        }

        /// <summary>Turns a tile to where the rules have it now.</summary>
        public IEnumerator Turn(int x, int y)
        {
            Tile tile = tiles[x, y];
            Quaternion from = tile.root.localRotation, to = NetworkModels.Turned(++tile.turns);
            Spread(false);
            yield return Motion.Run(TurnSeconds, t =>
            {
                tile.root.localRotation = Quaternion.Slerp(from, to, Motion.Smooth(t));
                tile.root.localPosition = tile.rest + Vector3.up * (0.12f * cell * Mathf.Sin(t * Mathf.PI));
            });
        }

        /// <summary>A rusted tile only rattles.</summary>
        public IEnumerator Rattle(int x, int y)
        {
            Tile tile = tiles[x, y];
            Quaternion rest = NetworkModels.Turned(tile.turns);
            yield return Motion.Run(0.3f, t => tile.root.localRotation = rest * Quaternion.Euler(0f, 5f * Mathf.Sin(t * Mathf.PI * 6f) * (1f - t), 0f));
        }

        /// <summary>Finds out anew what is reached, and in which order the flow gets there.</summary>
        private void Spread(bool instantly)
        {
            HashSet<(int x, int y)> reached = puzzle.Reached();
            var seen = new HashSet<(int, int)> { puzzle.Source };
            var line = new Queue<(int x, int y, int entry)>();
            line.Enqueue((puzzle.Source.x, puzzle.Source.y, -1));
            int fresh = 0;
            while (line.Count > 0)
            {
                (int x, int y, int entry) = line.Dequeue();
                Tile tile = tiles[x, y];
                if (!tile.reached)
                {
                    tile.reached = true;
                    tile.fill = 0f;
                    tile.since = instantly ? -1f : Time.time + TurnSeconds + fresh++ * StepDelay;
                }
                tile.entry = entry;
                for (int side = 0; side < 4; side++)
                {
                    if (((int)puzzle[x, y] & 1 << side) == 0) continue;
                    (int x, int y) next = side == 0 ? (x, y + 1) : side == 1 ? (x + 1, y) : side == 2 ? (x, y - 1) : (x - 1, y);
                    if (!reached.Contains(next) || ((int)puzzle[next.x, next.y] & 1 << (side + 2) % 4) == 0 || !seen.Add(next)) continue;
                    line.Enqueue((next.x, next.y, (side + 2) % 4));
                }
            }
            foreach (Tile tile in tiles)
                if (tile != null && tile.reached && !Contains(reached, tile)) tile.reached = false;
            Running = true;
        }

        private bool Contains(HashSet<(int x, int y)> reached, Tile tile)
        {
            foreach ((int x, int y) in reached) if (tiles[x, y] == tile) return true;
            return false;
        }

        private void Update()
        {
            if (tiles == null) return;
            bool running = false;
            foreach (Tile tile in tiles)
            {
                if (tile == null) continue;
                float target = tile.reached ? Mathf.Clamp01((Time.time - tile.since) / FillSeconds) : 0f;
                tile.fill = tile.reached ? target : Mathf.MoveTowards(tile.fill, 0f, Time.deltaTime * 7f);
                running |= tile.reached ? tile.fill < 1f : tile.fill > 0f;
                for (int side = 0; side < 4; side++)
                {
                    if (tile.strips[side] == null) continue;
                    bool comesIn = tile.entry >= 0 && (side + tile.turns) % 4 == tile.entry;
                    Draw(tile.strips[side], comesIn ? Mathf.Clamp01(tile.fill * 2f) : Mathf.Clamp01(tile.fill * 2f - 1f), comesIn);
                }
            }
            foreach (KeyValuePair<(int, int), (MeshRenderer stub, MeshRenderer window, Transform house)> home in houses)
            {
                Tile tile = tiles[home.Key.Item1, home.Key.Item2];
                bool served = tile.reached && tile.fill >= 1f;
                Draw(home.Value.stub, served ? 1f : 0f, false);
                if (served == lit.Contains(home.Key)) continue;
                home.Value.window.sharedMaterial = served ? models.lit : models.dark;
                if (!served)
                {
                    lit.Remove(home.Key);
                    continue;
                }
                lit.Add(home.Key);
                StartCoroutine(Motion.Pop(home.Value.house, Vector3.one * cell, 0.35f));
                Arrived?.Invoke(home.Value.house.position + Vector3.up * cell * 0.5f);
            }
            Running = running;
        }

        private void Draw(MeshRenderer strip, float fill, bool inward)
        {
            strip.enabled = fill > 0f;
            if (fill <= 0f) return;
            block.SetFloat(Fill, fill);
            block.SetFloat(Inward, inward ? 1f : 0f);
            strip.SetPropertyBlock(block);
        }
    }
}
