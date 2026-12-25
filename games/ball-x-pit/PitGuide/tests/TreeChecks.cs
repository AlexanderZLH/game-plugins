using System.Text.RegularExpressions;
using PitGuide;
using TMPro;
using UnityEngine;

internal static class TreeChecks
{
    // Independent oracle reads the recipes directly. A second-stage recipe must
    // occur once beneath each distinct first recipe which can reach its input.
    internal static void VerifyIndex(Book book, IEnumerable<string> keys, int primary, int second, int sources,
        Action<bool, string> check)
    {
        var empty = new Dictionary<string, int>();
        int firstCount = 0, secondCount = 0, sourceCount = 0;
        void VerifySources(Branch branch)
        {
            var matches = branch.Step.Partners.SelectMany(p => book.Recipes.Where(r => r.Result == p)
                .OrderBy(r => r.Dlc)).ToList();
            check(matches.SequenceEqual(branch.Sources.Select(o => o.Formula)), "all partner sources for " + branch.Step.Result);
            sourceCount += branch.Sources.Count;
            var parents = new HashSet<string>();
            foreach (var src in branch.Sources)
            {
                check(src.Alternative == !parents.Add(src.Formula.Result), "proper alternate grouping");
                check(src.Inputs.Count == 0, "all real partner ingredients are base items");
            }
        }
        foreach (var key in keys)
        {
            var tree = book.Tree(key, empty);
            var direct = book.Recipes.Where(r => r.Parts.Contains(key)).ToArray();
            check(tree.Count == direct.Length, "initial branches " + key);
            firstCount += tree.Count;
            foreach (var r in direct)
            {
                var branch = tree.Single(x => x.Step.Result == r.Result &&
                    x.Step.Partners.SequenceEqual(r.Parts.Where(n => n != key)));
                VerifySources(branch);
                var downstream = book.Recipes.Where(x => x.Parts.Contains(r.Result)).ToArray();
                check(branch.Children.Count == downstream.Length, "children of " + key + " to " + r.Result);
                secondCount += branch.Children.Count;
                foreach (var next in downstream)
                {
                    var child = branch.Children.Single(x => x.Step.Result == next.Result &&
                        x.Step.Partners.SequenceEqual(next.Parts.Where(n => n != r.Result)));
                    VerifySources(child);
                    check(child.Step.Dlc == next.Dlc && child.Children.Count == 0, "complete known tree " + key);
                }
            }
        }
        check(firstCount == primary && secondCount == second, "tree sizes");
        check(sourceCount == sources, "count of visible partner recipes");
        Console.WriteLine($"Forward tree rows: {firstCount} first, {secondCount} second. Partner recipes: {sourceCount}.");
    }

    static string Plain(string text) => Regex.Replace(Regex.Replace(text, "<[^>]*>", ""), @" Lv\d+", "");

    internal static void VerifyPanel(RectTransform host, Book book, string key, Action<bool, string> check)
    {
        GlyphChecks.Validate(host, check);
        var root = host.Children.Single(t => t.gameObject.activeSelf);
        var elements = root.Children.Cast<RectTransform>().ToList();
        var children = new List<string>();
        var inputs = new List<string>();
        var expectedInputs = new List<string>();
        void AddSources(Recipe step, string self)
        {
            foreach (var p in step.Parts.Where(n => n != self))
            {
                bool alternate = false;
                foreach (var recipe in book.Recipes.Where(x => x.Result == p).OrderBy(x => x.Dlc))
                {
                    expectedInputs.Add(Lexicon.Label(p) + (alternate ? "也可用" : "来源") + "  " +
                        string.Join(" + ", recipe.Parts.Select(Lexicon.Label)) + (recipe.Dlc ? " DLC" : ""));
                    alternate = true;
                }
            }
        }
        var expected = new List<string>();
        foreach (var first in book.Recipes.Where(r => r.Parts.Contains(key)))
        {
            AddSources(first, key);
            foreach (var next in book.Recipes.Where(r => r.Parts.Contains(first.Result)))
            {
                AddSources(next, first.Result);
                var ingredients = next.Parts.Where(p => p != first.Result).Select(Lexicon.Label);
                expected.Add(Lexicon.Label(first.Result) + " + " + string.Join(" + ", ingredients)
                    + " = " + Lexicon.Label(next.Result) + (next.Dlc ? " DLC" : ""));
            }
        }
        string lastProduct = "";
        var panel = (RectTransform)root;
        bool fits = true;
        foreach (var rt in elements)
        {
            if (rt.gameObject.Name == "PitGuide.Measure") continue;
            var pos = rt.anchoredPosition;
            fits &= pos.x >= 0 && -pos.y >= 0 && rt.rect.width > 0 && rt.rect.height > 0 &&
                pos.x + rt.rect.width <= panel.rect.width + .01f && -pos.y + rt.rect.height <= panel.rect.height + .01f;
            var text = rt.GetComponent<LabelTrace>()?.text;
            if (text == null) continue;
            if (text.StartsWith("<color=#A8D8E9>"))
            {
                check(pos.x > 0, "partner sources are inset");
                inputs.Add(Plain(text).Replace("(另需)", ""));
            }
            if (text.StartsWith("<color=#FFD387>")) lastProduct = Plain(text).Replace(" DLC", "");
            if (!text.StartsWith("<color=#C8DBFF>")) continue;
            var line = Plain(text);
            check(lastProduct != "" && line.StartsWith(lastProduct + " + ") && pos.x > 0, "attached to direct parent " + key);
            children.Add(line);
        }
        check(fits, "layout contained " + key);
        check(inputs.OrderBy(x => x).SequenceEqual(expectedInputs.OrderBy(x => x)), "partner source text " + key);
        check((expectedInputs.Count > 0) == elements.Any(t => t.gameObject.Name == "SourceRule"), "source marker " + key);
        check(expected.OrderBy(x => x).SequenceEqual(children.OrderBy(x => x)), "all nested labels " + key);
        check((expected.Count > 0) == elements.Any(t => t.gameObject.Name == "TreeLine"), "branch connectors " + key);
    }

    internal static void EdgeCases(Action<bool, string> check)
    {
        var levels = new Dictionary<string, int> { { "Poison", 2 }, { "Time", 3 } };
        var tree = Book.Reference.Tree("Burn", levels);
        var bomb = tree.Single(x => x.Step.Result == "Bomb");
        check(!bomb.Step.AllOwned && bomb.Children.Count == 2, "child ownership independent of parent");
        check(bomb.Children[0].Step.Result == "Time Bomb" && bomb.Children[0].Step.Lowest == 3,
            "owned child sorting");
        check(tree.Count(b => b.Step.Result == "Inferno" && b.Children.Single().Step.Result == "Armageddon") == 2,
            "two paths to Armageddon");
        check(tree.Single(b => b.Step.Result == "Sun").Children.Count(b => b.Step.Result == "Black Hole") == 2,
            "two ways to reach Black Hole");
        // A hypothetical next update adds an extra level and a back-edge.
        var mock = new Book();
        mock.Add("two", new[] { "one", "x" }, false);
        mock.Add("three", new[] { "two", "y" }, false);
        mock.Add("one", new[] { "three", "z" }, false);
        mock.Add("four", new[] { "w", "three" }, true);
        var last = mock.Tree("one", levels).Single().Children.Single().Children.Single();
        check(last.Step.Result == "four" && last.Step.Dlc && last.Children.Count == 0, "cycle-safe deeper tree");
        var inferno = tree.Single(x => x.Step.Result == "Inferno" && x.Step.Partners.Contains("Wind"));
        var ending = inferno.Children.Single();
        check(ending.Sources.Count == 2 && ending.Sources.All(x => x.Formula.Result == "Storm"), "Storm in the Inferno branch");
        var held = new Dictionary<string, int> { { "Lightning", 2 }, { "Wind", 3 } };
        var first = Copy.SourceLine(ending.Sources[0], ending.Committed, held);
        check(first.Contains("疾风(另需)") && !first.Contains("疾风 Lv3") && first.Contains("闪电 Lv2"), "do not double-count Wind");
        held["Storm"] = 2;
        check(!Copy.SourceLine(ending.Sources[0], ending.Committed, held).Contains("另需"), "do not prompt for a held partner");
        var mockReverse = new Book();
        mockReverse.Add("finish", new[] { "start", "B" }, false);
        mockReverse.Add("B", new[] { "C", "y" }, false);
        mockReverse.Add("C", new[] { "x", "z" }, false);
        mockReverse.Add("C", new[] { "B", "invalid" }, true);
        mockReverse.Add("unrelated", new[] { "B", "t" }, false);
        var src = mockReverse.Tree("start", levels).Single().Sources.Single();
        check(src.Formula.Result == "B" && src.Inputs.Single().Formula.Parts.SequenceEqual(new[] { "x", "z" }), "recursive origins and loop rejection");
        var plain = new Book();
        foreach (var r in Book.Reference.Recipes.Where(r => !r.Dlc)) plain.Add(r.Result, r.Parts, false);
        VerifyIndex(plain, Lexicon.Chinese.Keys, 183, 62, 95, check);
        var basicGear = new Book();
        foreach (var r in Book.GearReference.Recipes.Where(r => !r.Dlc)) basicGear.Add(r.Result, r.Parts, false);
        VerifyIndex(basicGear, Lexicon.Equipment.Keys, 36, 6, 8, check);
    }
}
