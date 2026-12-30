using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Rebuild.Game
{
    /// <summary>All texts, from the table Resources/Texts.txt. A new language is one more column there.</summary>
    public static class Texts
    {
        private static readonly Dictionary<string, string[]> Table = new Dictionary<string, string[]>();
        private static string[] languages;
        private static int current = -1;

        public static IReadOnlyList<string> Languages
        {
            get
            {
                Read();
                return languages;
            }
        }

        public static IEnumerable<string> Keys
        {
            get
            {
                Read();
                return Table.Keys;
            }
        }

        /// <summary>The language's code. An unknown one falls back to English.</summary>
        public static string Language
        {
            get
            {
                Read();
                return languages[current];
            }
            set
            {
                Read();
                current = Array.IndexOf(languages, value);
                if (current < 0) current = Array.IndexOf(languages, "en");
            }
        }

        public static string Get(string key, params object[] values)
        {
            Read();
            return In(current, key, values);
        }

        public static string In(int language, string key, params object[] values)
        {
            if (!Table.TryGetValue(key, out string[] row))
            {
                Debug.LogError($"There is no text for '{key}'.");
                return key;
            }
            return values.Length == 0 ? row[language] : string.Format(row[language], values);
        }

        private static void Read()
        {
            if (languages != null) return;
            foreach (string line in Resources.Load<TextAsset>("Texts").text.Split('\n').Select(l => l.TrimEnd('\r')))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                string[] cells = line.Split('|');
                if (languages == null)
                {
                    languages = cells.Skip(1).ToArray();
                    continue;
                }
                if (cells.Length != languages.Length + 1) throw new FormatException($"The text '{cells[0]}' has {cells.Length - 1} languages instead of {languages.Length}.");
                Table.Add(cells[0], cells.Skip(1).Select(c => c.Replace("\\n", "\n")).ToArray());
            }
            Language = Application.systemLanguage == SystemLanguage.Turkish ? "tr" : "en";
        }
    }
}
