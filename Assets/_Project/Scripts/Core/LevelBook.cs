using System;
using System.Collections.Generic;

namespace Rebuild.Core
{
    /// <summary>
    /// Levels that were made and solved in advance, by tools/LevelMaker, because the search is too slow
    /// for a phone. One level a line: kind|number|difficulty|best|swings|rows/rows/rows, easiest first.
    /// </summary>
    public sealed class LevelBook
    {
        private readonly List<string[]> yards = new List<string[]>();
        private readonly List<string[]> demolitions = new List<string[]>();

        public LevelBook(string text)
        {
            if (text == null) throw new ArgumentNullException(nameof(text));
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                string[] cells = line.Split('|');
                if (cells.Length != 6) throw new FormatException($"Level line '{line}' needs six cells.");
                if (cells[0] == "yard") yards.Add(cells);
                else if (cells[0] == "demolition") demolitions.Add(cells);
                else throw new FormatException($"Unknown level kind '{cells[0]}'.");
            }
        }

        public int YardCount => yards.Count;
        public int DemolitionCount => demolitions.Count;

        /// <summary>A yard by its place in the book. Numbers past the end start again.</summary>
        public YardPuzzle Yard(int number)
        {
            string[] cells = yards[number % yards.Count];
            return new YardPuzzle("yard_" + cells[1], int.Parse(cells[3]), cells[5].Split('/'));
        }

        /// <summary>A demolition by its place in the book, with the fewest swings that solve it.</summary>
        public (DemolitionPlan plan, int best) Demolition(int number)
        {
            string[] cells = demolitions[number % demolitions.Count];
            return (new DemolitionPlan("demolition_" + cells[1], int.Parse(cells[4]), cells[5].Split('/')), int.Parse(cells[3]));
        }
    }
}
