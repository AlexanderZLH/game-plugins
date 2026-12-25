namespace PitGuide;

// The plugin matches records by an ID, never by a substring of a translated name.
internal static class Lexicon
{
    internal static IEnumerable<string[]> Read(string name)
    {
        using var stream = typeof(Lexicon).Assembly.GetManifestResourceStream(name);
        using var reader = new StreamReader(stream ?? throw new InvalidDataException(name));
        while (reader.ReadLine() is { } line)
            if (line.Length > 0) yield return line.Split('\t');
    }

    internal static readonly Dictionary<string, string> Chinese =
        Read("balls.tsv").ToDictionary(r => r[0], r => r[1]);
    internal static readonly Dictionary<string, string> Equipment =
        Read("passives.tsv").ToDictionary(r => r[0], r => r[1]);
    internal static readonly HashSet<string> ExtraGear =
        Read("passive-dlc.tsv").Select(r => r[0]).ToHashSet();
    private static readonly Dictionary<string, string> Aliases = Index();

    static string Fold(string text) =>
        new string((text ?? "").Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    static Dictionary<string, string> Index()
    {
        var map = new Dictionary<string, string>();
        foreach (var (en, zh) in Chinese.Concat(Equipment)) { map[Fold(en)] = en; map[Fold(zh)] = en; }
        foreach (string alias in new[] { "laserh", "laserhorizontal", "horizontallaser", "laserrow" })
            map[alias] = "Laser (Horizontal)";
        foreach (string alias in new[] { "laserv", "laservertical", "verticallaser", "lasercolumn" })
            map[alias] = "Laser (Vertical)";
        return map;
    }

    internal static string Identify(string englishOrLocal, string slug)
    {
        if (Aliases.TryGetValue(Fold(englishOrLocal), out var id)) return id;
        string key = Fold(slug);
        if (Aliases.TryGetValue(key, out id)) return id;
        foreach (var prefix in new[] { "hero", "ball", "heroes", "passive", "passives" })
            if (key.StartsWith(prefix, StringComparison.Ordinal) &&
                Aliases.TryGetValue(key[prefix.Length..], out id)) return id;
        return null;
    }

    public static string Label(string id) => Chinese.GetValueOrDefault(id, Equipment.GetValueOrDefault(id, id))
        .Replace("<", "").Replace(">", "").Replace("\n", " ").Replace("\r", "");
    internal static bool ExpansionBase(string id) => id is "Beast" or "Force" or "Water" or "Wood";
}

internal sealed record Recipe(string Result, string[] Parts, bool Dlc);
internal sealed record Route(string Result, string[] Partners, int Have, int Lowest, bool Dlc)
{
    public bool AllOwned => Have == Partners.Length;
}
internal sealed record Origin(Recipe Formula, bool Alternative, List<Origin> Inputs);
internal sealed record Branch(Route Step, List<Origin> Sources, IReadOnlySet<string> Committed,
    List<Branch> Children);

internal sealed class Book
{
    internal readonly List<Recipe> Recipes = new();
    readonly HashSet<string> seen = new();
    readonly Dictionary<string, List<Recipe>> byPart = new();
    readonly Dictionary<string, List<Recipe>> byResult = new();
    internal bool ReferenceOnly { get; private init; }
    public static readonly Book Reference = Offline(false);
    public static readonly Book GearReference = Offline(true);

    static Book Offline(bool gear)
    {
        var book = new Book { ReferenceOnly = true };
        foreach (var row in Lexicon.Read(gear ? "passive-recipes.tsv" : "recipes.tsv"))
            book.Add(row[0], row[1..], gear ? Lexicon.ExtraGear.Contains(row[0]) : row.Skip(1).Any(Lexicon.ExpansionBase));
        return book;
    }

    internal void Add(string result, string[] parts, bool dlc)
    {
        if (parts.Length < 2 || string.IsNullOrWhiteSpace(result) ||
            parts.Any(string.IsNullOrWhiteSpace) || parts.Contains(result)) return;
        var key = result + "\t" + string.Join("\t", parts.OrderBy(s => s, StringComparer.Ordinal));
        if (!seen.Add(key)) return;
        var recipe = new Recipe(result, parts, dlc);
        Recipes.Add(recipe);
        if (!byResult.TryGetValue(result, out var sources)) byResult[result] = sources = new();
        sources.Add(recipe);
        foreach (string part in parts.Distinct())
        {
            if (!byPart.TryGetValue(part, out var list)) byPart[part] = list = new();
            list.Add(recipe);
        }
    }

    internal List<Route> For(string self, IReadOnlyDictionary<string, int> levels)
    {
        if (!byPart.TryGetValue(self, out var recipes)) return new();
        var result = new List<Route>();
        foreach (var recipe in recipes)
        {
            int slot = Array.IndexOf(recipe.Parts, self);
            var others = recipe.Parts.Where((_, i) => i != slot).ToArray();
            result.Add(new Route(recipe.Result, others, others.Count(p => levels.GetValueOrDefault(p) > 0),
                others.Min(p => levels.GetValueOrDefault(p)), recipe.Dlc));
        }
        return result.OrderByDescending(r => r.AllOwned)
            .ThenByDescending(r => r.Lowest).ThenByDescending(r => r.Have > 0)
            .ThenByDescending(r => byPart.ContainsKey(r.Result))
            .ThenBy(r => r.Dlc).ThenBy(r => r.Partners.Length - r.Have)
            .ThenBy(r => r.Result, StringComparer.Ordinal).ToList();
    }

    // Reverse only the *other* ingredients of this step. Following their outgoing
    // edges as well would bring unrelated evolutions into the selected tree.
    List<Origin> Sources(string[] items, HashSet<string> ancestors)
    {
        var origins = new List<Origin>();
        foreach (var id in items.Distinct())
        {
            if (!byResult.TryGetValue(id, out var recipes) || !ancestors.Add(id)) continue;
            bool alternative = false;
            foreach (var recipe in recipes.OrderBy(r => r.Dlc))
            {
                if (recipe.Parts.Any(ancestors.Contains)) continue;
                origins.Add(new Origin(recipe, alternative, Sources(recipe.Parts, ancestors)));
                alternative = true;
            }
            ancestors.Remove(id);
        }
        return origins;
    }

    internal List<Branch> Tree(string root, IReadOnlyDictionary<string, int> levels)
    {
        // A visited set shared across siblings would suppress alternate routes to
        // the same product. Only suppress a cycle back to an ancestor of this step.
        var path = new HashSet<string>(StringComparer.Ordinal);
        List<Branch> Expand(string current, HashSet<string> used)
        {
            var branches = new List<Branch>();
            if (!byPart.ContainsKey(current)) return branches;
            path.Add(current);
            foreach (var step in For(current, levels))
            {
                if (path.Contains(step.Result)) continue;
                var committed = new HashSet<string>(used, StringComparer.Ordinal) { current };
                committed.UnionWith(step.Partners);
                var sources = Sources(step.Partners, new HashSet<string>(StringComparer.Ordinal) { step.Result });
                branches.Add(new Branch(step, sources, committed, Expand(step.Result, committed)));
            }
            path.Remove(current);
            return branches;
        }
        return Expand(root, new HashSet<string>(StringComparer.Ordinal));
    }
}

internal static class Copy
{
    internal static string Material(string id, IReadOnlyDictionary<string, int> levels)
    {
        int lvl = levels.GetValueOrDefault(id);
        var label = Lexicon.Label(id);
        return lvl > 0 ? $"<color=#95EBAB>{label} Lv{lvl}</color>" : label;
    }
    internal static string Others(Route route, IReadOnlyDictionary<string, int> levels) =>
        string.Join(" + ", route.Partners.Select(p => Material(p, levels)));
    internal static string Product(Route route) =>
        "<color=#FFD387>" + Lexicon.Label(route.Result) + "</color>" +
        (route.Dlc ? " <size=72%><color=#C1B2ED>DLC</color></size>" : "");

    internal static string Continuation(string source, Route step, IReadOnlyDictionary<string, int> levels) =>
        "<color=#C8DBFF>" + Lexicon.Label(source) + "</color> + " +
        Others(step, levels) + " = " + Product(step);

    internal static string SourceLine(Origin origin, IReadOnlySet<string> committed, IReadOnlyDictionary<string, int> levels)
    {
        var recipe = origin.Formula;
        string item = Lexicon.Label(recipe.Result);
        string caption = origin.Alternative ? item + "也可用" : item + "来源";
        string Part(string id) => committed.Contains(id) && levels.GetValueOrDefault(recipe.Result) == 0
            ? "<color=#FFB995>" + Lexicon.Label(id) + "(另需)</color>" : Material(id, levels);
        return "<color=#A8D8E9>" + caption + "</color>  " + string.Join(" + ", recipe.Parts.Select(Part))
            + (recipe.Dlc ? " <size=78%><color=#C1B2ED>DLC</color></size>" : "");
    }
}
