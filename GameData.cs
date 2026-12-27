// <copyright file="GameData.cs" company="None">
// Copyright (c) None. All rights reserved.
// </copyright>

namespace ItemHighlight
{
    using System.Globalization;

    /// <summary>A kind of mod, whatever its tier. <paramref name="Text" /> has # for each rolled number.</summary>
    /// <param name="Id">The game's code for the type, such as "IncreasedLife". Rules store this.</param>
    /// <param name="Slot">P, S, C or O: prefix, suffix, corrupted, other (implicits, uniques).</param>
    /// <param name="Text">What the game shows.</param>
    internal sealed record ModType(string Id, char Slot, string Text);

    /// <summary>Where a shown number comes from, and what it can roll.</summary>
    internal readonly record struct Roll(int Stat, double Scale, double Min, double Max);

    /// <summary>A mod as the game stores it: one tier of a <see cref="ModType" />.</summary>
    internal sealed record ModInfo(string TypeId, char Slot, Roll[] Rolls);

    /// <summary>An item base and the mod types that can roll on it.</summary>
    internal sealed record BaseInfo(string Path, string Name, string ClassId, string ClassName, int Pool);

    /// <summary>
    ///     The game's mods and item bases, from Data.tsv (made by tools/make_data.py, which describes the format).
    /// </summary>
    internal sealed class GameData
    {
        private readonly Dictionary<int, string[]> pools = new();
        private readonly Dictionary<(string Type, string Line), int> lines = new();

        /// <summary>Gets the mod types by id.</summary>
        public Dictionary<string, ModType> Types { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the mods by id.</summary>
        public Dictionary<string, ModInfo> Mods { get; } = new(StringComparer.Ordinal);

        /// <summary>Gets the item bases by metadata path.</summary>
        public Dictionary<string, BaseInfo> Bases { get; } = new(StringComparer.Ordinal);

        /// <summary>Loads the list that is built into the plugin.</summary>
        public static GameData LoadBuiltIn()
        {
            using var stream = typeof(GameData).Assembly.GetManifestResourceStream("ItemHighlight.Data.tsv")
                ?? throw new InvalidOperationException("Data.tsv is missing from the plugin");
            using var reader = new StreamReader(stream);
            return Load(reader);
        }

        public static GameData Load(TextReader reader)
        {
            var data = new GameData();
            while (reader.ReadLine() is { } line)
            {
                var f = line.Split('\t');
                switch (f[0])
                {
                    case "T":
                        data.Types[f[1]] = new ModType(f[1], f[2][0], f[3]);
                        break;
                    case "M":
                        data.Mods[f[1]] = new ModInfo(f[2], f[3][0], f.Skip(4).Select(ParseRoll).ToArray());
                        break;
                    case "P":
                        data.pools[int.Parse(f[1], CultureInfo.InvariantCulture)] = f[2].Split(',', StringSplitOptions.RemoveEmptyEntries);
                        break;
                    case "B":
                        data.Bases[f[1]] = new BaseInfo(f[1], f[2], f[3], f[4], int.Parse(f[5], CultureInfo.InvariantCulture));
                        break;
                }
            }

            return data;
        }

        /// <summary>The mod types that can roll on any of these bases.</summary>
        public HashSet<string> PoolOf(IEnumerable<BaseInfo> bases) =>
            bases.Select(b => b.Pool).Distinct().SelectMany(p => this.pools.GetValueOrDefault(p) ?? Array.Empty<string>()).ToHashSet(StringComparer.Ordinal);

        /// <summary>The bases that a rule's item types stand for.</summary>
        public IEnumerable<BaseInfo> BasesOf(IEnumerable<RuleItem> items)
        {
            var ids = items.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
            return this.Bases.Values.Where(b => ids.Contains(b.Path) || ids.Contains(RuleItem.ClassPrefix + b.ClassId));
        }

        /// <summary>What each shown number of a mod type can be, over all its tiers.</summary>
        public List<(double Min, double Max)> RangesOf(string typeId)
        {
            var mods = this.Mods.Values.Where(m => m.TypeId == typeId).ToList();
            if (mods.Any(m => m.Slot != 'O')) mods.RemoveAll(m => m.Slot == 'O');
            var numbers = Math.Min(this.TextOf(typeId).Count(c => c == '#'), mods.Select(m => m.Rolls.Length).DefaultIfEmpty().Max());
            return Enumerable.Range(0, numbers).Select(i => mods.Where(m => m.Rolls.Length > i).Select(m => m.Rolls[i]).ToList())
                .Select(rolls => (rolls.Min(r => r.Min), rolls.Max(r => r.Max))).ToList();
        }

        /// <summary>The text of a mod type; its id when a patch added it after the list was made.</summary>
        public string TextOf(string typeId) => this.Types.TryGetValue(typeId, out var type) ? type.Text : typeId;

        /// <summary>Which of a mod type's numbers belongs to this line of its text; -1 when it has no such line.</summary>
        public int NumberOf(string typeId, string line)
        {
            if (this.lines.TryGetValue((typeId, line), out var known)) return known;
            int number = 0, found = -1;
            foreach (var part in this.TextOf(typeId).Split(" / "))
            {
                if (part == line)
                {
                    found = number;
                    break;
                }

                number += part.Count(c => c == '#');
            }

            return this.lines[(typeId, line)] = found;
        }

        private static Roll ParseRoll(string text)
        {
            var p = text.Split(':');
            double Number(int i) => double.Parse(p[i], CultureInfo.InvariantCulture);
            return new Roll(int.Parse(p[0], CultureInfo.InvariantCulture), Number(1), Number(2), Number(3));
        }
    }
}
