using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using PitGuide;

namespace PitGuide
{
    // A separate oracle in the test assembly. The shipping plugin contains
    // neither this code nor TMP copies of any bitmap labels.
    internal sealed partial class Panel
    {
        partial void Trace(string text, float x, float top, float w, float h)
        {
            Box("Probe", x, top, w, h).gameObject.AddComponent<LabelTrace>().text = text;
        }
    }

    internal sealed class LabelTrace : Component { public string text; }
}

internal static class GlyphChecks
{
    static readonly Dictionary<string, char> masks = new();
    static readonly Dictionary<(Texture2D, Rect), char> known = new();

    internal static void Sheet(Action<bool, string> check)
    {
        var face = new Lettering();
        check(face.Map.Count == 529, "all expected glyphs");
        foreach (var (c, g) in face.Map)
        {
            check(g.Alpha.Any(x => x > 0) == (c != ' '), "nonblank " + c);
            masks.Add(Convert.ToBase64String(g.Alpha), c);
        }
        check(Lexicon.Chinese.Values.Concat(Lexicon.Equipment.Values).All(name => name.All(face.Map.ContainsKey)), "all names");
        var test = face.Shape("<color=#95EBAB>疾风</color> + <size=78%>DLC</size>", 16, 120, new Color(1, 1, 1, 1));
        check(new string(test.Ink.Select(x => x.Code).ToArray()) == "疾风+DLC" &&
            Math.Abs(test.Ink[1].Tint.g - 235f / 255) < .001f && Math.Abs(test.Ink[^1].Size - 12.48f) < .01f, "spans");
        var sheet = GlyphSheet.Get();
        var img = new Image();
        foreach (var c in face.Map.Keys.Where(c => c != ' '))
        {
            sheet.Set(img, c);
            check(Decode(img) == c, "wrong sprite pixels " + c);
        }
        check(Texture2D.Uploads == 1, "one atlas upload");
        check(Sprite.Created == 528, "one tile per visible glyph");
    }

    // Reverse the texture coordinates independently, then identify the drawn
    // pixel mask. A '?' sprite whose stored input text was Chinese will fail.
    internal static char Decode(Graphic view)
    {
        var (tex, rect) = Region(view);
        if (known.TryGetValue((tex, rect), out char c)) return c;
        int w = (int)rect.width, h = (int)rect.height;
        var alpha = new byte[w * h];
        for (int j = 0; j < h; j++)
            Array.Copy(tex.Mask, ((int)rect.y + h - 1 - j) * tex.Width + (int)rect.x, alpha, j * w, w);
        return known[(tex, rect)] = masks[Convert.ToBase64String(alpha)];
    }

    internal static (Texture2D, Rect) Region(Graphic view)
    {
        if (view is Image img) return (img.sprite.Sheet, img.sprite.Source);
        var raw = (RawImage)view;
        var t = raw.texture;
        var uv = raw.uvRect;
        return (t, new Rect(MathF.Round(uv.x * t.Width), MathF.Round(uv.y * t.Height),
            MathF.Round(uv.width * t.Width), MathF.Round(uv.height * t.Height)));
    }

    internal static void Validate(RectTransform host, Action<bool, string> check)
    {
        var root = (RectTransform)host.Children.Single(r => r.gameObject.activeSelf);
        var ink = (RectTransform)root.Children.Single(c => c.gameObject.Name == "Lettering");
        var expected = string.Concat(root.GetComponentsInChildren<LabelTrace>(true).Select(t => t.text));
        var letters = ink.Children.Where(c => c.gameObject.activeSelf).Select(c => c.GetComponent<Graphic>()).ToArray();
        var actual = new string(letters.Select(Decode).ToArray());
        check(actual.Length > 0 && !actual.Contains('?') && !actual.Contains('□'), "no question marks or missing glyphs");
        check(Regex.Replace(expected, @"<[^>]*>|\s+", "") == actual, "all displayed pixels equal source text");
        check(ink.gameObject.activeSelf && root.Children.Last() == ink && letters.All(x => !x.raycastTarget), "visible, non-interactive");
        check(root.GetComponentsInChildren<TextMeshProUGUI>(true).All(t => t.gameObject.Name == "PitGuide.Measure" &&
            string.IsNullOrEmpty(t.text) && t.color.a == 0), "no visible TMP text on bitmap-only path");
        foreach (var graphic in letters)
        {
            var rt = (RectTransform)graphic.transform;
            var pos = rt.anchoredPosition;
            var w = rt.rect.width;
            // Transparent glyph margins may overhang the advance. Check the
            // actual ink extents, including proportional Latin letters.
            var (tex, region) = Region(graphic);
            int left = 40, right = 0;
            for (int y = 0; y < 44; y++)
                for (int x = 0; x < 40; x++)
                    if (tex.Mask[(y + (int)region.y) * tex.Width + x + (int)region.x] > 0)
                    { left = Math.Min(left, x); right = Math.Max(right, x + 1); }
            if (pos.x + w * left / 40 < -.6f || pos.x + w * right / 40 > ink.rect.width + .6f || -pos.y < -.01f || -pos.y + rt.rect.height > ink.rect.height + .01f)
                throw new Exception("outside panel: " + Decode(graphic) + " " + pos + " " + ink.rect);
        }
    }

    internal static void Capture(string label, RectTransform host)
    {
        if (Environment.GetEnvironmentVariable("PITGUIDE_PREVIEW") is not string output) return;
        var root = (RectTransform)host.Children.Single(r => r.gameObject.activeSelf);
        Preview.Write(root, Path.Combine(output, label + ".png"));
    }

    internal static void Stress(Action<bool, string> check)
    {
        var host = new GameObject("test").AddComponent<RectTransform>();
        var panel = new Panel(host, null);
        var live = new Live();
        var gear = new Live(true);
        foreach (var key in Lexicon.Chinese.Keys) live.Levels[key] = 3;
        foreach (var key in Lexicon.Equipment.Keys) gear.Levels[key] = 3;
        foreach (float w in new[] { 230, 280, 355 })
        {
            host.sizeDelta = new(w, 100);
            foreach (bool small in new[] { true, false })
            {
                foreach (var key in Lexicon.Chinese.Keys) { panel.Build(live, key, small); Validate(host, check); }
                foreach (var key in Lexicon.Equipment.Keys) { panel.Build(gear, key, small); Validate(host, check); }
            }
        }
        panel.Build(live, "Inferno", false); Capture("inferno", host);
        panel.Build(gear, "Gracious Impaler", false); Capture("daggers", host);
        var existing = host.Children[0].Children.Single(c => c.gameObject.Name == "Lettering").childCount;
        for (int i = 0; i < 50; i++) panel.Build(live, i % 2 == 0 ? "Burn" : "Iron", false);
        var peak = host.Children[0].Children.Single(c => c.gameObject.Name == "Lettering").childCount;
        check(existing == peak && Texture2D.Uploads == 1 && Sprite.Created == 528, "bounded glyph pool");
        panel.Remove();
        check(host.childCount == 0, "removed lettering");
        typeof(GlyphSheet).GetField("shared", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, null);
        Sprite.Strip = true; Texture2D.FailBulk = true;
        panel = new Panel(host, null);
        panel.Build(live, "Inferno", false);
        Validate(host, check);
        check(host.GetComponentsInChildren<RawImage>(true).Length > 0 && Texture2D.Uploads == 2, "stripped API uses UV and array");
        panel.Remove();
        typeof(GlyphSheet).GetField("shared", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, null);
        Texture2D.FailArray = true;
        panel = new Panel(host, null);
        panel.Build(gear, "Gracious Impaler", false);
        Validate(host, check);
        check(Texture2D.Uploads == 3, "SetPixel path");
        panel.Remove();
        RawImage.Strip = true;
        panel = new Panel(host, null);
        foreach (var id in Lexicon.Chinese.Keys) live.Icons[id] = new HeroInfo { Name = id };
        foreach (var id in Lexicon.Equipment.Keys) gear.Icons[id] = new PassiveInfo { Name = id };
        foreach (var group in new[] { live, gear })
            foreach (var key in group.Icons.Keys)
            {
                panel.Build(group, key, false);
                var rows = group.Table.For(key, group.Levels);
                check(!host.GetComponentsInChildren<TextMeshProUGUI>(true).Any(t => t.gameObject.activeSelf) &&
                    host.GetComponentsInChildren<LabelTrace>(true).Length == 0 &&
                    host.GetComponentsInChildren<Image>(true).Count(i => i.IconId != null) >= rows.Count * 3,
                    "icon fallback when fonts are unavailable " + key);
            }
        panel.Remove();
    }
}
