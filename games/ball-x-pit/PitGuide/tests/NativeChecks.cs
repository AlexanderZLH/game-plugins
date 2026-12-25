using PitGuide;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Text.RegularExpressions;

internal static class NativeChecks
{
    static TextMeshProUGUI[] Visible(RectTransform host) => host.GetComponentsInChildren<TextMeshProUGUI>(true)
        .Where(t => t.gameObject.Name == "PitGuide.Label" && t.gameObject.activeSelf).ToArray();
    static LabelTrace[] Traces(RectTransform host) => host.GetComponentsInChildren<LabelTrace>(true);
    static bool Ink(RectTransform host) => host.Children.Single(t => t.gameObject.Name == "PitGuide")
        .Children.Any(t => t.gameObject.Name == "Lettering" && t.gameObject.activeSelf);
    static TMP_FontAsset Face(string name, Func<char, bool> can = null) => new() { name = name, Can = can ?? (c => true) };
    static string Plain(string s) => Regex.Replace(s, "<[^<>]*>", "");
    static RectTransform Root(string name, float w = 290)
    {
        var r = new GameObject(name).AddComponent<RectTransform>();
        r.sizeDelta = new(w, 200);
        return r;
    }
    static TextMeshProUGUI Body(RectTransform view, TMP_FontAsset font, string value)
    {
        var rect = Root("game body");
        rect.SetParent(view, false);
        var t = rect.gameObject.AddComponent<TextMeshProUGUI>();
        t.font = font;
        t.fontSharedMaterial = font.material;
        t.text = value;
        t.textInfo = t.Mesh(value);
        return t;
    }
    internal static void Run(Action<bool, string> check)
    {
        var host = Root("panel");
        var native = Face("localized");
        var latin = Face("pixel", c => c < 128);
        var scope = Root("canvas");
        var src = Body(scope, latin, "详情");
        var panel = new Panel(host, src, scope);
        var live = new Live();
        var gear = new Live(true);
        panel.Build(live, "Inferno", false);
        GlyphChecks.Validate(host, check);
        check(Visible(host).Length == 0 && Ink(host), "Latin-only template blocked");
        var label = Body(scope, native, "球体进化");
        var mat = label.fontSharedMaterial = new();
        check(!panel.FontRefreshDue() && panel.FontRefreshDue(), "delayed game localisation retry");
        panel.Build(live, "Inferno", false);
        check(!Ink(host) && Traces(host).Length == 0 && Visible(host).Any(t => t.text.Contains("风暴来源")), "native replaces sheet");
        check(Visible(host).All(t => t.font == native && t.fontSharedMaterial == mat), "native font and same-label material");
        check(src.text == "详情" && src.font == latin && label.text == "球体进化" && label.fontSharedMaterial == mat, "game controls never changed");
        var before = TextMeshProUGUI.Probes;
        panel.Build(live, "Inferno", false);
        check(TextMeshProUGUI.Probes == before, "reuse verified native characters");
        foreach (float width in new[] { 230, 280, 355 })
        {
            host.sizeDelta = new(width, 200);
            foreach (var compact in new[] { false, true })
                foreach (var table in new[] { live, gear })
                {
                    foreach (var key in (table.Gear ? Lexicon.Equipment : Lexicon.Chinese).Keys)
                    {
                        panel.Build(table, key, compact);
                        var labels = Visible(host);
                        check(!Ink(host) && Traces(host).Length == 0, "no sheet for complete native font " + key);
                        check(labels.Length > 0 && labels[0].text.StartsWith(Lexicon.Label(key)) &&
                            labels.All(t => t.font == native && t.fontSharedMaterial == mat && !t.raycastTarget &&
                                Plain(t.text).All(native.Can)), "all native labels " + key);
                        var root = (RectTransform)host.Children.Single();
                        check(labels.All(t =>
                        {
                            var r = (RectTransform)t.transform;
                            return r.anchoredPosition.x >= 0 && r.anchoredPosition.x + r.rect.width <= root.rect.width + .01f &&
                                -r.anchoredPosition.y + r.rect.height <= root.rect.height + .01f;
                        }), "native layout " + key);
                    }
                }
        }
        panel.Remove();
        // Inline font tags may change only the per-character TMP font.
        var inline = Face("native glyph");
        src.textInfo = label.Mesh("详情");
        src.textInfo.characterInfo[0].fontAsset = inline;
        panel = new Panel(host, src);
        panel.Build(gear, "Gracious Impaler", true);
        check(Visible(host).All(t => t.font == inline && t.fontSharedMaterial == inline.material) &&
            Visible(host).Any(t => t.text.Contains("靶眼十字架来源")) && !Ink(host), "actual Chinese font, not Latin material");
        panel.Remove();
        // Some wrappers report the requested input character despite replacement.
        foreach (var replacement in new[] { '?', '□', ' ', (char)3 })
        {
            var partial = Face("incomplete", c => c != '源');
            partial.KeepInput = true; partial.Reports = c => true; partial.Replacement = replacement;
            var source = Body(Root("source"), partial, "详情");
            panel = new Panel(host, source);
            panel.Build(live, "Inferno", false);
            check(Visible(host).Any(t => t.text.Contains("天劫")) && Visible(host).All(t => !t.text.Contains('源')), "source only clipped");
            check(Ink(host) && Traces(host).Length == 1 && Traces(host)[0].text.Contains("风暴来源"), "isolated fallback");
            var lettering = host.Children[0].Children.Single(t => t.gameObject.Name == "Lettering");
            var rendered = new string(lettering.Children.Where(c => c.gameObject.activeSelf).Select(c => GlyphChecks.Decode(c.GetComponent<Graphic>())).ToArray());
            check(rendered == "风暴来源闪电+疾风", "mixed native + sprite coverage");
            source.font = native;
            source.fontSharedMaterial = mat;
            check(panel.FontRefreshDue(), "detect changed source font");
            panel.Bind(source, null);
            panel.Build(live, "Inferno", false);
            check(!Ink(host) && Visible(host).Any(t => t.text.Contains("风暴来源") && t.font == native), "remove stale mixed sprites");
            panel.Remove();
        }
        var fallback = Face("latin-with-fallback", c => c < 128);
        fallback.Fallback = native;
        var donor = Body(Root("fallback"), fallback, "Lv3");
        panel = new Panel(host, donor);
        panel.Build(live, "Burn", false);
        check(Visible(host).All(t => t.font == fallback) && Visible(host).Length > 10 && !Ink(host), "honour working game fallback chain");
        panel.Remove();
        var noMesh = Face("stripped");
        noMesh.StripMesh = true;
        panel = new Panel(host, Body(Root("fallback"), noMesh, "装备"));
        panel.Build(gear, "Gracious Impaler", true);
        check(!Ink(host) && Visible(host).Length > 0, "direct membership when mesh API stripped");
        panel.Remove();
        var invisible = Face("zero area");
        invisible.HideGlyph = true;
        panel = new Panel(host, Body(Root("fallback"), invisible, "详情"));
        panel.Build(live, "Burn", false);
        GlyphChecks.Validate(host, check);
        panel.Remove();
        var same = Face("alias to one glyph");
        same.SameGlyph = true;
        panel = new Panel(host, Body(Root("fallback"), same, "详情"));
        panel.Build(live, "Burn", false);
        GlyphChecks.Validate(host, check);
        panel.Remove();
        var canvas = Root("outer");
        var tooltip = Root("inner");
        tooltip.SetParent(canvas, false);
        Body(canvas, native, "高亮文字");
        panel = new Panel(host, src, tooltip);
        src.textInfo = src.Mesh("详情");
        panel.Build(live, "Inferno", false);
        check(!Ink(host) && Visible(host).Any(t => t.font == native), "other branch of same canvas");
        panel.Remove();
        Resources.Assets = [native];
        panel = new Panel(host, null);
        panel.Build(live, "Burn", false);
        check(Visible(host).Length > 10 && !Ink(host), "other canvas loaded font");
        Resources.Assets = [];
        panel.Remove();

        // Re-focus the same item, no width or item ID changes.
        var ui = LevelUpUI.I;
        var content = ui.ScrlDetails.content;
        var desc = ui.LocDetailsDesc.GetComponent<TextMeshProUGUI>();
        desc.font = latin; desc.text = "abc";
        var item = new LevelUpBtn { ChoiceIdx = 0, TgtInfo = new HeroInfo { Name = "Inferno", Slug = "hero_inferno" } };
        Pick.Offer(item, 0); Pick.Tick();
        check(Ink(content), "initial Latin fallback");
        desc.font = native; desc.fontSharedMaterial = mat;
        Pick.Tick();
        check(!Ink(content) && Visible(content).Any(t => t.text.Contains("风暴来源")), "same item native upgrade");
        desc.font = latin;
        Pick.Tick();
        check(Ink(content) && Visible(content).Length == 0, "late font loss");
        var neighbor = Body((RectTransform)ui.transform, native, "这是游戏说明");
        Pick.Tick(); Pick.Tick();
        check(!Ink(content) && Visible(content).Any(t => t.font == native), "active UI search under actual level-up object");
        Pick.Clear();

        var wrapper = Root("gear window");
        wrapper.gameObject.AddComponent<VerticalLayoutGroup>();
        var owner = wrapper.gameObject.AddComponent<EquipmentInfoPanel>();
        owner.Wrapper = wrapper;
        var orig = Body(wrapper, latin, "Lv3");
        InfoDB.I = new InfoDB { Passives = [new PassiveInfo { Type = (PassiveType)100, Name = "Gracious Impaler" }] };
        Details.Show(owner, null, new PassiveInst { Type = (PassiveType)100 });
        Details.Tick();
        check(Ink(wrapper), "equipment starts in bitmap");
        orig.font = native; orig.fontSharedMaterial = mat;
        Details.Tick();
        check(!Ink(wrapper) && Visible(wrapper).Any(t => t.text.Contains("靶眼十字架来源") && t.font == native),
            "equipment rebind without moving");
        orig.font = latin;
        Details.Tick();
        check(Ink(wrapper) && Visible(wrapper).Length == 0, "equipment excludes its own old labels");
        Details.Show(owner, null);
        Details.Tick();
        InfoDB.I = null;
    }
}
