using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

// CPU preview from the actual mask pixels and the final Unity UI transforms.
// Game sprites and other game artwork are deliberately not simulated.
internal static class Preview
{
    public static void Write(RectTransform root, string path, bool firstBranch = false)
    {
        const float scale = 2;
        const int margin = 22;
        var end = firstBranch ? -((RectTransform)root.Children.Where(t => t.gameObject.Name == "Route").Skip(1).First()).anchoredPosition.y : root.rect.height;
        int w = (int)Math.Ceiling(root.rect.width * scale) + margin * 2, h = (int)Math.Ceiling(end * scale) + margin * 2;
        int stride = w * 3 + 1;
        var data = new byte[stride * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * stride + 1 + x * 3;
                data[i] = 64; data[i + 1] = 34; data[i + 2] = 65;
            }
        foreach (var node in root.Children.Where(r => r.gameObject.activeSelf).SelectMany(r => r.gameObject.Name == "Lettering" ?
            (IEnumerable<Transform>)r.Children : new[] { r }))
        {
            if (!node.gameObject.activeSelf || node.GetComponent<Graphic>() is not { } view ||
               node.gameObject.Name == "PitGuide.Measure") continue;
            var t = (RectTransform)node;
            var left = margin + t.anchoredPosition.x * scale;
            var top = margin - t.anchoredPosition.y * scale;
            if (firstBranch && top >= margin + end * scale - .01f) continue;
            var width = t.sizeDelta.x * scale;
            var height = t.sizeDelta.y * scale;
            Color tint = view.color;
            var (tex, rect) = node.gameObject.Name == "Glyph" ? GlyphChecks.Region(view) : (null, default(Rect));
            for (int y = (int)Math.Round(top); y < Math.Round(top + height); y++)
                for (int x = (int)Math.Round(left); x < Math.Round(left + width); x++)
                {
                    float a = tint.a;
                    if (view is Image { IconId: not null } icon)
                    {
                        // Neutral circular placeholders show icon bounds without game art.
                        float u = 2 * (x - left + .5f) / width - 1, v = 2 * (y - top + .5f) / height - 1;
                        float r = MathF.Sqrt(u * u + v * v);
                        if (r > .93f) continue;
                        var colors = new[] {new Color(.34f,.86f,.97f,1), new Color(.97f,.65f,.38f,1),
                            new Color(.90f,.46f,.62f,1), new Color(.54f,.85f,.54f,1), new Color(.65f,.56f,.93f,1),
                            new Color(1,.88f,.43f,1), new Color(1,.34f,.3f,1), new Color(.32f,.54f,1,1)};
                        var baseColor = colors[icon.IconId switch
                        {
                            "Burn" or "Venom" => 2,
                            "Time" => 4,
                            "Freeze" or "Storm" => 0,
                            "Water" => 7,
                            "Lightning" => 5,
                            "Armageddon" => 6,
                            "Poison" or "Wind" => 3,
                            "Inferno" => 1,
                            _ => icon.IconId.Sum(c => (int)c) % colors.Length
                        }];
                        float light = Math.Clamp(.83f - .23f * (u + v), .4f, 1f);
                        tint = r > .8f ? baseColor : new Color(baseColor.r * light, baseColor.g * light, baseColor.b * light, 1);
                        if ((u + .31f) * (u + .31f) + (v + .35f) * (v + .35f) < .026f) tint = new Color(1, 1, 1, 1);
                        a = 1;
                    }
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
