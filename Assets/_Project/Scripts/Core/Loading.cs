using System;
using System.Collections.Generic;
using System.Linq;

namespace Rebuild.Core
{
    /// <summary>One item for the truck: the cells it covers, from its lower left corner.</summary>
    public sealed class LoadItem
    {
        internal LoadItem(int id, IEnumerable<(int x, int y)> cells)
        {
            Id = id;
            Cells = Settle(cells);
        }

        public int Id { get; }
        public IReadOnlyList<(int x, int y)> Cells { get; private set; }
        public bool IsLoaded { get; internal set; }

        /// <summary>Where its lower left corner stands on the bed, once it is loaded.</summary>
        public (int x, int y) At { get; internal set; }

        internal void Turn() => Cells = Settle(Cells.Select(c => (c.y, -c.x)));

        private static List<(int x, int y)> Settle(IEnumerable<(int x, int y)> cells)
        {
            List<(int x, int y)> all = cells.ToList();
            int left = all.Min(c => c.x), low = all.Min(c => c.y);
            return all.Select(c => (c.x - left, c.y - low)).OrderBy(c => c.Item2).ThenBy(c => c.Item1).ToList();
        }
    }

    /// <summary>
    /// Loading the truck in one go. The items are cut from a full bed, so they always fit; the player
    /// finds how. Items can be turned and taken off again at no cost.
    /// </summary>
    public sealed class LoadingPuzzle
    {
        private readonly LoadItem[,] bed;
        private readonly List<LoadItem> items = new List<LoadItem>();

        private LoadingPuzzle(int width, int height)
        {
            Width = width;
            Height = height;
            bed = new LoadItem[width, height];
        }

        public int Width { get; }
        public int Height { get; }
        public IReadOnlyList<LoadItem> Items => items;

        /// <summary>Times an item was put on the bed.</summary>
        public int Placements { get; private set; }

        public LoadItem this[int x, int y] => bed[x, y];
        public bool IsSolved => items.All(i => i.IsLoaded);

        /// <summary>Three stars allow two second thoughts.</summary>
        public int Stars => !IsSolved ? 0 : Placements <= items.Count + 2 ? 3 : Placements <= items.Count * 2 + 2 ? 2 : 1;

        /// <param name="spare">Cells of the bed that stay empty, which makes the puzzle easier.</param>
        public static LoadingPuzzle Generate(int seed, int width, int height, int itemCount, int spare = 0)
        {
            int cells = width * height - spare;
            if (width < 3 || height < 2 || width > 8 || height > 8) throw new ArgumentOutOfRangeException(nameof(width));
            if (spare < 0 || itemCount < 2 || itemCount * 2 > cells || itemCount * 5 < cells) throw new ArgumentOutOfRangeException(nameof(itemCount));
            var random = new Lottery(seed);
            for (int attempt = 0; attempt < 2000; attempt++)
            {
                LoadingPuzzle puzzle = Cut(random, width, height, itemCount, spare);
                if (puzzle != null) return puzzle;
            }
            throw new InvalidOperationException($"No load for seed {seed}.");
        }

        public bool CanPlace(LoadItem item, int x, int y)
        {
            foreach ((int cx, int cy) in item.Cells)
            {
                int bx = x + cx, by = y + cy;
                if (bx < 0 || by < 0 || bx >= Width || by >= Height || bed[bx, by] != null && bed[bx, by] != item) return false;
            }
            return true;
        }

        /// <summary>Puts an item on the bed, or moves it there from another place on the bed.</summary>
        public bool Place(LoadItem item, int x, int y)
        {
            if (!CanPlace(item, x, y)) return false;
            if (item.IsLoaded && item.At == (x, y)) return true;
            Take(item);
            foreach ((int cx, int cy) in item.Cells) bed[x + cx, y + cy] = item;
            item.At = (x, y);
            item.IsLoaded = true;
            Placements++;
            return true;
        }

        public void Take(LoadItem item)
        {
            if (!item.IsLoaded) return;
            foreach ((int cx, int cy) in item.Cells) bed[item.At.x + cx, item.At.y + cy] = null;
            item.IsLoaded = false;
        }

        /// <summary>Turns an item a quarter clockwise. An item on the bed is taken off first.</summary>
        public void Turn(LoadItem item)
        {
            Take(item);
            item.Turn();
        }

        private static LoadingPuzzle Cut(Lottery random, int width, int height, int itemCount, int spare)
        {
            var free = new HashSet<(int x, int y)>();
            for (int x = 0; x < width; x++) for (int y = 0; y < height; y++) free.Add((x, y));
            for (int i = 0; i < spare; i++) free.Remove((random.Next(width), random.Next(height)));
            if (free.Count != width * height - spare) return null;

            // Every item starts from one cell and they grow in turns, so their sizes stay close.
            var shapes = new List<List<(int x, int y)>>();
            for (int i = 0; i < itemCount; i++)
            {
                (int x, int y) cell = Pick(random, free);
                free.Remove(cell);
                shapes.Add(new List<(int x, int y)> { cell });
            }
            while (free.Count > 0)
            {
                bool grew = false;
                foreach (List<(int x, int y)> shape in shapes.OrderBy(s => s.Count).ToList())
                {
                    if (shape.Count >= 5) continue;
                    var edge = new HashSet<(int x, int y)>();
                    foreach ((int x, int y) in shape)
                        foreach ((int, int) next in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                            if (free.Contains(next)) edge.Add(next);
                    if (edge.Count == 0) continue;
                    (int x, int y) cell = Pick(random, edge);
                    shape.Add(cell);
                    free.Remove(cell);
                    grew = true;
                    break;
                }
                if (!grew) return null;
            }
            if (shapes.Any(s => s.Count < 2)) return null;

            var puzzle = new LoadingPuzzle(width, height);
            foreach (List<(int x, int y)> shape in shapes)
            {
                var item = new LoadItem(puzzle.items.Count, shape);
                for (int i = random.Next(4); i > 0; i--) item.Turn();
                puzzle.items.Add(item);
            }
            return puzzle;
        }

        private static (int x, int y) Pick(Lottery random, HashSet<(int x, int y)> from)
        {
            // Sorted, because the order of a set is not promised to be the same everywhere.
            List<(int x, int y)> sorted = from.OrderBy(c => c.y).ThenBy(c => c.x).ToList();
            return sorted[random.Next(sorted.Count)];
        }
    }
}
