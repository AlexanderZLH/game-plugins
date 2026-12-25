using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// CPU preview from the actual mask pixels and the final Unity UI transforms.
// Game sprites and other game artwork are deliberately not simulated.
internal static class Preview
{
    public static void Write(RectTransform root, string path)
    {
        const float scale = 2;
        const int margin = 22;
        int w = (int)Math.Ceiling(root.rect.width * scale) + margin * 2, h = (int)Math.Ceiling(root.rect.height * scale) + margin * 2;
        int stride = w * 3 + 1;
        var data = new byte[stride * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * stride + 1 + x * 3;
                data[i] = 64; data[i + 1] = 34; data[i + 2] = 65;
            }
        foreach (var node in root.Children.SelectMany(r => r.gameObject.Name == "Lettering" ?
            (IEnumerable<Transform>)r.Children : new[] { r }))
        {
            if (!node.gameObject.activeSelf || node.GetComponent<Graphic>() is not { } view ||
               node.gameObject.Name == "Ingredient") continue;
            var t = (RectTransform)node;
            var left = margin + t.anchoredPosition.x * scale;
            var top = margin - t.anchoredPosition.y * scale;
            var width = t.sizeDelta.x * scale;
            var height = t.sizeDelta.y * scale;
            Color tint = view.color;
            var (tex, rect) = node.gameObject.Name == "Glyph" ? GlyphChecks.Region(view) : (null, default(Rect));
            for (int y = (int)Math.Round(top); y < Math.Round(top + height); y++)
                for (int x = (int)Math.Round(left); x < Math.Round(left + width); x++)
                {
                    float a = tint.a;
                    if (tex != null)
                    {
                        float u = (x + .5f - left) / width * rect.width + rect.x - .5f;
                        float v = (1 - (y + .5f - top) / height) * rect.height + rect.y - .5f;
                        int x0 = (int)u, y0 = (int)v;
                        u -= x0; v -= y0;
                        var k = y0 * tex.Width + x0;
                        a *= ((tex.Mask[k] * (1 - u) + tex.Mask[k + 1] * u) * (1 - v)
                            + (tex.Mask[k + tex.Width] * (1 - u) + tex.Mask[k + tex.Width + 1] * u) * v) / 255;
                    }
                    int i = y * stride + 1 + x * 3;
                    byte Blend(int n, float c) => (byte)Math.Round(data[i + n] * (1 - a) + c * 255 * a);
                    data[i] = Blend(0, tint.r); data[i + 1] = Blend(1, tint.g); data[i + 2] = Blend(2, tint.b);
                }
        }
        using var file = File.Create(path);
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        void Number(uint n)
        {
            Span<byte> b = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(b, n);
            file.Write(b);
        }
        void Chunk(string name, byte[] payload)
        {
            Number((uint)payload.Length);
            var tag = Encoding.ASCII.GetBytes(name);
            file.Write(tag);
            file.Write(payload);
            uint crc = 0xffffffff;
            foreach (byte b in tag.Concat(payload))
            {
                crc ^= b;
                for (int i = 0; i < 8; i++) crc = (crc >> 1) ^ ((crc & 1) == 1 ? 0xedb88320u : 0);
            }
            Number(~crc);
        }
        byte[] info = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(info, w);
        BinaryPrimitives.WriteInt32BigEndian(info.AsSpan(4), h);
        info[8] = 8; info[9] = 2;
        Chunk("IHDR", info);
        using var z = new MemoryStream();
        using (var encoder = new ZLibStream(z, CompressionLevel.Fastest, true)) encoder.Write(data);
        Chunk("IDAT", z.ToArray());
        Chunk("IEND", Array.Empty<byte>());
    }
}
