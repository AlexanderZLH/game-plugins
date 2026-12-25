using UnityEngine;
using UnityEngine.UI;

namespace PitGuide;

// Reuse the glyph objects for every selection. One texture and one contiguous
// group of Images lets the Canvas batch the lettering above the icons/rails.
internal sealed class InkLayer
{
    readonly RectTransform layer;
    readonly GlyphSheet sheet;
    readonly List<(RectTransform Rect, Graphic View)> pool = new();
    int next;
    internal readonly Lettering Face;

    public InkLayer(RectTransform host, GlyphSheet sheet)
    {
        this.sheet = sheet;
        Face = sheet.Face;
        layer = Panel.Child("Lettering", host);
        layer.anchoredPosition = new Vector2(0, 0);
    }

    internal void Start()
    {
        layer.gameObject.SetActive(false);
        next = 0;
    }

    internal void Draw(Lettering.Layout layout, float x, float top, float height)
    {
        float baseline = top + (height - layout.Height) * .5f;
        foreach (var letter in layout.Ink)
        {
            if (pool.Count == next)
            {
                var rect = Panel.Child("Glyph", layer);
                var view = sheet.New(rect.gameObject);
                view.raycastTarget = false;
                pool.Add((rect, view));
            }
            var (rt, image) = pool[next++];
            if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);
            image.color = letter.Tint;
            sheet.Set(image, letter.Code);
            rt.sizeDelta = new Vector2(letter.Size * Lettering.W / Lettering.Em, letter.Size * Lettering.H / Lettering.Em);
            rt.anchoredPosition = new Vector2(x + letter.X, -(baseline + letter.Y));
        }
    }

    internal void Finish(float width, float height)
    {
        for (int i = next; i < pool.Count; ++i)
            if (pool[i].Rect.gameObject.activeSelf) pool[i].Rect.gameObject.SetActive(false);
        layer.sizeDelta = new Vector2(width, height);
        layer.SetAsLastSibling();
        layer.gameObject.SetActive(true);
    }

    internal void Remove()
    {
        layer.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(layer.gameObject);
    }
}
