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
    bool iconsOnly, bitmapFailed;
    int languageFrames;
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
            bitmapFailed = false;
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
        // Poll only while a panel is visible. Locale changes can occur with
        // the same focused object and the same viewport width.
        if (++languageFrames >= 15 || age == 2)
        {
            languageFrames = 0;
            if (GameLanguage.IconsOnly(source, scope) != iconsOnly) return true;
        }
        if (iconsOnly) return false;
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
        age = 0; discover = true; bitmapFailed = false;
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
        if (face == null) return Bitmap().Shape(text, size, w, Ink).Height;
        face.Apply(Measure());
        measure.fontSize = size;
        var val = measure.GetPreferredValues(text, Math.Max(2, w - 1f), 0f);
        return Math.Max(1.38f * size, (float)Math.Ceiling(val.y) + 2f);
    }
    float Length(string text, float size)
    {
        var face = Match(text);
        if (face == null) return Bitmap().Shape(text, size, float.MaxValue, Ink).Width + 2f;
        face.Apply(Measure());
        measure.fontSize = size;
        return measure.GetPreferredValues(text).x + 2f;
    }
    void Put(string text, float x, float top, float w, float h, float size, Color color, bool center = false)
    {
        var face = Match(text);
        if (face == null)
        {
            embeddedLabels++;
            Trace(text, x, top, w, h);
            var layout = Bitmap().Shape(text, size, w, color, center);
            ink.Draw(layout, x, top, h);
            return;
        }
        var t = NewText(Box("PitGuide.Label", x, top, w, h), size, color,
            center ? TextAlignmentOptions.Center : TextAlignmentOptions.Left);
        face.Apply(t);
        gameLabels++;
        GameFonts.Report(face);
        t.text = text;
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
    // Keep a complete equation on screen even when the heading has scrolled
    // away. The operator belongs between two items, never inside an icon/name pair.
    void Row(Live live, string selected, Route r)
    {
        var prefix = Lexicon.Label(selected) + " +";
        var partners = Copy.Others(r, live.Levels);
        var left = prefix + " " + partners;
        var right = Copy.Product(r);
        float size = Math.Min(fs * .92f, width / 16.5f);
        float pad = size * .26f, sign = size * 1.2f;
        float available = width - sign;
        float rightNeed = Length(right, size) + 2 * pad;
        float prefixWidth = Length(prefix, size);
        float groupedNeed = prefixWidth + pad + Length(partners, size) + 2 * pad;
        bool showSelected = iconsAvailable && live.Icons.ContainsKey(selected);
        int imageCount = showSelected ? 3 : 2;
        float room = (available - groupedNeed - rightNeed) / imageCount - pad;
        bool drawPair = iconsAvailable && r.Partners.Length == 1 && room >= size * 1.08f &&
            live.Icons.ContainsKey(r.Partners[0]) && live.Icons.ContainsKey(r.Result);
        float icon = drawPair ? Math.Min(size * 1.43f, room) : size * 1.43f;
        float start = pad + (showSelected ? icon + pad : 0);
        float inset = drawPair ? icon + pad : 0;
        float leftNeed = start - pad + (drawPair ? groupedNeed + inset : Length(left, size) + 2 * pad);
        rightNeed += inset;
        // Reserve width for both names before adding icons. Long multi-item
        // recipes use the available width and wrap instead of losing materials.
        float cell = leftNeed <= available - rightNeed
            ? Math.Clamp(available * .59f, leftNeed, available - rightNeed)
            : Math.Clamp(available - rightNeed, available * .50f, available * .70f);
        float iconX = start + prefixWidth + pad;
        float textX = drawPair ? iconX + inset : start;
        float tw = cell - textX - pad;
        float rw = available - cell - inset - 2 * pad;
        float lh = drawPair ? Math.Max(Height(prefix, size, prefixWidth), Height(partners, size, tw))
                             : Height(left, size, tw);
        float h = Math.Max(size * 1.43f, Math.Max(lh, Height(right, size, rw))) + pad;
        var bg = Box("Route", 0, y, width, h).gameObject.AddComponent<Image>();
        bg.color = r.AllOwned ? Owned : Card;
        bg.raycastTarget = false;
        if (showSelected) Icon(live.Icons[selected], pad, y + (h - icon) / 2, icon);
        if (drawPair)
        {
            Put(prefix, start, y, prefixWidth, h, size, Ink);
            Icon(live.Icons[r.Partners[0]], iconX, y + (h - icon) / 2, icon);
        }
        Put(drawPair ? partners : left, textX, y, tw, h, size, Ink);
        Put("=", cell, y, sign, h, size, Hint, true);
        if (drawPair) Icon(live.Icons[r.Result], cell + sign + pad, y + (h - icon) / 2, icon);
        Put(right, cell + sign + pad + inset, y, rw, h, size, Ink);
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

    void CompactRows(Live live, string selected, List<Branch> rows)
    {
        float size = Math.Min(fs * .78f, width / 17f);
        bool showSelected = iconsAvailable && live.Icons.ContainsKey(selected);
        float icon = size * 1.25f;
        float inset = showSelected ? icon + size * .24f : 0;
        foreach (var branch in rows)
        {
            var text = Copy.Continuation(selected, branch.Step, live.Levels);
            float h = Height(text, size, width - inset);
            if (showSelected) Icon(live.Icons[selected], 0, y + size * .06f, icon);
            Put(text, inset, y, width - inset, h, size, Ink);
            y += h;
            Origins(live, branch, size, 0);
            Children(live, branch, size);
        }
    }

    public void Build(Live live, string id, bool compact)
    {
        KeepLast();
        bool next = GameLanguage.IconsOnly(source, scope);
        languageFrames = 0;
        if (next != iconsOnly)
        {
            iconsOnly = next;
            discover = true;
            bitmapFailed = false;
            age = 0;
        }
        if (iconsOnly)
        {
            RenderIcons(live, id, compact);
            return;
        }
        if (measure != null && !measure.gameObject.activeSelf) measure.gameObject.SetActive(true);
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
        if (!bitmapFailed)
        {
            try { Render(live, id, compact); return; }
            catch (Exception e)
            {
                Plugin.Warn("Chinese renderer unavailable, using icons", e);
                ink?.Remove();
                ink = null;
                bitmapFailed = true;
            }
        }
        RenderIcons(live, id, compact);
    }

    void ResetLayout(bool compact)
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
    }

    void Render(Live live, string id, bool compact)
    {
        ResetLayout(compact);
        var rows = live.Table.Tree(id, live.Levels);
        string title = Lexicon.Label(id);
        float heading = Math.Min(fs * (compact ? .83f : 1f), width / 15);
        if (compact && live.Fused.Contains(id)) rows.Clear();
        Line(title + "   " + (rows.Count == 0 ? "无后续进化" : "进化树"), heading, Gold, true);
        if (live.Table.ReferenceOnly) Line("离线参考表  ·  含 DLC", heading * .83f, Hint, true);
        if (compact) CompactRows(live, id, rows);
        else if (rows.Count > 0)
        {
            Line("绿色为已持有    右摇杆滚动", heading * .80f, Hint, true);
            y += fs * .18f;
            foreach (var branch in rows)
            {
                Row(live, id, branch.Step);
                Origins(live, branch, fs * .81f, 0);
                Children(live, branch, Math.Min(fs * .84f, width / 16f));
            }
        }
        y += fs * .35f;
        if (usingInk)
        {
            ink.Finish(width, y);
            if (!reportedChinese)
            {
                Plugin.LogSink.LogInfo("Embedded Chinese panel built.");
                reportedChinese = true;
            }
        }
        CompleteLayout(compact, gameLabels == 0 ? "embedded" : embeddedLabels > 0 ? "native + embedded" : "native");
    }

    void CompleteLayout(bool compact, string mode)
    {
        root.sizeDelta = new Vector2(width, y);
        layout.minHeight = y;
        layout.preferredHeight = y;
        if (lastMode != mode)
        {
            Plugin.LogSink.LogInfo((compact ? "Equipment" : "Choice") + " font mode = " + mode);
            lastMode = mode;
        }
    }
}
