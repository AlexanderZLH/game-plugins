namespace PitGuide;

// Cache only during the current choice screen. Never read a save or edit InfoDB.
internal sealed class Live
{
    public Book Table { get; private set; }
    public bool Gear { get; }
    public readonly Dictionary<PassiveType, string> PassiveKeys = new();
    public readonly Dictionary<string, int> Levels = new();
    public readonly Dictionary<string, UpgradeInfo> Icons = new();
    public readonly Dictionary<HeroType, string> Keys = new();
    public readonly HashSet<string> Fused = new();
    readonly Dictionary<string, string> bySlug = new();
    static readonly int[] loggedSize = new int[2];
    static bool reportedIncomplete;
    static bool reportedOffline;

    public string Id(UpgradeInfo info)
    {
        string slug = info.Slug ?? "";
        if (slug.Length > 0 && bySlug.TryGetValue(slug, out var key)) return key;
        var name = info.Name;
        return Lexicon.Identify(name, slug) ?? (string.IsNullOrWhiteSpace(name) ? slug : name);
    }

    string Register(UpgradeInfo info)
    {
        var id = Id(info);
        if (string.IsNullOrWhiteSpace(id)) return null;
        if (!string.IsNullOrEmpty(info.Slug)) bySlug[info.Slug] = id;
        Icons[id] = info;
        return id;
    }

    public Live(bool gear = false)
    {
        Gear = gear;
        Table = gear ? Book.GearReference : Book.Reference;
        try
        {
            var db = InfoDB.I;
            if (db == null) return;
            if (gear)
            {
                if (db.Passives == null) return;
                foreach (var p in db.Passives)
                    if (p != null && Register(p) is string id) PassiveKeys[p.Type] = id;
            }
            else
            {
                if (db.Heroes == null) return;
                foreach (var h in db.Heroes)
                    if (h != null && Register(h) is string id) Keys[h.Type] = id;
            }
            try { ReadRecipes(); }
            catch (Exception e) { Plugin.Warn("Recipe lookup failed", e); }
            try { ReadEquipment(); }
            catch (Exception e) { Levels.Clear(); Plugin.Warn("Levels unavailable", e); }
        }
        catch (Exception e) { Plugin.Warn("InfoDB unavailable", e); }
        finally
        {
            if (Table.ReferenceOnly && !reportedOffline)
            {
                reportedOffline = true;
                Plugin.LogSink.LogWarning("Using built-in recipe reference (includes DLC).");
            }
        }
    }

    // A selection callback can precede the item database. In that case an
    // icon-only panel cannot draw its recipes until the item objects exist.
    int waitFrames;
    internal bool DatabaseReady()
    {
        if ((Gear ? PassiveKeys.Count : Keys.Count) != 0 || ++waitFrames < 15) return false;
        waitFrames = 0;
        try
        {
            var db = InfoDB.I;
            return db != null && (Gear ? db.Passives?.Any() == true : db.Heroes?.Any() == true);
        }
        catch (Exception e) { Plugin.Warn("Item database not yet readable", e); return false; }
    }

    void ReadRecipes()
    {
        var live = new Book();
        bool incomplete = false;
        foreach (var (output, hero) in Icons)
        {
            var sets = hero.MergeComponents;
            if (sets == null) continue;
            foreach (var set in sets)
            {
                if (set == null || set.Length < 2) { incomplete = true; continue; }
                bool dlc = Gear && Lexicon.ExtraGear.Contains(output);
                var parts = new List<string>();
                foreach (var part in set)
                {
                    if (part == null) break;
                    var id = Id(part);
                    if (!Icons.ContainsKey(id)) break;
                    parts.Add(id);
                    dlc |= Gear ? Lexicon.ExtraGear.Contains(id) : Lexicon.ExpansionBase(id);
                }
                // A broken reference must never turn a multi-item recipe into a pair.
                if (parts.Count == set.Length && !parts.Contains(output)) live.Add(output, parts.ToArray(), dlc);
                else incomplete = true;
            }
        }
        if (live.Recipes.Count == 0) return;
        Table = live;
        if (incomplete && !reportedIncomplete)
        {
            reportedIncomplete = true;
            Plugin.LogSink.LogWarning("Ignored malformed game recipes. See the offline guide for comparison.");
        }
        int slot = Gear ? 1 : 0;
        if (loggedSize[slot] != live.Recipes.Count)
        {
            loggedSize[slot] = live.Recipes.Count;
            Plugin.LogSink.LogInfo((Gear ? "Equipment" : "Ball") + " recipe index ready. Combinations = " + loggedSize[slot] +
                ", results = " + live.Recipes.Select(r => r.Result).Distinct().Count());
        }
    }

    void ReadEquipment()
    {
        var mgr = UpgradeMgr.I;
        if (mgr == null) return;
        if (Gear)
        {
            foreach (var (type, key) in PassiveKeys)
            {
                var item = mgr.GetPassive(type);
                if (item != null) Levels[key] = item.Lvl + 1;
            }
            return;
        }
        foreach (var (type, key) in Keys)
        {
            var inst = mgr.GetHero(type);
            if (inst == null) continue;
            var combined = inst.CombinedHeroes;
            bool fused = false;
            if (combined != null)
                for (int i = 0; i < combined.Count; i++)
                {
                    if (combined[i] == type) continue;
                    if (Keys.TryGetValue(combined[i], out var other)) Fused.Add(other);
                    fused = true;
                }
            if (fused) Fused.Add(key);
            else Levels[key] = inst.Lvl + 1;
        }
        foreach (var key in Fused) Levels.Remove(key);
    }
}
