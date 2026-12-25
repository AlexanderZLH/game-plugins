using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace PitGuide;

// Prefer game TMP text, switching only labels with missing glyphs to the embedded sheet.
// Only the mod's children are replaced. No input redirects or changes to existing labels.
internal sealed partial class Panel
{
    readonly RectTransform parent, root;
    readonly LayoutElement layout;
    readonly GameFonts fonts;
    TMP_FontAsset font;
    Material material;
    float fs;
    TextMeshProUGUI source, measure;
    Component scope;
    bool discover = true, useNative, usingInk;
    int age;
    InkLayer ink;
    GlyphSheet sheet;
    bool ascii;
    partial void Trace(string text, float x, float top, float w, float h);
    readonly List<GameObject> elements = new();
    float originalWidth, width, y;
    static bool iconsAvailable = true, reportedChinese;
    string lastMode;
    int gameLabels, embeddedLabels;

    static readonly Color Ink = new(0.97f, 0.90f, 0.87f, 1f);
    static readonly Color Gold = new(1f, 0.81f, 0.52f, 1f);
    static readonly Color Hint = new(0.80f, 0.76f, 0.81f, 1f);
    static readonly Color Card = new(0.04f, 0.02f, 0.06f, 0.29f);
    static readonly Color Owned = new(0.16f, 0.45f, 0.27f, 0.34f);
    static readonly Color Connector = new(0.68f, 0.78f, 0.98f, 0.8f);

    public Panel(RectTransform host, TextMeshProUGUI source, Component scope = null)
    {
        parent = host;
        root = Child("PitGuide", host);
        layout = root.gameObject.AddComponent<LayoutElement>();
        layout.flexibleWidth = 1f;
        fonts = new GameFonts(Measure);
        Bind(source, scope);
    }

    public void Bind(TextMeshProUGUI label, Component owner)
    {
        var next = label != null ? label.font : null;
        var mat = label != null ? label.fontSharedMaterial : null;
        if (label != source || scope != owner || next != font || mat != material)
        {
            discover = true;
            age = 0;
        }
        source = label; scope = owner;
        fs = label != null ? Math.Max(9, label.fontSize) : 16;
        font = next; material = mat;
    }

    // Localisation and TMP rebuilding can finish after the selection callback.
    // Retry on a few later frames, never rescan the UI in a permanent frame loop.
    public bool FontRefreshDue()
    {
        if (age < 180) age++;
        bool changed = source != null && (source.font != font || source.fontSharedMaterial != material);
        if (changed || age == 2 || (usingInk && age is 12 or 45 or 179))
        {
            discover = true;
            return true;
        }
        return false;
    }

    TextMeshProUGUI Measure()
    {
        if (measure != null) return measure;
        var rect = Child("PitGuide.Measure", root);
        rect.anchoredPosition = new Vector2(-20000, 0);
        rect.sizeDelta = new Vector2(4096, 256);
        measure = NewText(rect, 16, new Color(1, 1, 1, 0), TextAlignmentOptions.TopLeft);
        measure.text = "";
        return measure;
    }

    public bool Attached(RectTransform host) => root != null && parent == host && root.parent == host;
    public bool WidthChanged => Math.Abs(parent.rect.width - originalWidth) > 1f;
    public float RowHeight => fs * 1.65f;

    // Keep the description in view whenever possible. With a long description,
    // reveal the heading and at least the beginning of the routes on first focus.
    public float StartingPosition(float overflow, float viewport)
    {
        if (overflow <= 1f) return 1f;
        float reveal = Math.Min(viewport * .5f, RowHeight * 3.6f);
        return Math.Clamp((y - reveal) / overflow, 0, 1);
    }
    public void Hide()
    {
        age = 0; discover = true;
        if (root != null && root.gameObject.activeSelf) root.gameObject.SetActive(false);
    }
    public void Remove() { if (root != null) { Hide(); Object.Destroy(root.gameObject); } }
    public void KeepLast()
    {
        if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        if (root.GetSiblingIndex() != parent.childCount - 1) root.SetAsLastSibling();
    }

    internal static RectTransform Child(string name, RectTransform host)
    {
        var obj = new GameObject(name);
        obj.layer = host.gameObject.layer;
        var rt = obj.AddComponent<RectTransform>();
        rt.SetParent(host, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
        return rt;
    }

    RectTransform Box(string name, float x, float top, float w, float h)
    {
        var rt = Child(name, root);
        rt.anchoredPosition = new Vector2(x, -top);
        rt.sizeDelta = new Vector2(w, h);
        elements.Add(rt.gameObject);
        return rt;
    }

    TextMeshProUGUI NewText(RectTransform rt, float size, Color color, TextAlignmentOptions alignment)
    {
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        if (material != null) t.fontSharedMaterial = material;
        t.color = color;
        t.fontSize = size; t.alignment = alignment; t.richText = true;
        t.enableWordWrapping = true; t.raycastTarget = false;
        return t;
    }

    // The same face decision is cached across width, height and final drawing.
    GameFonts.Face Match(string text) => useNative ? fonts.Match(text) : null;

    Lettering Bitmap()
    {
        if (!usingInk)
        {
            var next = GlyphSheet.Get();
            if (sheet != next || ink == null)
            {
                ink?.Remove();
                sheet = next;
                ink = new InkLayer(root, next);
                ink.Start();
            }
            usingInk = true;
        }
        return ink.Face;
    }

    float Height(string text, float size, float w)
    {
        var face = Match(text);
        if (face == null && !ascii) return Bitmap().Shape(text, size, w, Ink).Height;
        if (face != null) face.Apply(Measure()); else text = English(text);
        measure.fontSize = size;
        var val = measure.GetPreferredValues(text, Math.Max(2, w - 1f), 0f);
        return Math.Max(1.38f * size, (float)Math.Ceiling(val.y) + 2f);
    }
    float Length(string text, float size)
    {
        var face = Match(text);
        if (face == null && !ascii) return Bitmap().Shape(text, size, float.MaxValue, Ink).Width + 2f;
        if (face != null) face.Apply(Measure()); else text = English(text);
        measure.fontSize = size;
        return measure.GetPreferredValues(text).x + 2f;
    }
    void Put(string text, float x, float top, float w, float h, float size, Color color, bool center = false)
    {
        var face = Match(text);
        if (face == null && !ascii)
        {
            embeddedLabels++;
            Trace(text, x, top, w, h);
            var layout = Bitmap().Shape(text, size, w, color, center);
            ink.Draw(layout, x, top, h);
            return;
        }
        var t = NewText(Box("PitGuide.Label", x, top, w, h), size, color,
            center ? TextAlignmentOptions.Center : TextAlignmentOptions.Left);
        if (face != null)
        {
            face.Apply(t);
            gameLabels++;
            GameFonts.Report(face);
            t.text = text;
        }
        else t.text = English(text);
    }
    void Line(string text, float size, Color c, bool center = false)
    {
        float h = Height(text, size, width);
        Put(text, 0, y, width, h, size, c, center);
        y += h;
    }
    void Icon(UpgradeInfo hero, float x, float top, float size)
    {
        if (hero == null || !iconsAvailable) return;
        var rt = Box("Ingredient", x, top, size, size);
        try
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.preserveAspect = true; img.raycastTarget = false;
            hero.ApplyIcon(img);
        }
        catch (Exception e)
        {
            iconsAvailable = false; rt.gameObject.SetActive(false); Plugin.Warn("Item icons disabled", e);
        }
    }
    void Row(Live live, Route r)
    {
        var left = "+ " + Copy.Others(r, live.Levels);
        var right = Copy.Product(r);
        float size = Math.Min(fs * .92f, width / 16.5f);
        float pad = size * .26f, sign = size * 1.2f;
        float cell = (width - sign) / 2f;
        if (r.Partners.Length > 1)
            cell = Math.Max(cell, width - sign - Math.Max(width * .30f, Length(right, size) + 2 * pad));
        float icon = size * 1.43f, inset = icon + pad;
        bool drawIcons = iconsAvailable && r.Partners.Length == 1 && width >= fs * 15f &&
            live.Icons.ContainsKey(r.Partners[0]) && live.Icons.ContainsKey(r.Result) &&
            Math.Max(Length(left, size), Length(right, size)) <= cell - inset - pad * 2;
        float indent = drawIcons ? inset : 0;
        float tw = cell - indent - pad * 2;
        float rw = width - cell - sign - indent - pad * 2;
        float h = Math.Max(icon, Math.Max(Height(left, size, tw), Height(right, size, rw))) + pad;
        var bg = Box("Route", 0, y, width, h).gameObject.AddComponent<Image>();
        bg.color = r.AllOwned ? Owned : Card;
        bg.raycastTarget = false;
        if (drawIcons)
        {
            Icon(live.Icons[r.Partners[0]], pad, y + (h - icon) / 2, icon);
            Icon(live.Icons[r.Result], cell + sign + pad, y + (h - icon) / 2, icon);
        }
        Put(left, pad + indent, y, tw, h, size, Ink);
        Put("=", cell, y, sign, h, size, Hint, true);
        Put(right, cell + sign + pad + indent, y, rw, h, size, Ink);
        y += h + size * .16f;
    }

    void Rail(float x, float top, float w, float h)
    {
        var img = Box("TreeLine", x, top, w, h).gameObject.AddComponent<Image>();
        img.color = Connector;
        img.raycastTarget = false;
    }

    // Keep the sources of a required partner directly under its own evolution.
    // A separate inset and blue rule distinguish them from forward steps.
    void Origins(Live live, Branch branch, float size, float offset)
    {
        if (branch.Sources.Count == 0) return;
        size = Math.Min(size, width / 17.5f);
        float top = y;
        float left = Math.Min(width * .30f, offset + size * .55f);
        void Draw(Origin origin, int depth)
        {
            float x = Math.Min(width * .40f, left + size * (.60f + depth));
            string text = Copy.SourceLine(origin, branch.Committed, live.Levels);
            float h = Height(text, size, width - x);
            Put(text, x, y, width - x, h, size, Ink);
            y += h;
            foreach (var nested in origin.Inputs) Draw(nested, depth + 1);
        }
        foreach (var origin in branch.Sources) Draw(origin, 0);
        var rule = Box("SourceRule", left, top, Math.Max(1f, size * .10f), y - top)
            .gameObject.AddComponent<Image>();
        rule.color = new Color(.52f, .82f, .90f, .64f);
        rule.raycastTarget = false;
        y += size * .20f;
    }

    // Draw the branch with UI rectangles rather than relying on box-drawing
    // glyphs in the game font. Repeat the source so a scrolled child makes sense.
    void Children(Live live, Branch parentStep, float size, int depth = 1)
    {
        if (parentStep.Children.Count == 0) return;
        float left = Math.Min(width * .32f, (depth - 1) * size * 1.22f) + size * .52f;
        float inset = left + size;
        float start = y, mid = y;
        float stroke = Math.Max(1f, size * .075f);
        foreach (var branch in parentStep.Children)
        {
            var text = Copy.Continuation(parentStep.Step.Result, branch.Step, live.Levels);
            float h = Height(text, size, width - inset);
            mid = y + Math.Min(size * .70f, h * .5f);
            Rail(left, mid, size * .72f, stroke);
            Put(text, inset, y, width - inset, h, size, Ink);
            y += h;
            Origins(live, branch, size * .95f, inset);
            Children(live, branch, size, depth + 1);
        }
        Rail(left, start, stroke, mid - start + stroke);
        y += size * .16f;
    }

    void CompactRows(Live live, List<Branch> rows)
    {
        float size = Math.Min(fs * .78f, width / 17f);
        var line = "";
        foreach (var branch in rows)
        {
            var row = branch.Step;
            var s = "+ " + Copy.Others(row, live.Levels) + " = " + Copy.Product(row);
            if (branch.Children.Count != 0 || branch.Sources.Count != 0)
            {
                if (line.Length > 0) { Line(line, size, Ink); line = ""; }
                Line(s, size, Ink);
                Origins(live, branch, size, 0);
                Children(live, branch, size);
                continue;
            }
            string next = line.Length == 0 ? s : line + "    " + s;
            if (line.Length > 0 && (Match(line) != Match(s) || Length(next, size) > width))
            {
                Line(line, size, Ink); line = s;
            }
            else line = next;
        }
        if (line.Length > 0) Line(line, size, Ink);
    }

    // A stripped Unity build may expose neither Sprite.Create nor RawImage.
    // In that case render the actual recipe names in the Latin font we know
    // worked on this device. Measure the translated string too.
    static readonly KeyValuePair<string, string>[] EnglishNames =
        Lexicon.Chinese.Concat(Lexicon.Equipment).OrderByDescending(kv => kv.Value.Length).ToArray();

    static string English(string text)
    {
        text = text.Replace("无后续进化", "No further evolution").Replace("进化树", "Evolutions")
            .Replace("绿色为已持有    右摇杆滚动", "Green = owned    Scroll with right stick")
            .Replace("离线参考表  ·  含 DLC", "Offline reference + DLC")
            .Replace("各装备达到 Lv3 后，在反应堆进化", "Lv3 gear + reactor")
            .Replace("各球达到 Lv3 后，在反应堆进化", "Lv3 balls + reactor")
            .Replace("也可用", " (or) =").Replace("来源", " =").Replace("(另需)", " (extra)");
        foreach (var pair in EnglishNames) text = text.Replace(pair.Value, pair.Key);
        return text;
    }

    public void Build(Live live, string id, bool compact)
    {
        KeepLast();
        if (discover)
        {
            discover = false;
            fonts.Discover(source, scope);
        }
        fonts.Begin();
        useNative = fonts.Available;
        if (useNative)
        {
            try { Render(live, id, compact); return; }
            catch (Exception e)
            {
                Plugin.Warn("Native label unavailable, retrying with embedded glyphs", e);
                useNative = false;
            }
        }
        if (!ascii)
        {
            try { Render(live, id, compact); return; }
            catch (Exception e)
            {
                Plugin.Warn("Chinese renderer unavailable, using English labels", e);
                ink?.Remove();
                ink = null;
                ascii = true;
            }
        }
        Measure();
        Render(live, id, compact);
    }

    void Render(Live live, string id, bool compact)
    {
        usingInk = false;
        gameLabels = embeddedLabels = 0;
        ink?.Start();
        foreach (var el in elements)
            if (el != null) { el.SetActive(false); Object.Destroy(el); }
        elements.Clear();
        originalWidth = parent.rect.width;
        width = originalWidth * (compact ? .86f : .91f);
        y = fs * .42f;
        var rows = live.Table.Tree(id, live.Levels);
        string title = Lexicon.Label(id);
        float heading = Math.Min(fs * (compact ? .83f : 1f), width / 15);
        if (compact && live.Fused.Contains(id)) rows.Clear();
        Line(title + "   " + (rows.Count == 0 ? "无后续进化" : "进化树"), heading, Gold, true);
        if (live.Table.ReferenceOnly) Line("离线参考表  ·  含 DLC", heading * .83f, Hint, true);
        if (compact) CompactRows(live, rows);
        else if (rows.Count > 0)
        {
            Line("绿色为已持有    右摇杆滚动", heading * .80f, Hint, true);
            y += fs * .18f;
            foreach (var branch in rows)
            {
                Row(live, branch.Step);
                Origins(live, branch, fs * .81f, 0);
                Children(live, branch, Math.Min(fs * .84f, width / 16f));
            }
            Line(live.Gear ? "各装备达到 Lv3 后，在反应堆进化" : "各球达到 Lv3 后，在反应堆进化", heading * .76f, Hint, true);
        }
        y += fs * .35f;
        root.sizeDelta = new Vector2(width, y);
        layout.minHeight = y; layout.preferredHeight = y;
        if (usingInk)
        {
            ink.Finish(width, y);
            if (!reportedChinese)
            {
                Plugin.LogSink.LogInfo("Embedded Chinese panel built.");
                reportedChinese = true;
            }
        }
        string mode = gameLabels == 0 ? embeddedLabels == 0 ? "English" : "embedded"
            : embeddedLabels > 0 ? "native + embedded" : "native";
        if (lastMode != mode)
        {
            Plugin.LogSink.LogInfo((compact ? "Equipment" : "Choice") + " font mode = " + mode);
            lastMode = mode;
        }
    }
}
