using System;
using System.Collections.Generic;
using System.Linq;

namespace Rebuild.Core
{
    /// <summary>
    /// A narrow yard full of wrecks. Everything slides only along its own length; the truck, letter 'A',
    /// must reach the gate at the right end of its row.
    /// </summary>
    public sealed class YardPuzzle
    {
        public const char Truck = 'A';

        private readonly char[,] cells;
        private readonly Dictionary<char, (int x, int y, int length, bool across)> pieces = new Dictionary<char, (int, int, int, bool)>();

        /// <param name="rows">Top row first. '.' is free, '#' is a wall, a letter is a piece of two or three cells in line.</param>
        public YardPuzzle(string id, int best, params string[] rows)
        {
            Id = id;
            Best = best;
            Height = rows.Length;
            Width = rows[0].Length;
            cells = new char[Width, Height];
            var found = new Dictionary<char, List<(int x, int y)>>();
            for (int y = 0; y < Height; y++)
            {
                if (rows[y].Length != Width) throw new ArgumentException($"Yard '{id}': all rows must be equally wide.");
                for (int x = 0; x < Width; x++)
                {
                    char c = cells[x, y] = rows[y][x];
                    if (c == '.' || c == '#') continue;
                    if (!found.TryGetValue(c, out List<(int x, int y)> list)) found[c] = list = new List<(int, int)>();
                    list.Add((x, y));
                }
            }
            foreach (KeyValuePair<char, List<(int x, int y)>> pair in found)
            {
                List<(int x, int y)> at = pair.Value;
                bool across = at.All(c => c.y == at[0].y);
                bool line = at.Count > 1 && at.Select((c, i) => across ? c == (at[0].x + i, at[0].y) : c == (at[0].x, at[0].y + i)).All(ok => ok);
                if (!line) throw new ArgumentException($"Yard '{id}': piece '{pair.Key}' is not a straight line.");
                pieces[pair.Key] = (at[0].x, at[0].y, at.Count, across);
            }
            if (!pieces.TryGetValue(Truck, out (int x, int y, int length, bool across) truck) || !truck.across) throw new ArgumentException($"Yard '{id}' needs a truck that lies across.");
        }

        public string Id { get; }

        /// <summary>The fewest moves that open the way, counted when the level was made.</summary>
        public int Best { get; }

        public int Width { get; }

        /// <summary>Rows counted from the top: y 0 is the far wall.</summary>
        public int Height { get; }

        public int Moves { get; private set; }
        public char this[int x, int y] => cells[x, y];
        public IEnumerable<char> Pieces => pieces.Keys;
        public (int x, int y, int length, bool across) Where(char piece) => pieces[piece];

        /// <summary>The truck stands at the gate and drives out by itself.</summary>
        public bool IsSolved => pieces[Truck].x + pieces[Truck].length == Width;

        public int Stars => !IsSolved ? 0 : Moves <= Best ? 3 : Moves <= Best + Math.Max(3, Best / 2) ? 2 : 1;

        /// <summary>How far a piece can slide: backwards (left or up, as a negative number) and forwards.</summary>
        public (int back, int forward) Reach(char piece)
        {
            (int x, int y, int length, bool across) = pieces[piece];
            int back = 0, forward = 0;
            while (Free(across ? x - back - 1 : x, across ? y : y - back - 1)) back++;
            while (Free(across ? x + length + forward : x, across ? y : y + length + forward)) forward++;
            return (-back, forward);
        }

        /// <summary>Slides a piece. However far it goes, one slide is one move.</summary>
        public bool Slide(char piece, int distance)
        {
            if (distance == 0 || IsSolved || !pieces.ContainsKey(piece)) return false;
            (int back, int forward) = Reach(piece);
            if (distance < back || distance > forward) return false;
            Put(piece, distance);
            Moves++;
            return true;
        }

        /// <summary>The fewest moves from here, or -1. The search stops at the limit of states.</summary>
        public int Solve(int limit = 200000)
        {
            var seen = new HashSet<string> { Key() };
            var queue = new Queue<(string rows, int moves)>();
            queue.Enqueue((Key(), 0));
            while (queue.Count > 0 && seen.Count < limit)
            {
                (string rows, int moves) = queue.Dequeue();
                YardPuzzle yard = At(rows);
                if (yard.IsSolved) return moves;
                foreach (char piece in yard.pieces.Keys.ToList())
                {
                    (int back, int forward) = yard.Reach(piece);
                    for (int d = back; d <= forward; d++)
                    {
                        if (d == 0) continue;
                        yard.Put(piece, d);
                        string key = yard.Key();
                        if (seen.Add(key)) queue.Enqueue((key, moves + 1));
                        yard.Put(piece, -d);
                    }
                }
            }
            return -1;
        }

        public string[] Rows() => Key().Split('/');

        private YardPuzzle At(string key) => new YardPuzzle(Id, Best, key.Split('/'));

        private bool Free(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height && cells[x, y] == '.';

        private void Put(char piece, int distance)
        {
            (int x, int y, int length, bool across) = pieces[piece];
            for (int i = 0; i < length; i++) cells[across ? x + i : x, across ? y : y + i] = '.';
            if (across) x += distance;
            else y += distance;
            for (int i = 0; i < length; i++) cells[across ? x + i : x, across ? y : y + i] = piece;
            pieces[piece] = (x, y, length, across);
        }

        private string Key()
        {
            var key = new char[(Width + 1) * Height - 1];
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++) key[y * (Width + 1) + x] = cells[x, y];
                if (y > 0) key[y * (Width + 1) - 1] = '/';
            }
            return new string(key);
        }
    }
}
