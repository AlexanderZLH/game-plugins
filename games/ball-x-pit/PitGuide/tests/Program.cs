using PitGuide;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

int checks = 0;
void Check(bool ok, string message)
{
    if (!ok) throw new Exception("FAILED " + message);
    checks++;
}
new Plugin().Load();
GlyphChecks.Sheet(Check);
var empty = new Dictionary<string, int>();
var book = Book.Reference;
var catalog = Lexicon.Chinese;
TreeChecks.VerifyIndex(book, catalog.Keys, 239, 72, 121, Check);
TreeChecks.VerifyIndex(Book.GearReference, Lexicon.Equipment.Keys, 80, 6, 8, Check);
TreeChecks.EdgeCases(Check);
Check(catalog.Count == 114, "114 names");
Check(book.Recipes.Count == 118, "118 recipes");
Check(book.Recipes.Select(x => x.Result).Distinct().Count() == 89, "89 products");
Check(book.Recipes.Count(x => !x.Dlc) == 90, "90 base combos");
Check(book.Recipes.Where(x => !x.Dlc).Select(x => x.Result).Distinct().Count() == 69, "69 base results");
Check(book.Recipes.Count(r => r.Parts.Length == 2) == 116, "116 pairs");
Check(book.For("Burn", empty).Count == 14, "Burn 14");
Check(book.For("Water", empty).Count == 12, "Water 12");
Check(book.For("Iron", empty).Count(r => r.Result == "Assassin") == 2, "two Assassin routes");
Check(book.Recipes.Count(r => r.Result == "Overgrowth") == 2, "separate Overgrowth routes");
Check(book.For("Burn", empty).Single(x => x.Result == "Elemental").Partners.Length == 3, "4-ball");
Check(book.For("Mosquito King", empty).Single(x => x.Result == "Nosferatu").Partners.Length == 2, "3-ball");
Check(book.For("Holy Laser", empty).Any(x => x.Result == "X Ray"), "evolved ingredient");
Check(book.For("Nosferatu", empty).Count == 0, "terminal");
Check(Lexicon.Identify("Burnt", "") is null, "no substring");
Check(Lexicon.Identify("", "hero_laser_v") == "Laser (Vertical)", "alias");
var hero = catalog.Keys.Select((n, i) => new HeroInfo { Name = n, Slug = "hero_" + n, Type = (HeroType)i })
    .ToDictionary(h => h.Name);
foreach (var (en, zh) in catalog)
{
    Check(Lexicon.Identify(en, null) == en && Lexicon.Identify(zh, null) == en, "EN/ZH " + en);
    var h = hero[en];
    h.MergeComponents = book.Recipes.Where(r => r.Result == en)
        .Select(r => r.Parts.Select(p => (UpgradeInfo)hero[p]).ToArray()).ToArray();
}
foreach (var r in book.Recipes)
{
    foreach (var part in r.Parts)
    {
        var partners = r.Parts.Where(p => p != part).OrderBy(x => x).ToArray();
        var route = book.For(part, empty).Single(e => e.Result == r.Result && e.Partners.OrderBy(x => x).SequenceEqual(partners));
        Check(!route.AllOwned && route.Have == 0 && route.Dlc == r.Dlc, part);
        var inv = partners.ToDictionary(x => x, x => 2);
        Check(book.For(part, inv).First().AllOwned, "owned first");
        Check(route.Partners.Length + 1 == r.Parts.Length, "all partners included");
    }
}
var mixed = new Dictionary<string, int> { { "Earthquake", 1 }, { "Iron", 2 }, { "Burn", 1 } };
Check(book.For("Burn", mixed)[0].Result == "Bomb", "first is the acquired partner");
Check(book.For("Burn", mixed).Single(r => r.Result == "Elemental").Have == 1, "partial ownership");
Check(new Live().Table.ReferenceOnly, "offline when DB unavailable");
InfoDB.I = new() { Heroes = hero.Values.ToArray() };
var iron = hero["Iron"].Type;
var burn = hero["Burn"].Type;
UpgradeMgr.I.Balls[iron] = new HeroInst { Type = iron, Lvl = 1 };
var live = new Live();
Check(!live.Table.ReferenceOnly && live.Table.Recipes.Count == 118, "Live reads all combos");
Check(live.Levels["Iron"] == 2 && !live.Levels.ContainsKey("Burn"), "levels one-based");
Check(live.Table.For("Burn", live.Levels)[0].Result == "Bomb", "live ownership");
UpgradeMgr.I.Balls[iron].CombinedHeroes.Add(burn);
var fused = new Live();
Check(fused.Levels.Count == 0 && fused.Fused.Contains("Burn"), "combined hero");
UpgradeMgr.I.Balls[iron].CombinedHeroes.Clear();
hero["Bomb"].MergeComponents = [[hero["Burn"], hero["Iron"]], [hero["Iron"], hero["Burn"]], [hero["Burn"], null, hero["Ghost"]]];
Check(new Live().Table.Recipes.Count == 118, "duplicates and broken sets");
hero["Bomb"].MergeComponents = [[hero["Burn"], hero["Ghost"]]];
Check(new Live().Table.For("Burn", empty).Single(r => r.Result == "Bomb").Partners.Single() == "Ghost", "live beats table");
hero["Bomb"].MergeComponents = [[hero["Burn"], hero["Iron"]]];
var ui = LevelUpUI.I = new GameObject("Level").AddComponent<LevelUpUI>();
ui.gameObject.AddComponent<RectTransform>();
ui.LocDetailsDesc = new GameObject("desc").AddComponent<TextMeshProUGUI>();
var scroll = ui.ScrlDetails;
var content = scroll.content = new GameObject("content").AddComponent<RectTransform>();
content.gameObject.AddComponent<VerticalLayoutGroup>();
content.sizeDelta = new(280, 100);
scroll.viewport = new GameObject("viewport").AddComponent<RectTransform>();
scroll.viewport.sizeDelta = new(280, 275);
string Labels(RectTransform rt) => string.Join("|", rt.Children.Where(x => x.gameObject.activeSelf)
    .SelectMany(x => x.GetComponentsInChildren<LabelTrace>(true)).Select(t => t.text).Where(s => !string.IsNullOrEmpty(s)));
string Text() => Labels(content);
var b1 = new LevelUpBtn { ChoiceIdx = 0, TgtInfo = hero["Burn"] };
var b2 = new LevelUpBtn { ChoiceIdx = 1, TgtInfo = hero["Iron"] };
var passive = new LevelUpBtn { ChoiceIdx = 2, TgtInfo = new UpgradeInfo() };
Pick.Offer(b1, 0); Pick.Offer(b2, 1); Pick.Offer(passive, 2); Pick.Tick();
Check(Text().StartsWith("燃烧") && Text().Contains("<color=#95EBAB>黑铁</color>") && Text().Contains("炸弹") && Text().Contains("元素"), "first render");
Check(Text().Contains("核弹") && Text().Contains("时间炸弹") && Text().Contains("天劫"), "nested on first highlight");
Check(Text().Contains("风暴来源") && Text().Contains("闪电 + 疾风") && Text().Contains("闪电 + 流水") &&
    Text().Contains("疾风(另需)"), "tree includes Storm without further selection");
GlyphChecks.Validate(content, Check);
GlyphChecks.Capture("burn", content);
InputMgr.I.Axis = -1; Pick.Tick(); Check(scroll.vertical && scroll.verticalNormalizedPosition < 1, "right stick scroll");
InputMgr.I.Axis = 0; Pick.Highlight(b2); Pick.Tick();
Check(Text().StartsWith("黑铁") && scroll.verticalNormalizedPosition == 1, "selection + reset");
Pick.Highlight(passive); Pick.Tick(); Check(Text() == "" && !scroll.vertical, "passive removes old text and resets scroll");
b1.TgtInfo = hero["Water"]; Pick.Offer(b1, 0); Pick.Tick();
Check(Text().StartsWith("流水") && Text().Contains("DLC") && !Text().Contains("炸弹"), "reroll");
ui.CurPage = LevelUpPage.Other; Pick.Tick(); Check(Text() == "", "hidden on another page");
ui.CurPage = LevelUpPage.kPickUpgrade; Pick.Tick(); Check(Text().StartsWith("流水"), "return to screen");
foreach (float width in new[] { 230, 280, 355 })
{
    content.sizeDelta = new(width, 100);
    foreach (var (en, h) in hero)
    {
        Pick.Highlight(new LevelUpBtn { TgtInfo = h, ChoiceIdx = 1 }); Pick.Tick();
        var s = Text();
        TreeChecks.VerifyPanel(content, book, en, Check);
        Check(s.StartsWith(catalog[en]), "selected " + en);
        Check(!s.Contains("融合") && !s.Contains("×") && s.Count(c => c == '=') >= book.For(en, empty).Count, "evolutions only");
        var labels = content.GetComponentsInChildren<LabelTrace>(true);
        Check(labels.Count(t => t.text == "=") == book.For(en, empty).Count, "exact number of evolution rows");
        if (book.For(en, empty).Count == 0) Check(s.Contains("无后续进化"), "no recipe");
        foreach (var row in book.For(en, empty))
        {
            Check(s.Contains(catalog[row.Result]) && row.Partners.All(p => s.Contains(catalog[p])), "route display " + en);
        }
        Check(content.childCount == 1, "no panel leak");
    }
}
scroll.viewport.sizeDelta = new(280, 120);
Pick.Highlight(b1); Pick.Tick();
Check(scroll.verticalNormalizedPosition < 1 && scroll.verticalNormalizedPosition > 0, "auto-reveal first entries");
Pick.Clear(); Check(Text() == "" && !scroll.vertical, "close screen");
var wrap = new GameObject("wrapper").AddComponent<RectTransform>();
wrap.sizeDelta = new(265, 100);
wrap.gameObject.AddComponent<TextMeshProUGUI>();
var equipment = wrap.gameObject.AddComponent<EquipmentInfoPanel>();
equipment.Wrapper = wrap;
Details.Show(equipment, UpgradeMgr.I.Balls[iron]); Details.Tick();
Check(Labels(wrap) == "", "leave fixed result panel alone");
wrap.gameObject.AddComponent<VerticalLayoutGroup>();
Details.Show(equipment, UpgradeMgr.I.Balls[iron]); Details.Tick();
Check(Labels(wrap).StartsWith("黑铁") && Labels(wrap).Contains("刺客"), "equipment popup");
Check(Labels(wrap).Contains("核弹") && Labels(wrap).Contains("时间炸弹"), "compact ball routes");
Check(Labels(wrap).Contains("霰弹枪来源") && Labels(wrap).Contains("刺客来源"), "multiple compact partners");
Details.Show(equipment, null); Details.Tick(); Check(Labels(wrap) == "", "passive equipment");
var eq = Book.GearReference;
Check(eq.Recipes.Count == 39 && eq.Recipes.Count(r => !r.Dlc) == 17, "17+22 equipment routes");
Check(eq.Recipes.Count(r => r.Parts.Length == 2) == 38 && eq.Recipes.Count(r => r.Parts.Length == 4) == 1, "equipment arities");
Check(Lexicon.Equipment.Count == 116 && Lexicon.ExtraGear.Count == 45, "gear metadata");
Check(eq.For("Wagon Wheel", empty).Count == 2, "both wheels");
Check(eq.For("Lucky Coin", empty).Count == 0, "no evolution for lucky coin");
Check(eq.For("Diamond Hilted Dagger", empty).Single(r => r.Result == "Deadeye's Cross").Partners.Length == 3, "all daggers");
Check(eq.For("Deadeye's Cross", empty).Single().Result == "Deadeye's Impaler", "gear chain");
Check(new Live(true).Table.ReferenceOnly, "fallback for missing passive table only");
var items = Lexicon.Equipment.Keys.Select((n, i) => new PassiveInfo { Name = n, Slug = "Passive_" + n, Type = (PassiveType)i })
    .ToDictionary(h => h.Name);
foreach (var (en, zh) in Lexicon.Equipment)
{
    Check(Lexicon.Identify(en, null) == en && Lexicon.Identify(zh, null) == en, "EN/ZH " + en);
    items[en].MergeComponents = eq.Recipes.Where(r => r.Result == en)
        .Select(r => r.Parts.Select(p => (UpgradeInfo)items[p]).ToArray()).ToArray();
}
InfoDB.I.Passives = items.Values.ToArray();
var rubber = items["Rubber Headband"].Type;
UpgradeMgr.I.Gear[rubber] = new PassiveInst { Type = rubber, Lvl = 2 };
var inventory = new Live(true);
Check(!inventory.Table.ReferenceOnly && inventory.Table.Recipes.Count == 39, "game gear index");
Check(inventory.Levels.Count == 1 && inventory.Levels["Rubber Headband"] == 3, "equipment levels");
Check(!inventory.Levels.ContainsKey("Iron") && !live.Levels.ContainsKey("Rubber Headband"), "inventory isolation");
Check(inventory.Table.For("Wagon Wheel", inventory.Levels).First().AllOwned, "wheel + headband");
var wagon = new LevelUpBtn { ChoiceIdx = 0, TgtInfo = items["Wagon Wheel"] };
Pick.Offer(wagon, 0); Pick.Tick();
Check(Text().StartsWith("车轮") && Text().Contains("<color=#95EBAB>弹力头带</color>") && Text().Contains("热情之轮") &&
    Text().Contains("杂耍圆环") && Text().Contains("DLC") && !Text().Contains("炸弹"), "passive selection");
Pick.Highlight(b2); Pick.Tick();
Check(Text().StartsWith("黑铁") && !Text().Contains("弹力头带"), "back to ball");
foreach (float width in new[] { 230, 280, 355 })
{
    content.sizeDelta = new(width, 100);
    foreach (var (en, item) in items)
    {
        Pick.Highlight(new LevelUpBtn { ChoiceIdx = 2, TgtInfo = item }); Pick.Tick();
        var s = Text();
        TreeChecks.VerifyPanel(content, eq, en, Check);
        var expected = eq.For(en, empty);
        Check(s.StartsWith(Lexicon.Equipment[en]), "gear " + en);
        Check(!s.Contains("融合") && !s.Contains("×"), "evolutions only");
        var labels = content.GetComponentsInChildren<LabelTrace>(true);
        Check(labels.Count(t => t.text == "=") == expected.Count, "expected gear rows");
        if (expected.Count == 0) Check(s.Contains("无后续进化"), "no gear recipe");
        foreach (var row in expected)
        {
            Check(s.Contains(Lexicon.Label(row.Result)) && row.Partners.All(p => s.Contains(Lexicon.Label(p))), "gear partner display " + en);
        }
        Check(content.childCount == 1, "no gear panel leak");
    }
}
Pick.Clear();
Details.Show(equipment, null, UpgradeMgr.I.Gear[rubber]); Details.Tick();
Check(Labels(wrap).StartsWith("弹力头带") && Labels(wrap).Contains("热情之轮"), "equipped passive popup");
wrap.sizeDelta = new(230, 100);
Details.Tick();
Check(Labels(wrap).StartsWith("弹力头带") && wrap.childCount == 1, "equipment reflow");
Details.Show(equipment, null); Details.Tick();
Check(Labels(wrap) == "", "clear gear after other cards");
var dagger = items["Diamond Hilted Dagger"];
Details.Show(equipment, null, new PassiveInst { Type = dagger.Type }); Details.Tick();
Check(Labels(wrap).Contains("靶眼十字架") && Labels(wrap).Contains("优雅刺枪") &&
    Labels(wrap).Contains("靶眼刺针") && Labels(wrap).Contains("突刺之矛 + 靶眼护符"), "compact equipment branches");
Details.Show(equipment, null); Details.Tick();
RowChecks.Run(Check);
LanguageChecks.Run(Check);
IconChecks.Run(Check);
InfoDB.I = null;
Pick.Offer(wagon, 0); Pick.Tick();
Check(Text().Contains("离线参考表") && Text().Contains("杂耍圆环"), "backup equipment display");
Pick.Highlight(b2); Pick.Tick();
Check(Text().Contains("离线参考表") && Text().Contains("炸弹"), "backup ball display");
Check(Text().Contains("核弹") && Text().Contains("狙击手"), "offline ball branches");
Pick.Highlight(new LevelUpBtn { ChoiceIdx = 2, TgtInfo = dagger }); Pick.Tick();
Check(Text().Contains("离线参考表") && Text().Contains("优雅刺枪") && Text().Contains("靶眼刺针"), "offline equipment branches");
Check(Text().Contains("优雅刺枪来源") && Text().Contains("突刺之矛 + 靶眼护符"), "backup sources");
Pick.Highlight(new LevelUpBtn { ChoiceIdx = 1, TgtInfo = items["Gracious Impaler"] }); Pick.Tick();
Check(Text().Contains("靶眼十字架来源") && Text().Contains("钻石匕首 + 蓝宝石匕首 + 红宝石匕首 + 绿宝石匕首"), "four component reverse lookup");
GlyphChecks.Validate(content, Check);
GlyphChecks.Capture("equipment", content);
Pick.Clear();
NativeChecks.Run(Check);
GlyphChecks.Stress(Check);
Console.WriteLine("PASS " + checks + " checks (managed test doubles, no native game).");
