using System;
using System.Collections.Generic;

namespace Rebuild.Core
{
    /// <summary>The open sides of a pipe or cable tile.</summary>
    [Flags]
    public enum Sides
    {
        None = 0,
        Up = 1,
        Right = 2,
        Down = 4,
        Left = 8
    }

    /// <summary>
    /// Turning broken pipes or cables until water or power reaches every target again. Every generated
    /// network starts from a working one, so it can always be solved.
    /// </summary>
    public sealed class NetworkPuzzle
    {
        private readonly Sides[,] tiles;
        private readonly bool[,] locked;
        private readonly HashSet<(int, int)> targets = new HashSet<(int, int)>();

        private NetworkPuzzle(int width, int height)
        {
            Width = width;
            Height = height;
            tiles = new Sides[width, height];
            locked = new bool[width, height];
        }

        public int Width { get; }
        public int Height { get; }
        public (int x, int y) Source { get; private set; }
        public IReadOnlyCollection<(int x, int y)> Targets => targets;
        public int Turns { get; private set; }

        /// <summary>Quarter turns that the best player needs.</summary>
        public int BestTurns { get; private set; }

        public Sides this[int x, int y] => tiles[x, y];

        /// <summary>A rusted tile that cannot turn. It already lies the right way.</summary>
        public bool IsLocked(int x, int y) => locked[x, y];

        public bool IsSolved
        {
            get
            {
                HashSet<(int, int)> reached = Reached();
                foreach ((int, int) target in targets) if (!reached.Contains(target)) return false;
                return true;
            }
        }

        public int Stars => !IsSolved ? 0 : Turns <= BestTurns ? 3 : Turns <= BestTurns * 1.5f + 2 ? 2 : 1;

        /// <param name="deadEnds">Tiles beyond the working line, on branches that lead nowhere, so that the way is not given away.</param>
        public static NetworkPuzzle Generate(int seed, int width, int height, int targetCount, int lockedCount = 0, int deadEnds = 0)
        {
            if (width < 2 || height < 2 || width > 12 || height > 12) throw new ArgumentOutOfRangeException(nameof(width));
            if (targetCount < 1 || targetCount > width) throw new ArgumentOutOfRangeException(nameof(targetCount));
            var random = new Lottery(seed);
            for (int attempt = 0; attempt < 200; attempt++)
            {
                NetworkPuzzle puzzle = Tree(random, width, height, targetCount, lockedCount, deadEnds);
                if (puzzle != null) return puzzle;
            }
            throw new InvalidOperationException($"No network for seed {seed}.");
        }

        /// <summary>Turns a tile a quarter clockwise. Returns false for empty and rusted tiles.</summary>
        public bool Turn(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Width || y >= Height || tiles[x, y] == Sides.None || locked[x, y] || IsSolved) return false;
            tiles[x, y] = Clockwise(tiles[x, y]);
            Turns++;
            return true;
        }

        /// <summary>Every tile that the source reaches now.</summary>
        public HashSet<(int x, int y)> Reached()
        {
            var reached = new HashSet<(int, int)> { Source };
            var open = new Queue<(int x, int y)>();
            open.Enqueue(Source);
            while (open.Count > 0)
            {
                (int x, int y) = open.Dequeue();
                for (int i = 0; i < 4; i++)
                {
                    var side = (Sides)(1 << i);
                    if ((tiles[x, y] & side) == 0) continue;
                    (int nx, int ny) = Step(x, y, i);
                    if (nx < 0 || ny < 0 || nx >= Width || ny >= Height) continue;
                    if ((tiles[nx, ny] & (Sides)(1 << (i + 2) % 4)) != 0 && reached.Add((nx, ny))) open.Enqueue((nx, ny));
                }
            }
            return reached;
        }

        public static Sides Clockwise(Sides sides) => (Sides)(((int)sides << 1 | (int)sides >> 3) & 15);

        private static (int, int) Step(int x, int y, int side) =>
            side == 0 ? (x, y + 1) : side == 1 ? (x + 1, y) : side == 2 ? (x, y - 1) : (x - 1, y);

        /// <summary>Grows a random tree from the source, keeps the branches that lead to targets, then turns the tiles.</summary>
        private static NetworkPuzzle Tree(Lottery random, int width, int height, int targetCount, int lockedCount, int deadEnds)
        {
            var puzzle = new NetworkPuzzle(width, height) { Source = (random.Next(width), 0) };
            var from = new Dictionary<(int, int), (int x, int y, int side)>();
            var stack = new List<(int x, int y)> { puzzle.Source };
            var visited = new HashSet<(int, int)> { puzzle.Source };
            while (stack.Count > 0)
            {
                // Mostly follow the newest branch, for long winding lines.
                int pick = random.Next(4) == 0 ? random.Next(stack.Count) : stack.Count - 1;
                (int x, int y) = stack[pick];
                var free = new List<int>();
                for (int i = 0; i < 4; i++)
                {
                    (int nx, int ny) = Step(x, y, i);
                    if (nx >= 0 && ny >= 0 && nx < width && ny < height && !visited.Contains((nx, ny))) free.Add(i);
                }
                if (free.Count == 0)
                {
                    stack.RemoveAt(pick);
                    continue;
                }
                int side = free[random.Next(free.Count)];
                (int tx, int ty) = Step(x, y, side);
                visited.Add((tx, ty));
                from[(tx, ty)] = (x, y, side);
                stack.Add((tx, ty));
            }

            // Targets are houses along the far edge.
            var columns = new List<int>();
            for (int x = 0; x < width; x++) columns.Add(x);
            while (puzzle.targets.Count < targetCount)
            {
                int i = random.Next(columns.Count);
                puzzle.targets.Add((columns[i], height - 1));
                columns.RemoveAt(i);
            }
            foreach ((int, int) target in puzzle.targets)
            {
                (int x, int y) at = target;
                while (at != puzzle.Source)
                {
                    (int px, int py, int side) = from[at];
                    puzzle.tiles[at.x, at.y] |= (Sides)(1 << (side + 2) % 4);
                    puzzle.tiles[px, py] |= (Sides)(1 << side);
                    at = (px, py);
                }
            }

            var turning = new List<(int x, int y)>();
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                    if (puzzle.tiles[x, y] != Sides.None && puzzle.tiles[x, y] != (Sides)15) turning.Add((x, y));
            for (int i = 0; i < lockedCount && turning.Count > 3; i++)
            {
                int pick = random.Next(turning.Count);
                puzzle.locked[turning[pick].x, turning[pick].y] = true;
                turning.RemoveAt(pick);
            }
            // Dead ends follow the same tree. The houses' row stays clear, and a branch never leaves the source.
            var spare = new List<(int x, int y)>();
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height - 1; y++)
                    if (puzzle.tiles[x, y] == Sides.None) spare.Add((x, y));
            var extra = new List<(int x, int y)>();
            var line = new HashSet<(int, int)>(turning);
            for (int tries = 0; extra.Count < deadEnds && tries < 60 && spare.Count > 0; tries++)
            {
                (int x, int y) at = spare[random.Next(spare.Count)];
                var branch = new List<(int x, int y)>();
                while (puzzle.tiles[at.x, at.y] == Sides.None)
                {
                    branch.Add(at);
                    (int px, int py, int _) = from[at];
                    at = (px, py);
                }
                bool clear = at != puzzle.Source && (line.Contains(at) || extra.Contains(at)) && branch.Count > 0 && branch.TrueForAll(b => b.y < height - 1);
                if (!clear || extra.Count + branch.Count > deadEnds + 1) continue;
                foreach ((int x, int y) cell in branch)
                {
                    (int px, int py, int side) = from[cell];
                    puzzle.tiles[cell.x, cell.y] |= (Sides)(1 << (side + 2) % 4);
                    puzzle.tiles[px, py] |= (Sides)(1 << side);
                    extra.Add(cell);
                    spare.Remove(cell);
                }
            }
            turning.RemoveAll(t => puzzle.tiles[t.x, t.y] == (Sides)15);
            foreach ((int x, int y) in extra)
                for (int i = random.Next(4); i > 0; i--) puzzle.tiles[x, y] = Clockwise(puzzle.tiles[x, y]);
            int best = 0;
            foreach ((int x, int y) in turning)
            {
                Sides right = puzzle.tiles[x, y];
                int turns = random.Next(4);
                for (int i = 0; i < turns; i++) puzzle.tiles[x, y] = Clockwise(puzzle.tiles[x, y]);
                Sides now = puzzle.tiles[x, y];
                while (now != right)
                {
                    now = Clockwise(now);
                    best++;
                }
            }
            puzzle.BestTurns = best;
            return best >= turning.Count && !puzzle.IsSolved ? puzzle : null;
        }
    }
}
