using System.Text.RegularExpressions;
using PitGuide;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class RowChecks
{
    static string Text(RectTransform r) => r.GetComponent<LabelTrace>()?.text ?? r.GetComponent<TextMeshProUGUI>()?.text;
    static string Plain(string text) => Regex.Replace(text, "<[^>]+>", "");
    static string Id(RectTransform r) => r.GetComponent<Image>()?.IconId;

    // Read actual UI nodes left-to-right. Matching the old string without
    // checking the position of the image would miss "time icon + time".
    internal static void CheckPanel(RectTransform host, Live live, string selected, bool compact, Action<bool, string> check)
    {
        var panel = host.Children.Single().Children.Cast<RectTransform>().Where(r => r.gameObject.activeSelf).ToArray();
        var routes = live.Table.For(selected, live.Levels);
        var backgrounds = panel.Where(r => r.gameObject.Name == "Route").ToArray();
        var icons = panel.Where(r => Id(r) != null).ToArray();
        var current = Lexicon.Label(selected);
        string Tag(string id) => Lexicon.Label(id);
        check(!panel.Any(n => Text(n)?.Contains("Lv", StringComparison.OrdinalIgnoreCase) == true),
            "no level labels or footer " + selected);
        if (compact)
        {
            check(icons.Length == routes.Count && icons.All(x => Id(x) == selected), "compact selected icons " + selected);
        }
        else check(backgrounds.Length == routes.Count, "one row per formula " + selected);
        for (int i = 0; i < routes.Count; i++)
        {
            var route = routes[i];
            var expected = current + " + " + string.Join(" + ", route.Partners.Select(Tag)) + " = " +
                Lexicon.Label(route.Result) + (route.Dlc ? " DLC" : "");
            if (compact)
            {
                int index = Array.IndexOf(panel, icons[i]);
                var line = panel[index + 1];
                check(Plain(Text(line)) == expected && icons[i].anchoredPosition.x + icons[i].rect.width <= line.anchoredPosition.x,
                    "compact icon adjacent to full expression " + expected);
                continue;
            }
            var bar = backgrounds[i];
            var cells = panel.Where(r => (r.gameObject.Name is "Probe" or "PitGuide.Label" or "Ingredient") &&
                    -r.anchoredPosition.y >= -bar.anchoredPosition.y - .01f &&
                    -r.anchoredPosition.y + r.rect.height <= -bar.anchoredPosition.y + bar.rect.height + .01f)
                .OrderBy(r => r.anchoredPosition.x).ToArray();
            check(cells.Length is 4 or 7 && Id(cells[0]) == selected, "first image belongs to selection " + expected);
            for (int k = 1; k < cells.Length; k++)
                check(cells[k - 1].anchoredPosition.x + cells[k - 1].rect.width <= cells[k].anchoredPosition.x + .01f,
                    "no overlap " + expected);
            var actual = string.Join(" ", cells.Select(Text).Where(t => t != null).Select(Plain));
            check(expected == actual, "complete equation " + expected + " got " + actual);
            if (cells.Length == 7)
            {
                check(Plain(Text(cells[1])) == current + " +" && route.Partners.Length == 1 &&
                    Id(cells[2]) == route.Partners[0] && Plain(Text(cells[3])) == Tag(route.Partners[0]) &&
                    Text(cells[4]) == "=" && Id(cells[5]) == route.Result && Plain(Text(cells[6])).StartsWith(Lexicon.Label(route.Result)),
                    "selected + partner icon/name = result icon/name " + expected);
            }
            if (route.Result == "Inferno" && route.Partners.Contains("Time") && selected == "Burn" ||
                route.Result == "Venom" && selected == "Freeze" || route.Result == "Inferno" && selected == "Time")
                check(cells.Length == 7, "three images for short pair " + expected);
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        var host = new GameObject("test rows").AddComponent<RectTransform>();
        var balls = new Live();
        var gear = new Live(true);
        var localized = new GameObject("donor").AddComponent<TextMeshProUGUI>();
        localized.font = new TMP_FontAsset { name = "game", Can = c => true };
        localized.text = "详情";
        foreach (var source in new TextMeshProUGUI[] { null, localized })
        {
            var panel = new Panel(host, source);
            foreach (var group in new[] { balls, gear })
            {
                foreach (var k in group.Icons.Keys) group.Levels[k] = 3;
                foreach (float width in new[] { 230, 280, 355 })
                {
                    host.sizeDelta = new(width, 100);
                    foreach (bool compact in new[] { false, true })
                        foreach (var key in group.Icons.Keys)
                        {
                            panel.Build(group, key, compact);
                            CheckPanel(host, group, key, compact, check);
                        }
                }
                group.Levels.Clear();
            }
            if (source == null)
            {
                host.sizeDelta = new(355, 100);
                balls.Levels["Poison"] = 3;
                panel.Build(balls, "Freeze", false);
                CheckPanel(host, balls, "Freeze", false, check);
                GlyphChecks.Capture("freeze", host);
                balls.Levels.Clear();
                balls.Levels["Burn"] = 3;
                balls.Levels["Time"] = 3;
                panel.Build(balls, "Burn", false);
                CheckPanel(host, balls, "Burn", false, check);
                GlyphChecks.Capture("time", host);
                if (Environment.GetEnvironmentVariable("PITGUIDE_PREVIEW") is string output)
                    Preview.Write((RectTransform)host.Children.Single(), Path.Combine(output, "first.png"), true);
                balls.Levels.Clear();
                panel.Build(gear, "Emerald Hilted Dagger", false);
                GlyphChecks.Capture("gear", host);
            }
            panel.Remove();
        }
    }
}
