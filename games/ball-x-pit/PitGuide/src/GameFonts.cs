using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace PitGuide;

// Optional TMP members differ between stripped IL2CPP builds. Never change
// game labels, global fallbacks or shared materials. All test text is confined
// to a transparent TMP component owned by this instance of the panel.
internal sealed class GameFonts
{
    internal sealed class Face
    {
        internal readonly TMP_FontAsset Font;
        internal readonly Material Material;
        internal readonly Dictionary<char, bool> Known = new();
        internal Face(TMP_FontAsset font, Material material)
        {
            Font = font;
            Material = material;
        }

        internal void Apply(TextMeshProUGUI label)
        {
            if (label.font != Font) label.font = Font;
            if (Material != null && label.fontSharedMaterial != Material)
                label.fontSharedMaterial = Material;
        }

        string name;
        internal string Name => name ??= Read(Font, "name") as string ?? "TMP";
    }

    readonly List<Face> choices = new();
    readonly Dictionary<string, Face> resolved = new();
    readonly Func<TextMeshProUGUI> createProbe;
    TextMeshProUGUI probe;
    static readonly Regex Tags = new("<[^>]*>");
    static readonly HashSet<string> logs = new();
    internal bool Available => choices.Count > 0 && choices[0].Font != null;
    internal GameFonts(Func<TextMeshProUGUI> create) => createProbe = create;

    internal static bool Original(TextMeshProUGUI t) =>
        t != null && t.gameObject != null && t.gameObject.name?.StartsWith("PitGuide.", StringComparison.Ordinal) != true;

    static bool Han(char c) => c >= '\u3400' && c <= '\u9fff';

    // In IL2CPP wrappers these are typically properties, including for
    // TMP_CharacterInfo fields. In other builds they can be ordinary fields.
    static object Read(object obj, string name)
    {
        if (obj == null) return null;
        try
        {
            var type = obj.GetType();
            return type.GetProperty(name)?.GetValue(obj) ?? type.GetField(name)?.GetValue(obj);
        }
        catch { return null; }
    }

    static object At(object array, int i)
    {
        if (array is Array a) return a.GetValue(i);
        return array?.GetType().GetProperty("Item", new[] { typeof(int) })?.GetValue(array, new object[] { i });
    }

    static int Number(object n) => n == null ? -1 : Convert.ToInt32(n);
    static int Unicode(object item)
    {
        var element = Read(item, "textElement");
        return Number(Read(element, "unicode") ?? Read(element, "m_Unicode"));
    }

    // I2 can use a font tag or a fallback font for the actual Chinese glyphs.
    // The template font may still be the Latin pixel font. Never reuse a
    // single glyph's submesh material as the main font's material.
    static TMP_FontAsset DrawnFont(TextMeshProUGUI label)
    {
        try
        {
            var info = Read(label, "textInfo") ?? Read(label, "m_textInfo");
            var array = Read(info, "characterInfo");
            int count = Math.Min(80, Number(Read(info, "characterCount")));
            for (int i = 0; i < count; i++)
            {
                var item = At(array, i);
                int code = Number(Read(item, "character"));
                if (code < 0) code = Unicode(item);
                if (code < 0 || code > 65535 || !Han((char)code) || Read(item, "isVisible") is false) continue;
                if (Read(item, "fontAsset") is TMP_FontAsset f && f != null) return f;
            }
        }
        catch { }
        return null;
    }

    // A populated TMP lookup table is a conservative last resort when Unity
    // removed both mesh inspection methods. Don't add glyphs to game fonts.
    static bool Contains(TMP_FontAsset font, char c)
    {
        try
        {
            var map = Read(font, "characterLookupTable") ?? Read(font, "m_CharacterLookupDictionary");
            var contains = map?.GetType().GetMethod("ContainsKey", new[] { typeof(uint) });
            if (contains != null) return contains.Invoke(map, new object[] { (uint)c }) is true;
            var type = font.GetType();
            var direct = type.GetMethod("HasCharacter", new[] { typeof(int) });
            if (direct != null && direct.Invoke(font, new object[] { (int)c }) is true) return true;
            var other = type.GetMethod("HasCharacter", new[] { typeof(char), typeof(bool), typeof(bool) });
            return other?.Invoke(font, new object[] { c, false, false }) is true;
        }
        catch { return false; }
    }

    // Verify resolved glyphs, not the label's original UTF-16 input. A missing
    // glyph may be replaced with '?', a square, a space or the end marker.
    static int GlyphId(object item)
    {
        var element = Read(item, "textElement");
        return Number(Read(element, "glyphIndex") ?? Read(element, "m_GlyphIndex"));
    }

    static bool[] Inspect(TextMeshProUGUI label, string test)
    {
        var type = label.GetType();
        var force = type.GetMethod("ForceMeshUpdate", new[] { typeof(bool), typeof(bool) });
        var getInfo = type.GetMethod("GetTextInfo", new[] { typeof(string) });
        for (int mode = 0; mode < 2; ++mode)
        {
            if (mode == 0 && force == null || mode == 1 && getInfo == null) continue;
            try
            {
                object info;
                if (mode == 0)
                {
                    label.text = test;
                    force.Invoke(label, new object[] { true, true });
                    info = Read(label, "textInfo") ?? Read(label, "m_textInfo");
                }
                else info = getInfo.Invoke(label, new object[] { test });
                var array = Read(info, "characterInfo");
                int count = Number(Read(info, "characterCount"));
                if (count <= 0 || array == null) continue;
                var valid = new bool[test.Length];
                if (count != test.Length) return valid;
                for (int i = 0; i < test.Length; ++i)
                {
                    var item = At(array, i);
                    int code = Number(Read(item, "character")), unicode = Unicode(item);
                    if (code < 0 && unicode < 0) { valid = null; break; }
                    valid[i] = (code < 0 || code == test[i]) && (unicode < 0 || unicode == test[i]) &&
                        Read(item, "isVisible") is not false;
                }
                if (valid != null)
                {
                    // Some fonts keep the input Unicode value but alias missing
                    // characters to one and the same placeholder glyph.
                    if (test == Sample && valid[0] && valid[1])
                    {
                        var first = At(array, 0);
                        var second = At(array, 1);
                        int id = GlyphId(first);
                        if (id > 0 && id == GlyphId(second) &&
                            Read(first, "fontAsset") is TMP_FontAsset a &&
                            Read(second, "fontAsset") is TMP_FontAsset b && a == b)
                            return new bool[test.Length];
                    }
                    return valid;
                }
            }
            catch { /* Try another supported inspection API. */ }
            finally { label.text = ""; }
        }
        return null;
    }

    void Check(Face face, string plain)
    {
        var missing = new string(plain.Where(c => !char.IsWhiteSpace(c) && !face.Known.ContainsKey(c)).Distinct().ToArray());
        if (missing.Length == 0) return;
        if (probe == null) probe = createProbe();
        face.Apply(probe);
        var result = Inspect(probe, missing);
        for (int i = 0; i < missing.Length; i++)
            face.Known[missing[i]] = result == null ? Contains(face.Font, missing[i]) : result[i];
    }

    const string Sample = "进化球详情";

    void TryFace(TMP_FontAsset font, Material material, List<TMP_FontAsset> seen)
    {
        if (font == null || seen.Any(x => x == font)) return;
        seen.Add(font);
        try
        {
            var face = new Face(font, material ?? Read(font, "material") as Material);
            Check(face, Sample);
            if (!face.Known.Values.Any(ok => ok)) return;
            choices.Add(face);
        }
        catch (Exception e) { Plugin.Warn("Native TMP candidate unavailable", e); }
    }

    static IEnumerable<TMP_FontAsset> Loaded()
    {
        // Some locales keep Chinese text in another canvas. Consider only
        // already loaded assets if no in-panel candidate rendered Chinese.
        var resources = typeof(UnityEngine.Object).Assembly.GetType("UnityEngine.Resources");
        var find = resources?.GetMethods().FirstOrDefault(m => m.Name == "FindObjectsOfTypeAll" &&
            m.IsGenericMethodDefinition && m.GetParameters().Length == 0);
        var items = find?.MakeGenericMethod(typeof(TMP_FontAsset)).Invoke(null, null);
        int length = Math.Min(256, Number(Read(items, "Length")));
        for (int i = 0; i < length; ++i)
            if (At(items, i) is TMP_FontAsset f && f != null) yield return f;
    }

    internal void Discover(TextMeshProUGUI source, Component scope)
    {
        choices.Clear();
        resolved.Clear();
        var seen = new List<TMP_FontAsset>();
        void Visit(TextMeshProUGUI label)
        {
            if (!Original(label) || choices.Count >= 4) return;
            var font = label.font;
            if (label.text?.Any(Han) == true)
            {
                var actual = DrawnFont(label);
                if (actual != null && actual != font) TryFace(actual, null, seen);
            }
            TryFace(font, label.fontSharedMaterial, seen);
        }
        try
        {
            Visit(source);
            if (scope != null)
            {
                void Scan(Component owner, bool activeOnly)
                {
                    var labels = owner.GetComponentsInChildren<TextMeshProUGUI>(!activeOnly)
                        .Where(Original).Where(t => t != source)
                        .Where(t => !activeOnly || t.text?.Any(Han) == true)
                        .OrderByDescending(t => t.gameObject.activeInHierarchy)
                        .ThenByDescending(t => t.text?.Any(Han) == true)
                        .ThenBy(t => Math.Abs(t.fontSize - 16f));
                    foreach (var label in labels.Take(60))
                    {
                        Visit(label);
                        if (choices.Count >= 4) break;
                    }
                }
                Scan(scope, false);
                // Some tooltips live below a separate part of the same canvas.
                if (choices.Count == 0)
                {
                    var outer = scope.transform;
                    for (int i = 0; i < 12 && outer != null && outer.parent != null; ++i)
                        outer = outer.parent;
                    if (outer != null && outer != scope.transform) Scan(outer, true);
                }
            }
        }
        catch (Exception e) { Plugin.Warn("Native TMP panel scan", e); }
        if (choices.Count == 0)
        {
            try
            {
                foreach (var font in Loaded().OrderByDescending(f =>
                    Regex.IsMatch(Read(f, "name") as string ?? "", "cjk|hans|zh|chinese|chs|simplified|中文", RegexOptions.IgnoreCase)))
                {
                    TryFace(font, null, seen);
                    if (choices.Count > 0) break;
                }
            }
            catch (Exception e) { Plugin.Warn("Optional TMP font scan unavailable", e); }
        }
    }

    internal void Begin() => resolved.Clear();

    internal Face Match(string rich)
    {
        if (!Available) return null;
        if (resolved.TryGetValue(rich, out var match)) return match;
        var plain = Tags.Replace(rich, "");
        foreach (var face in choices)
        {
            if (face.Font == null) continue;
            Check(face, plain);
            if (plain.All(c => char.IsWhiteSpace(c) || face.Known.GetValueOrDefault(c)))
                return resolved[rich] = face;
        }
        return resolved[rich] = null;
    }

    internal static void Report(Face face)
    {
        string key = face.Name;
        if (logs.Add(key)) Plugin.LogSink.LogInfo("Native TMP label font = " + key);
    }
}
