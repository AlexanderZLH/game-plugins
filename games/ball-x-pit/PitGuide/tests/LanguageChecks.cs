using I2.Loc;
using PitGuide;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace I2.Loc
{
    public static class LocalizationManager
    {
        public static string CurrentLanguage { get; set; } = "Chinese";
        public static string CurrentLanguageCode { get; set; } = "zh-CN";
    }

    public class Localize : Component { }
}

internal static class LanguageChecks
{
    static void Language(string name, string code)
    {
        LocalizationManager.CurrentLanguage = name;
        LocalizationManager.CurrentLanguageCode = code;
    }

    static RectTransform View(string name, Transform parent = null)
    {
        var view = new GameObject(name).AddComponent<RectTransform>();
        view.sizeDelta = new(280, 240);
        if (parent != null) view.SetParent(parent, false);
        return view;
    }

    static TextMeshProUGUI Body(Transform host, string text, bool native = true)
    {
        var label = View("Game description", host).gameObject.AddComponent<TextMeshProUGUI>();
        if (native) label.font.Can = _ => true;
        label.fontSharedMaterial = label.font.material;
        label.text = text;
        label.textInfo = label.Mesh(text);
        return label;
    }

    static void Detection(Action<bool, string> check)
    {
        foreach (string name in new[] { "English", "en", "en-US", " en_GB " })
            check(GameLanguage.Parse(name) == true, "English language " + name);
        foreach (string name in new[] { "Chinese", "中文", "简体中文", "繁體中文", "zh-CN", "zh-Hant", "SChinese", "TChinese" })
            check(GameLanguage.Parse(name) == false, "Chinese language " + name);
        foreach (string unknown in new[] { null, "", "  ", "???", "Auto" })
            check(GameLanguage.Parse(unknown) == null, "unrecognised language " + unknown);

        var scope = View("Game UI");
        var source = Body(scope, "球体详情");
        Language("English", "zh-CN");
        check(GameLanguage.IconsOnly(source, scope), "language name precedes stale code and text");
        Language("Chinese", "en");
        check(!GameLanguage.IconsOnly(source, scope), "Chinese name precedes stale code");
        Language("", "en-US");
        check(GameLanguage.IconsOnly(source, scope), "language code precedes stale text");
        source.text = "Choose an upgrade";
        Language(null, "zh-CN");
        check(!GameLanguage.IconsOnly(source, scope), "Chinese code precedes stale English text");
        Language(null, null);
        void FromText(string text, bool icons, bool scan = false)
        {
            source.text = text;
            source.textInfo = source.Mesh(text);
            check(GameLanguage.IconsOnly(scan ? null : source, scope) == icons, "game text " + text);
        }
        FromText("Deals extra damage to burning enemies.", true);
        var own = Body(scope, "燃烧进化树");
        own.gameObject.name = "PitGuide.Label";
        Body(scope, "中文说明").gameObject.SetActive(false);
        FromText("<color=#FFFFFF>Lv3</color> DLC", true);
        FromText("详情", false, true);
        FromText("<size=75%>Lv2</size> HP 200 XP 50", false);
        FromText("localization_key", false);
        FromText("Burn", true);
        FromText("燃烧", false);
        FromText("ボールの攻撃力が上がる", true);
        FromText("装备效果", false);
        FromText("공격력이 증가합니다", true, true);
        FromText("燃烧伤害", false);
    }

    // The doubles only model activeSelf. Walk active ancestors too so that
    // cached glyphs in a hidden layer don't count as visible UI.
    static IEnumerable<Transform> Visible(Transform node)
    {
        if (!node.gameObject.activeSelf) yield break;
        yield return node;
        foreach (var child in node.Children)
            foreach (var item in Visible(child)) yield return item;
    }

    static Transform[] PanelNodes(Transform host) =>
        Visible(host.Children.Single(c => c.gameObject.Name == "PitGuide" && c.gameObject.activeSelf)).ToArray();

    static void CheckIcons(Transform host, Action<bool, string> check, params string[] required)
    {
        var nodes = PanelNodes(host);
        check(nodes.All(t => t.gameObject.Name != "Lettering" && t.GetComponent<LabelTrace>() == null &&
            t.GetComponent<TextMeshProUGUI>() == null),
            "no stale TMP or bitmap text in English " + required[0]);
        var ids = nodes.Where(t => t.gameObject.Name == "Ingredient").Select(t => t.GetComponent<Image>()?.IconId).ToHashSet();
        check(ids.All(id => !string.IsNullOrWhiteSpace(id)) && required.All(ids.Contains),
            "English selection, partner and product icons " + required[0]);
    }

    internal static void Run(Action<bool, string> check)
    {
        var previous = LevelUpUI.I;
        var level = View("Level");
        var ui = level.gameObject.AddComponent<LevelUpUI>();
        var desc = Body(level, "球体详情");
        ui.LocDetailsDesc = desc.gameObject.AddComponent<Localize>();
        var content = ui.ScrlDetails.content = View("Scroll content", level);
        content.gameObject.AddComponent<VerticalLayoutGroup>();
        ui.ScrlDetails.viewport = View("Viewport", level);
        var wrap = View("Gear");
        wrap.gameObject.AddComponent<VerticalLayoutGroup>();
        var owner = wrap.gameObject.AddComponent<EquipmentInfoPanel>();
        owner.Wrapper = wrap;
        var gear = Body(wrap, "装备详情", false);
        var ballFont = desc.font;
        var gearFont = gear.font;
        var ballMaterial = desc.fontSharedMaterial;
        var gearMaterial = gear.fontSharedMaterial;
        void Originals() => check(desc.text == "球体详情" && gear.text == "装备详情" &&
            desc.font == ballFont && gear.font == gearFont && desc.fontSharedMaterial == ballMaterial &&
            gear.fontSharedMaterial == gearMaterial && desc.gameObject.activeSelf && gear.gameObject.activeSelf,
            "both original game descriptions are untouched");
        void Chinese()
        {
            var choice = PanelNodes(content);
            check(choice.Any(t => t.GetComponent<TextMeshProUGUI>()?.text?.Contains("燃烧") == true),
                "Chinese choice uses native text");
            var compact = PanelNodes(wrap);
            check(compact.Any(t => t.gameObject.Name == "Lettering") &&
                compact.Any(t => t.GetComponent<LabelTrace>()?.text?.Contains("热情之轮") == true),
                "Chinese equipment uses embedded text");
            check(!choice.Concat(compact).Any(t => t.gameObject.Name is "PlusV" or "EqualsTop"),
                "Chinese panels have no stale icon operators");
            Originals();
        }
        void Tick(int count)
        {
            for (int i = 0; i < count; ++i) { Pick.Tick(); Details.Tick(); }
        }
        try
        {
            Detection(check);
            Language("Chinese", "zh-CN");
            LevelUpUI.I = ui;
            var burn = InfoDB.I.Heroes.Single(h => h.Name == "Burn");
            var wheel = InfoDB.I.Passives.Single(p => p.Name == "Wagon Wheel");
            Pick.Offer(new LevelUpBtn { TgtInfo = burn, ChoiceIdx = 0 }, 0);
            Details.Show(owner, null, new PassiveInst { Type = wheel.Type });
            // Let the initial delayed font probes finish. Only the language
            // changes from here on, with both panels still showing the same item.
            Tick(181);
            Chinese();
            Language("English", "en");
            Tick(30);
            CheckIcons(content, check, "Burn", "Time", "Inferno");
            CheckIcons(wrap, check, "Wagon Wheel", "Rubber Headband", "Ardent Tire");
            Originals();
            Language("Chinese", "zh-CN");
            Tick(30);
            Chinese();
            var db = InfoDB.I;
            try
            {
                Language("English", "en");
                InfoDB.I = null;
                Pick.Offer(new LevelUpBtn { TgtInfo = burn, ChoiceIdx = 0 }, 0);
                Details.Show(owner, null, new PassiveInst { Type = wheel.Type });
                Tick(4);
            }
            finally { InfoDB.I = db; }
            Tick(16);
            CheckIcons(content, check, "Burn", "Time", "Inferno");
            CheckIcons(wrap, check, "Wagon Wheel", "Rubber Headband", "Ardent Tire");
        }
        finally
        {
            Language("Chinese", "zh-CN");
            Pick.Clear();
            LevelUpUI.I = previous;
            Details.Show(owner, null);
            Details.Tick();
        }
    }
}
