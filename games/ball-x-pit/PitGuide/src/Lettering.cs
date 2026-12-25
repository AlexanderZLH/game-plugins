using System.Globalization;
using System.IO.Compression;
using UnityEngine;

namespace PitGuide;

// The game can give new TMP labels a Latin-only pixel font even in a Chinese
// locale. Both the layout pass and the draw pass use the same embedded metrics.
internal sealed class Lettering
{
    internal const int Em = 36, W = 40, H = 44;
    internal readonly record struct Glyph(char Code, float Advance, byte[] Alpha);
    internal readonly Dictionary<char, Glyph> Map = new();
    internal readonly record struct Letter(char Code, float X, float Y, float Size, Color Tint);
    internal sealed record Layout(float Width, float Height, List<Letter> Ink);

    internal Lettering()
    {
        using var file = typeof(Lettering).Assembly.GetManifestResourceStream("PitGuide.glyphs")
            ?? throw new InvalidDataException("Missing embedded glyphs");
        using var stream = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new BinaryReader(stream);
        if (reader.ReadUInt32() != 0x31464750) throw new InvalidDataException("Glyph format");
        int count = reader.ReadUInt16();
        for (int i = 0; i < count; ++i)
        {
            char code = (char)reader.ReadUInt16();
            float advance = reader.ReadUInt16() / (64f * Em);
            var alpha = reader.ReadBytes(W * H);
            if (alpha.Length != W * H || advance <= 0) throw new InvalidDataException("Incomplete glyph");
            Map.Add(code, new Glyph(code, advance, alpha));
        }
        if (!Map.ContainsKey('□') || !Map.ContainsKey('进') || !Map.ContainsKey('化'))
            throw new InvalidDataException("Missing Chinese glyphs");
    }

    readonly record struct Unit(char Code, float Advance, float Size, Color Tint);

    // Supports just the color and percentage-size spans emitted by PitGuide.
    // Parsing is per label, never per frame. Wrap at the end of a name if
    // possible, splitting inside a name only when it is wider than a column.
    internal Layout Shape(string text, float size, float width, Color tint, bool centered = false)
    {
        var units = new List<Unit>(text.Length);
        var color = tint;
        float scale = size;
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (c == '<' && text.IndexOf('>', i) is int end && end > i)
            {
                string tag = text.Substring(i + 1, end - i - 1);
                if (tag == "/size") scale = size;
                else if (tag == "/color") color = tint;
                else if (tag.StartsWith("size=", StringComparison.Ordinal) && tag.EndsWith('%'))
                    scale = size * int.Parse(tag[5..^1], CultureInfo.InvariantCulture) * .01f;
                else if (tag.StartsWith("color=#", StringComparison.Ordinal) && tag.Length == 13)
                {
                    var hex = int.Parse(tag[7..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    color = new Color((hex >> 16) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, 1);
                }
                i = end;
                continue;
            }
            if (!Map.TryGetValue(c, out var glyph))
            {
                if (char.IsLowSurrogate(c)) continue;
                glyph = Map['□'];
            }
            units.Add(new Unit(glyph.Code, glyph.Advance * scale, scale, color));
        }

        float advance = size * 1.38f, widest = 0;
        int row = 0, start = 0;
        var ink = new List<Letter>(units.Count);
        while (start < units.Count)
        {
            while (start < units.Count && units[start].Code == ' ') start++;
            if (start == units.Count) break;
            int stop = start, gap = -1;
            float length = 0;
            while (stop < units.Count)
            {
                var unit = units[stop];
                if (unit.Code == ' ') gap = stop;
                if (stop > start && length + unit.Advance > width) break;
                length += unit.Advance;
                stop++;
            }
            if (stop < units.Count && gap > start) stop = gap;
            int end = stop;
            while (end > start && units[end - 1].Code == ' ') end--;
            length = 0;
            for (int i = start; i < end; ++i) length += units[i].Advance;
            widest = Math.Max(widest, length);
            float x = centered ? Math.Max(0, (width - length) * .5f) : 0;
            for (int i = start; i < end; ++i)
            {
                var u = units[i];
                if (u.Code != ' ')
                    ink.Add(new Letter(u.Code, x + (u.Advance - u.Size * W / Em) * .5f,
                        (row + .5f) * advance - u.Size * H / Em * .5f, u.Size, u.Tint));
                x += u.Advance;
            }
            start = stop;
            row++;
        }
        return new Layout(widest, Math.Max(1, row) * advance, ink);
    }
}
