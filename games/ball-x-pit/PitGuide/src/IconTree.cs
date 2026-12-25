using UnityEngine;
using UnityEngine.UI;

namespace PitGuide;

// The same graph, sort order and live item objects as the Chinese panel.
// No font probes, text components or text-based operators in this path.
internal sealed partial class Panel
{
    static readonly Color SourceTint = new(.19f, .52f, .66f, .14f);
    static readonly Color SourceEdge = new(.47f, .86f, .97f, .78f);
    static readonly Color RepeatMark = new(1f, .56f, .27f, 1f);
    static readonly Color HeldTint = new(.18f, .81f, .47f, .34f);
    static readonly Color PackMark = new(.79f, .65f, 1f, 1f);
    static bool warnedMissing;

    void Shape(string name, float x, float top, float w, float h, Color tint)
    {
        var graphic = Box(name, x, top, w, h).gameObject.AddComponent<Image>();
        graphic.color = tint;
        graphic.raycastTarget = false;
    }

    void Operator(float x, float mid, float size, bool equals)
    {
        float len = size * .43f, stroke = size * .079f;
        if (equals)
        {
            Shape("EqualsTop", x - len / 2, mid - stroke * 1.38f, len, stroke, Gold);
            Shape("EqualsBottom", x - len / 2, mid + stroke * .38f, len, stroke, Gold);
        }
        else
        {
            Shape("PlusH", x - len / 2, mid - stroke / 2, len, stroke, Hint);
            Shape("PlusV", x - stroke / 2, mid - len / 2, stroke, len, Hint);
        }
    }

    // Never leave a half equation or silently replace a missing item with text.
    // A single broken icon should not disable icons for subsequent choices.
    bool Equation(Live live, string[] parts, string product, bool dlc, int depth,
        float basis, bool owned, IReadOnlySet<string> committed, out float mid)
    {
        mid = y;
        bool origin = committed != null;
        if (parts.Length < 2 || !live.Icons.TryGetValue(product, out var output) || output == null ||
            parts.Any(id => !live.Icons.TryGetValue(id, out var item) || item == null))
        {
            if (!warnedMissing)
            {
                Plugin.LogSink.LogWarning("Incomplete game icons. Skipping only the affected icon recipes.");
                warnedMissing = true;
            }
            return false;
        }

        int start = elements.Count;
        float inset = Math.Min(width * .32f, depth * basis * .68f);
        float span = width - inset;
        float scale = origin ? .76f : depth == 0 ? 1f : .90f;
        // Reserve a gap for every operator, even for four-ingredient recipes.
        float size = Math.Min(basis * scale, span / (1.54f + parts.Length * 1.80f));
        float step = Math.Min(size * 3.28f, (span - size * 1.54f) / parts.Length);
        float left = inset + (span - parts.Length * step - size) * .5f;
        float height = size * 1.32f;
        float top = y + size * .16f;
        mid = top + size * .5f;
        try
        {
            Shape(origin ? "IconOrigin" : depth == 0 ? "Route" : "IconChild",
                inset, y, span, height, origin ? SourceTint : owned ? Owned : Card);
            for (int i = 0; i <= parts.Length; ++i)
            {
                bool result = i == parts.Length;
                string id = result ? product : parts[i];
                float x = left + step * i;
                if (i != 0) Operator(x + (size - step) * .5f, mid, size, result);
                bool repeat = !result && origin && committed.Contains(id) && live.Levels.GetValueOrDefault(product) == 0;
                if (!result && !repeat && live.Levels.GetValueOrDefault(id) > 0)
                    Shape("Held", x - size * .055f, top - size * .055f, size * 1.11f, size * 1.11f, HeldTint);
                var img = Box("Ingredient", x, top, size, size).gameObject.AddComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                live.Icons[id].ApplyIcon(img);
                if (result && dlc)
                    Shape("Expansion", x + .84f * size, top, .16f * size, .16f * size, PackMark);
                if (repeat)
                    Shape("NeededAgain", x + .17f * size, top + size * 1.045f, .66f * size, size * .086f, RepeatMark);
            }
            y += height + .105f * size;
            return true;
        }
        catch (Exception e)
        {
            for (int i = elements.Count - 1; i >= start; --i)
            {
                var node = elements[i];
                if (node != null) { node.SetActive(false); UnityEngine.Object.Destroy(node); }
                elements.RemoveAt(i);
            }
            Plugin.Warn("Skipped an unreadable icon recipe", e);
            return false;
        }
    }

    void RenderIcons(Live live, string selected, bool compact)
    {
        if (measure != null && measure.gameObject.activeSelf) measure.gameObject.SetActive(false);
        ResetLayout(compact);
        var branches = live.Table.Tree(selected, live.Levels);
        if (compact && live.Fused.Contains(selected)) branches.Clear();
        float basis = Math.Min(fs * (compact ? 1.30f : 1.78f), width * .17f);
        float stroke = basis * .054f;
        float Inset(int depth) => Math.Min(width * .32f, depth * basis * .68f);

        void OriginsOf(List<Origin> origins, int depth, IReadOnlySet<string> used)
        {
            float before = y;
            foreach (var origin in origins)
            {
                var formula = origin.Formula;
                if (Equation(live, formula.Parts, formula.Result, formula.Dlc, depth, basis,
                    false, used, out _)) OriginsOf(origin.Inputs, depth + 1, used);
            }
            if (y > before)
                Shape("SourceRule", Inset(depth) - basis * .18f, before, stroke, y - before - .06f * basis, SourceEdge);
        }

        void Draw(List<Branch> list, string current, int depth)
        {
            float before = y, last = before;
            float edge = Inset(depth) - basis * .39f;
            foreach (var branch in list)
            {
                var r = branch.Step;
                var parts = new[] { current }.Concat(r.Partners).ToArray();
                if (!Equation(live, parts, r.Result, r.Dlc, depth, basis, r.AllOwned, null, out var middle))
                    continue;
                if (depth > 0)
                {
                    last = middle;
                    Rail(edge, middle, basis * .33f, stroke);
                }
                OriginsOf(branch.Sources, depth + 1, branch.Committed);
                Draw(branch.Children, r.Result, depth + 1);
            }
            if (depth > 0 && last > before) Rail(edge, before, stroke, last - before + stroke);
        }

        Draw(branches, selected, 0);
        y = elements.Count > 0 ? y + fs * .30f : 0;
        CompleteLayout(compact, "icons");
    }
}
