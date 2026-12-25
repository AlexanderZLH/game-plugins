using System.Reflection;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.UI;
using static PitGuide.Lettering;

namespace PitGuide;

// All panels share one read-only sheet. Unity may unload it when changing
// scenes, so check Unity's native object lifetime as well as the CLR reference.
internal sealed class GlyphSheet
{
    const int Columns = 24, StepX = W + 8, StepY = H + 8;
    readonly Texture2D texture;
    readonly Dictionary<char, Rect> pixels = new(), uv = new();
    readonly Dictionary<char, Sprite> sprites = new();
    readonly MethodInfo addRaw;
    readonly PropertyInfo rawTexture, rawUv;
    readonly MethodInfo create;
    internal readonly Lettering Face;
    static GlyphSheet shared;
    static bool missingApi;

    internal static GlyphSheet Get()
    {
        if (missingApi) throw new NotSupportedException("Glyph UI APIs unavailable");
        try
        {
            if (shared == null || shared.texture == null) shared = new GlyphSheet();
            return shared;
        }
        catch (Exception e) when (e is TypeLoadException or MissingMemberException)
        {
            missingApi = true;
            throw;
        }
    }

    GlyphSheet()
    {
        Face = new Lettering();
        int width = Columns * StepX, height = ((Face.Map.Count + Columns - 1) / Columns) * StepY;
        int count = 0;
        // Texture2D(w,h) includes a mip chain. Reserve its exact size even
        // though Apply regenerates the smaller levels from the first one.
        for (int w = width, h = height; ; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
        {
            count += w * h;
            if (w == 1 && h == 1) break;
        }
        var rgba = new byte[count * 4];
        for (int i = 0; i < width * height * 4; i += 4)
            rgba[i] = rgba[i + 1] = rgba[i + 2] = 255;
        int index = 0;
        foreach (var glyph in Face.Map.Values)
        {
            int x = (index % Columns) * StepX + 4, y = (index / Columns) * StepY + 4;
            pixels.Add(glyph.Code, new Rect(x, y, W, H));
            uv.Add(glyph.Code, new Rect((float)x / width, (float)y / height, (float)W / width, (float)H / height));
            for (int j = 0; j < H; ++j)
                for (int i = 0; i < W; ++i)
                    rgba[4 * ((y + H - 1 - j) * width + x + i) + 3] = glyph.Alpha[j * W + i];
            index++;
        }
        texture = new Texture2D(width, height);
        try
        {
            var upload = Upload(texture, rgba, width, height);
            // IL2CPP may strip individual Sprite.Create overloads. Prefer
            // FullRect, but accept other versions with the same first 3 args.
            foreach (var method in typeof(Sprite).GetMethods(BindingFlags.Public | BindingFlags.Static)
                .Where(m => m.Name == "Create" && m.ReturnType == typeof(Sprite))
                .OrderBy(m => m.GetParameters().Length >= 6 ? 0 : 1).ThenBy(m => m.GetParameters().Length))
            {
                var p = method.GetParameters();
                if (p.Length < 3 || p.Length > 9 || p[0].ParameterType != typeof(Texture2D) ||
                    p[1].ParameterType != typeof(Rect) || p[2].ParameterType != typeof(Vector2)) continue;
                try
                {
                    create = method;
                    if (Tile('进') != null) break;
                }
                catch { /* Another overload may be available. */ }
                create = null;
            }
            if (create == null)
            {
                var raw = typeof(Image).Assembly.GetType("UnityEngine.UI.RawImage", true);
                rawTexture = raw.GetProperty("texture");
                rawUv = raw.GetProperty("uvRect");
                addRaw = typeof(GameObject).GetMethods().First(m => m.Name == "AddComponent"
                    && m.IsGenericMethodDefinition && m.GetParameters().Length == 0).MakeGenericMethod(raw);
                if (rawTexture?.CanWrite != true || rawUv?.CanWrite != true)
                    throw new MissingMethodException("Neither Sprite.Create nor RawImage is available.");
            }
            Plugin.LogSink.LogInfo("Embedded Chinese glyphs ready. Count = " + Face.Map.Count
                + (create == null ? " (RawImage, " : " (Sprite, ") + upload + ")");
        }
        catch { UnityEngine.Object.Destroy(texture); throw; }
    }

    static string Upload(Texture2D target, byte[] rgba, int width, int height)
    {
        string mode = null;
        var method = typeof(Texture2D).GetMethod("LoadRawTextureData", new[] { typeof(IntPtr), typeof(int) });
        if (method != null)
        {
            var pin = GCHandle.Alloc(rgba, GCHandleType.Pinned);
            try
            {
                method.Invoke(target, new object[] { pin.AddrOfPinnedObject(), rgba.Length });
                mode = "bulk";
            }
            catch (Exception ex) { Plugin.Warn("Pointer upload unavailable", ex); }
            finally { pin.Free(); }
        }
        if (mode == null)
        {
            // Some IL2CPP builds preserve only the managed array overload.
            foreach (var m in typeof(Texture2D).GetMethods().Where(m =>
                m.Name == "LoadRawTextureData" && !m.ContainsGenericParameters && m.GetParameters().Length == 1))
            {
                var input = m.GetParameters()[0].ParameterType;
                if (input != typeof(byte[]) && (!input.IsGenericType ||
                    input.GetGenericTypeDefinition().FullName != "Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray`1" ||
                    input.GetGenericArguments()[0] != typeof(byte))) continue;
                try
                {
                    object buffer = input == typeof(byte[]) ? rgba :
                        Activator.CreateInstance(input, new object[] { rgba });
                    m.Invoke(target, new[] { buffer });
                    mode = "array";
                    break;
                }
                catch (Exception e) { Plugin.Warn("Array upload unavailable", e); }
            }
        }
        if (mode == null)
        {
            mode = "pixels";
            // SetPixel is also used by the game's existing mod API. This
            // compatibility path runs just once, never on cursor movement.
            for (int j = 0; j < height; ++j)
                for (int i = 0; i < width; ++i)
                    target.SetPixel(i, j, new Color(1, 1, 1, rgba[4 * (j * width + i) + 3] / 255f));
        }
        target.Apply();
        return mode;
    }

    Sprite Tile(char c)
    {
        if (sprites.TryGetValue(c, out var sprite) && sprite != null) return sprite;
        var parameters = create.GetParameters();
        var args = new object[parameters.Length];
        args[0] = texture;
        args[1] = pixels[c];
        args[2] = new Vector2(.5f, .5f);
        if (args.Length > 3) args[3] = 100f;
        for (int i = 4; i < args.Length; ++i)
            if (parameters[i].ParameterType.IsValueType)
                args[i] = Activator.CreateInstance(parameters[i].ParameterType);
        sprite = (Sprite)create.Invoke(null, args);
        if (sprite == null) throw new InvalidOperationException("Empty glyph sprite");
        return sprites[c] = sprite;
    }

    internal Graphic New(GameObject obj)
    {
        if (create != null) return obj.AddComponent<Image>();
        var raw = (Graphic)addRaw.Invoke(obj, Array.Empty<object>());
        rawTexture.SetValue(raw, texture);
        return raw;
    }
    internal void Set(Graphic target, char c)
    {
        if (target is Image img) img.sprite = Tile(c);
        else rawUv.SetValue(target, uv[c]);
    }
}
