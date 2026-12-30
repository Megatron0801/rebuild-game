using System;
using System.Collections.Generic;

namespace Rebuild.Core
{
    public enum BlockKind
    {
        Empty,
        /// <summary>Breaks with one hit.</summary>
        Weak,
        /// <summary>Cracks with the first hit and breaks with the second.</summary>
        Strong,
        /// <summary>Must survive: an old mural, a neighbour's wall, a nesting bird.</summary>
        Protected
    }

    public sealed class DemolitionPlan
    {
        private readonly BlockKind[,] blocks;

        /// <param name="rows">Top row first. '.' empty, 'w' weak, 'S' strong, 'P' protected.</param>
        public DemolitionPlan(string id, int swings, params string[] rows)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("A plan needs an id.", nameof(id));
            if (swings < 1) throw new ArgumentOutOfRangeException(nameof(swings));
            if (rows == null || rows.Length == 0) throw new ArgumentException("A plan needs rows.", nameof(rows));
            Id = id;
            Swings = swings;
            Width = rows[0].Length;
            Height = rows.Length;
            blocks = new BlockKind[Width, Height];
            for (int y = 0; y < Height; y++)
            {
                string row = rows[Height - 1 - y];
                if (row.Length != Width) throw new ArgumentException("All rows must be equally wide.", nameof(rows));
                for (int x = 0; x < Width; x++) blocks[x, y] = Parse(row[x]);
            }
        }

        public string Id { get; }
        public int Swings { get; }
        public int Width { get; }

        /// <summary>Rows counted from the ground: y 0 stands on the street.</summary>
        public int Height { get; }

        public BlockKind this[int x, int y] => blocks[x, y];

        private static BlockKind Parse(char c)
        {
            switch (c)
            {
                case '.': return BlockKind.Empty;
                case 'w': return BlockKind.Weak;
                case 'S': return BlockKind.Strong;
                case 'P': return BlockKind.Protected;
                default: throw new ArgumentException($"Unknown block '{c}'.");
            }
        }
    }

    /// <summary>What one swing of the crane did, in the order it should be shown.</summary>
    public sealed class SwingResult
    {
        public bool Hit { get; internal set; }
        public bool Cracked { get; internal set; }
        public List<(int x, int y)> Broken { get; } = new List<(int, int)>();
        /// <summary>Blocks that lost their support and came down after the hit.</summary>
        public List<(int x, int y)> Fallen { get; } = new List<(int, int)>();
        public bool ProtectedLost { get; internal set; }
    }

    /// <summary>
    /// Taking down an unsafe building with a wrecking ball. A block stands while it rests on the block
    /// below, or hangs between two standing neighbours. The player looks for the few hits that bring
    /// the rest down by itself, without losing what must be kept.
    /// </summary>
    public sealed class DemolitionSession
    {
        private readonly BlockKind[,] blocks;
        private readonly bool[,] cracked;

        public DemolitionSession(DemolitionPlan plan)
        {
            Plan = plan ?? throw new ArgumentNullException(nameof(plan));
            blocks = new BlockKind[plan.Width, plan.Height];
            cracked = new bool[plan.Width, plan.Height];
            for (int x = 0; x < plan.Width; x++)
                for (int y = 0; y < plan.Height; y++) blocks[x, y] = plan[x, y];
            if (Settle().Count > 0) throw new ArgumentException($"Plan '{plan.Id}' does not stand on its own.");
        }

        private DemolitionSession(DemolitionSession other)
        {
            Plan = other.Plan;
            blocks = (BlockKind[,])other.blocks.Clone();
            cracked = (bool[,])other.cracked.Clone();
            SwingsUsed = other.SwingsUsed;
            Failed = other.Failed;
        }

        public DemolitionPlan Plan { get; }
        public int SwingsUsed { get; private set; }
        public bool Failed { get; private set; }

        public int Remaining
        {
            get
            {
                int count = 0;
                foreach (BlockKind kind in blocks) if (kind == BlockKind.Weak || kind == BlockKind.Strong) count++;
                return count;
            }
        }

        public bool IsComplete => !Failed && Remaining == 0;
        public bool OutOfSwings => !IsComplete && SwingsUsed >= Plan.Swings;
        public BlockKind this[int x, int y] => blocks[x, y];
        public bool IsCracked(int x, int y) => cracked[x, y];

        /// <summary>
        /// One star for finishing, one for keeping a swing in hand, one for finishing in the fewest swings possible.
        /// </summary>
        public int Stars(int best) => !IsComplete ? 0 : 1 + (SwingsUsed < Plan.Swings ? 1 : 0) + (SwingsUsed <= best ? 1 : 0);

        /// <summary>The ball comes from the side and meets the first block in its row.</summary>
        public SwingResult Swing(int row, bool fromLeft)
        {
            var result = new SwingResult();
            if (Failed || IsComplete || OutOfSwings || row < 0 || row >= Plan.Height) return result;
            int x = fromLeft ? 0 : Plan.Width - 1, step = fromLeft ? 1 : -1;
            while (x >= 0 && x < Plan.Width && blocks[x, row] == BlockKind.Empty) x += step;
            // A swing through empty air costs nothing.
            if (x < 0 || x >= Plan.Width) return result;
            SwingsUsed++;
            result.Hit = true;
            if (blocks[x, row] == BlockKind.Protected)
            {
                result.ProtectedLost = Failed = true;
                return result;
            }
            if (blocks[x, row] == BlockKind.Strong && !cracked[x, row])
            {
                cracked[x, row] = true;
                result.Cracked = true;
                return result;
            }
            blocks[x, row] = BlockKind.Empty;
            result.Broken.Add((x, row));
            foreach ((int fx, int fy, BlockKind kind) in Settle())
            {
                result.Fallen.Add((fx, fy));
                if (kind == BlockKind.Protected) result.ProtectedLost = Failed = true;
            }
            return result;
        }

        /// <summary>The fewest swings that solve the plan, or -1. Used to check levels and to grade stars.</summary>
        public static int Solve(DemolitionPlan plan)
        {
            var queue = new Queue<DemolitionSession>();
            var seen = new HashSet<string>();
            var start = new DemolitionSession(plan);
            queue.Enqueue(start);
            seen.Add(start.Key());
            while (queue.Count > 0)
            {
                DemolitionSession state = queue.Dequeue();
                if (state.IsComplete) return state.SwingsUsed;
                for (int row = 0; row < plan.Height; row++)
                    for (int side = 0; side < 2; side++)
                    {
                        var next = new DemolitionSession(state);
                        if (next.Swing(row, side == 0).Hit && !next.Failed && seen.Add(next.Key())) queue.Enqueue(next);
                    }
            }
            return -1;
        }

        private List<(int, int, BlockKind)> Settle()
        {
            var fallen = new List<(int, int, BlockKind)>();
            var standing = new bool[Plan.Width, Plan.Height];
            for (int y = 0; y < Plan.Height; y++)
            {
                for (int x = 0; x < Plan.Width; x++)
                    standing[x, y] = blocks[x, y] != BlockKind.Empty && (y == 0 || standing[x, y - 1]);
                // A lintel: an unbroken run hangs if it is held on both ends, and spans at most two blocks.
                for (int x = 0; x < Plan.Width; x++)
                {
                    if (blocks[x, y] == BlockKind.Empty || standing[x, y]) continue;
                    int end = x;
                    while (end < Plan.Width && blocks[end, y] != BlockKind.Empty && !standing[end, y]) end++;
                    bool held = x > 0 && standing[x - 1, y] && end < Plan.Width && standing[end, y] && end - x <= 2;
                    if (held) for (int i = x; i < end; i++) standing[i, y] = true;
                    x = end;
                }
                for (int x = 0; x < Plan.Width; x++)
                {
                    if (blocks[x, y] == BlockKind.Empty || standing[x, y]) continue;
                    fallen.Add((x, y, blocks[x, y]));
                    blocks[x, y] = BlockKind.Empty;
                }
            }
            return fallen;
        }

        private string Key()
        {
            var key = new char[Plan.Width * Plan.Height];
            for (int x = 0; x < Plan.Width; x++)
                for (int y = 0; y < Plan.Height; y++)
                    key[y * Plan.Width + x] = (char)('a' + (int)blocks[x, y] * 2 + (cracked[x, y] ? 1 : 0));
            return new string(key) + SwingsUsed;
        }
    }
}
