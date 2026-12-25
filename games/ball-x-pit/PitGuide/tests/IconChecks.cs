using PitGuide;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using I2.Loc;

internal static class IconChecks
{
    record Row(string Kind, string[] Ids, bool Dlc);

    static IEnumerable<Row> Sources(List<Origin> origins)
    {
        foreach (var source in origins)
        {
            var f = source.Formula;
            yield return new("IconOrigin", f.Parts.Append(f.Result).ToArray(), f.Dlc);
            foreach (var child in Sources(source.Inputs)) yield return child;
        }
    }

    static IEnumerable<Row> Tree(string item, List<Branch> list, bool first = true)
    {
        foreach (var node in list)
        {
            var step = node.Step;
            yield return new(first ? "Route" : "IconChild", step.Partners.Prepend(item).Append(step.Result).ToArray(), step.Dlc);
            foreach (var origin in Sources(node.Sources)) yield return origin;
            foreach (var child in Tree(step.Result, node.Children, false)) yield return child;
        }
    }

    static float Left(RectTransform n) => n.anchoredPosition.x;
    static float Right(RectTransform n) => Left(n) + n.rect.width;
    static float Top(RectTransform n) => -n.anchoredPosition.y;
    static float Bottom(RectTransform n) => Top(n) + n.rect.height;
    static string Name(RectTransform n) => n.gameObject.Name;
    static string Id(RectTransform n) => n.GetComponent<Image>()?.IconId;

    static void Verify(RectTransform root, Live live, string id, Action<bool, string> check)
    {
        var nodes = root.Children.Cast<RectTransform>().Where(t => t.gameObject.activeSelf).ToArray();
        var expected = Tree(id, live.Table.Tree(id, live.Levels)).ToArray();
        var rows = nodes.Where(t => Name(t) is "Route" or "IconOrigin" or "IconChild").ToArray();
        check(rows.Length == expected.Length && (rows.Length == 0) == (root.rect.height == 0), "row count and terminal height " + id);
        check(nodes.All(t => t.GetComponent<Image>() is { raycastTarget: false } &&
            t.GetComponent<TextMeshProUGUI>() == null && t.GetComponent<LabelTrace>() == null &&
            Name(t) is not ("Lettering" or "Rank")), "icons only " + id);
        check(nodes.All(t => Left(t) >= -.01f && Right(t) <= root.rect.width + .01f && Top(t) >= -.01f &&
            Bottom(t) <= root.rect.height + .01f && t.rect.height > 0 && t.rect.width > 0), "inside panel " + id);
        check(expected.Any(e => e.Kind == "IconChild") == nodes.Any(t => Name(t) == "TreeLine") &&
            expected.Any(e => e.Kind == "IconOrigin") == nodes.Any(t => Name(t) == "SourceRule"), "branch connectors " + id);
        for (int i = 0; i < rows.Length; ++i)
        {
            var bar = rows[i];
            var want = expected[i];
            check(Name(bar) == want.Kind && (i == 0 || Top(bar) > Bottom(rows[i - 1])), "branch order " + id);
            var cells = nodes.Where(t => Top(t) >= Top(bar) && Bottom(t) <= Bottom(bar)).OrderBy(Left).ToArray();
            var icons = cells.Where(t => Name(t) == "Ingredient").ToArray();
            check(icons.Select(Id).SequenceEqual(want.Ids), "complete formula " + string.Join(" ", want.Ids));
            check(cells.Count(t => Name(t) == "Expansion") == (want.Dlc ? 1 : 0), "DLC corner " + id);
            for (int k = 1; k < icons.Length; ++k)
            {
                var signs = cells.Where(t => Left(t) > Right(icons[k - 1]) && Right(t) < Left(icons[k]))
                    .Select(Name).OrderBy(s => s).ToArray();
                string[] required = k == icons.Length - 1 ? ["EqualsBottom", "EqualsTop"] : ["PlusH", "PlusV"];
                check(signs.SequenceEqual(required), "operator position " + id);
            }
        }
    }

    internal static void Run(Action<bool, string> check)
    {
        var host = new GameObject("icon checks").AddComponent<RectTransform>();
        var panel = new Panel(host, null);
        var root = (RectTransform)host.Children.Single();
        var balls = new Live();
        var gear = new Live(true);
        var language = LocalizationManager.CurrentLanguage;
        var code = LocalizationManager.CurrentLanguageCode;
        try
        {
            LocalizationManager.CurrentLanguage = "English";
            LocalizationManager.CurrentLanguageCode = "en-US";
            foreach (var live in new[] { balls, gear })
            {
                live.Levels.Clear();
                foreach (var key in live.Icons.Keys) live.Levels[key] = 3;
                foreach (float w in new[] { 230, 280, 355 })
                {
                    host.sizeDelta = new(w, 100);
                    foreach (bool compact in new[] { false, true })
                        foreach (var key in live.Icons.Keys)
                        {
                            panel.Build(live, key, compact);
                            Verify(root, live, key, check);
                        }
                }
                live.Levels.Clear();
            }
            host.sizeDelta = new(355, 100);
            var nodes = root.Children.Cast<RectTransform>();
            var display = nodes.Select(t => (Name(t), Id(t), t.anchoredPosition, t.sizeDelta, t.GetComponent<Image>().color));
            balls.Levels["Burn"] = 1;
            balls.Levels["Time"] = 1;
            panel.Build(balls, "Burn", false);
            var first = display.ToArray();
            balls.Levels["Time"] = balls.Levels["Burn"] = 3;
            panel.Build(balls, "Burn", false);
            check(first.SequenceEqual(display) && nodes.Any(t => Name(t) == "Held"), "no visible level in held marker");
            check(nodes.Any(t => Name(t) == "NeededAgain"), "reused Wind in Storm");
            Verify(root, balls, "Burn", check);
            if (Environment.GetEnvironmentVariable("PITGUIDE_PREVIEW") is string output)
                Preview.Write(root, Path.Combine(output, "icons-first.png"), true);
            GlyphChecks.Capture("icons-time", host);
            balls.Icons.Remove("Time");
            panel.Build(balls, "Burn", false);
            check(!nodes.Any(t => Id(t) == "Time") && nodes.Count(t => Name(t) == "Route") ==
                balls.Table.For("Burn", balls.Levels).Count(r => !r.Partners.Contains("Time") && r.Result != "Time"),
                "only incomplete recipes skipped");
            panel.Build(gear, "Emerald Hilted Dagger", false);
            Verify(root, gear, "Emerald Hilted Dagger", check);
            GlyphChecks.Capture("icons-gear", host);
            balls.Fused.Add("Burn");
            panel.Build(balls, "Burn", true);
            check(root.rect.height == 0 && !nodes.Any(), "no ordinary fusion routes");
        }
        finally
        {
            panel.Remove();
            LocalizationManager.CurrentLanguage = language;
            LocalizationManager.CurrentLanguageCode = code;
        }
    }
}
