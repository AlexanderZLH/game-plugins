// In-memory test doubles. These DO NOT exercise native Unity, Harmony patching or Proton.
using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace BepInEx
{
    public class BepInPlugin(string id, string name, string version) : Attribute { public string Id => id + name + version; }
}
namespace BepInEx.Logging
{
    public class ManualLogSource
    {
        public void LogInfo(string s) => Console.WriteLine(s);
        public void LogWarning(string s) => Console.WriteLine(s);
    }
}
namespace BepInEx.Unity.IL2CPP
{
    public abstract class BasePlugin
    {
        public BepInEx.Logging.ManualLogSource Log = new();
        public abstract void Load();
        protected void AddComponent<T>() { }
    }
}
namespace HarmonyLib
{
    public class HarmonyPatch(Type type, string name) : Attribute { public string Target => type.Name + name; }
    public class HarmonyPostfix : Attribute { }
    public class HarmonyPrefix : Attribute { }
    public class Harmony { public static void CreateAndPatchAll(Type type, string id) { } }
}
namespace UnityEngine
{
    public class Object
    {
        public string name { get; set; } = "test";
        public static void Destroy(Texture2D texture) { }
        public static void Destroy(GameObject go) => go.Nodes.OfType<Transform>().First().SetParent(null, false);
    }
    public class GameObject(string label) : Object
    {
        public new string name = label;
        public string Name => name;
        public bool activeSelf = true;
        public bool activeInHierarchy => activeSelf;
        public void SetActive(bool active) => activeSelf = active;
        public int layer;
        public readonly List<Component> Nodes = new();
        public T AddComponent<T>() where T : Component, new()
        {
            var c = new T { gameObject = this }; Nodes.Add(c); return c;
        }
    }
    public class Component : Object
    {
        static int count;
        public IntPtr Pointer = ++count;
        public T TryCast<T>() where T : class => this as T;
        public GameObject gameObject;
        public Transform transform => gameObject.Nodes.OfType<Transform>().First();
        public T GetComponent<T>() => gameObject.Nodes.OfType<T>().FirstOrDefault();
        public T GetComponentInChildren<T>(bool b) => GetComponentsInChildren<T>(b).FirstOrDefault();
        public T[] GetComponentsInChildren<T>(bool b) => gameObject.Nodes.OfType<T>()
            .Concat((transform?.Children ?? new List<Transform>()).SelectMany(c => c.GetComponentsInChildren<T>(b))).ToArray();
    }
    public class MonoBehaviour : Component { public MonoBehaviour(IntPtr p = default) { } }
    public class Transform : Component
    {
        public Transform parent;
        public readonly List<Transform> Children = new();
        public int childCount => Children.Count;
        public int GetSiblingIndex() => parent.Children.IndexOf(this);
        public void SetParent(Transform p, bool world)
        {
            parent?.Children.Remove(this); parent = p; parent?.Children.Add(this);
        }
        public void SetAsLastSibling() => SetParent(parent, false);
    }
    public class RectTransform : Transform
    {
        public Vector2 anchorMin, anchorMax, anchoredPosition, pivot, sizeDelta;
        public Rect rect => new(sizeDelta.x, sizeDelta.y);
    }
    public record struct Rect(float x, float y, float width, float height)
    {
        public Rect(float w, float h) : this(0, 0, w, h) { }
    }

    public class Texture2D(int width, int height) : Object
    {
        public readonly int Width = width, Height = height;
        public readonly byte[] Mask = new byte[width * height];
        public static int Uploads;
        public static bool FailBulk, FailArray;
        public void LoadRawTextureData(byte[] data)
        {
            if (FailArray) throw new NotSupportedException("simulated missing array API");
            for (int i = 0; i < Mask.Length; i++) Mask[i] = data[4 * i + 3];
        }
        public void LoadRawTextureData(IntPtr addr, int bytes)
        {
            if (FailBulk) throw new NotSupportedException("simulated missing texture upload");
            var expected = 0;
            for (int w = Width, h = Height; ; w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
            {
                expected += w * h * 4;
                if (w == 1 && h == 1) break;
            }
            if (bytes != expected) throw new Exception("Mipmap byte size");
            var tmp = new byte[bytes];
            System.Runtime.InteropServices.Marshal.Copy(addr, tmp, 0, bytes);
            for (int i = 0; i < Mask.Length; i++)
            {
                if (tmp[4 * i] != 255 || tmp[4 * i + 1] != 255 || tmp[4 * i + 2] != 255) throw new Exception("Wrong texture channel");
                Mask[i] = tmp[4 * i + 3];
            }
        }
        public void SetPixel(int x, int y, Color c) => Mask[y * Width + x] = (byte)Math.Round(c.a * 255);
        public void Apply() => Uploads++;
    }
    public enum SpriteMeshType { FullRect, Tight }
    public class Sprite : Object
    {
        public Rect Source;
        public Texture2D Sheet;
        public static bool Strip;
        public static int Created;
        public static Sprite Create(Texture2D texture, Rect rect, Vector2 pivot, float ppu, uint border, SpriteMeshType type)
        {
            if (Strip) throw new NotSupportedException("simulated stripped sprite API");
            if (type != SpriteMeshType.FullRect || border != 0 || ppu != 100) throw new Exception("sprite factory parameters");
            Created++;
            return new() { Source = rect, Sheet = texture };
        }
    }
    public record struct Vector2(float x, float y);
    public record struct Color(float r, float g, float b, float a);
    public static class Resources
    {
        public static object[] Assets = Array.Empty<object>();
        public static T[] FindObjectsOfTypeAll<T>() => Assets.OfType<T>().ToArray();
    }
    public class Material { }
    public static class Time { public static float unscaledDeltaTime = 1f / 60; }
}
namespace UnityEngine.UI
{
    public class Graphic : Component { public Color color; public bool raycastTarget; }
    public class Image : Graphic { public bool preserveAspect; public Sprite sprite; public string IconId; }
    public class RawImage : Graphic
    {
        public static bool Strip;
        public Texture2D texture { get; set; }
        Rect uv;
        public Rect uvRect { get => uv; set => uv = Strip ? throw new NotSupportedException("no UV") : value; }
    }
    public class LayoutElement : Component { public float minHeight, preferredHeight, flexibleWidth; }
    public class VerticalLayoutGroup : Component { }
    public class Scrollbar : Component { }
    public class ScrollRect : Component
    {
        public RectTransform content, viewport;
        public bool vertical;
        public float verticalNormalizedPosition = 1;
        public Scrollbar verticalScrollbar;
    }
    public class LayoutRebuilder
    {
        public static void ForceRebuildLayoutImmediate(RectTransform rect)
        {
            float h = rect.Children.Where(c => c.gameObject.activeSelf)
                .Sum(c => c.GetComponent<LayoutElement>()?.preferredHeight ?? 0f);
            rect.sizeDelta = new(rect.sizeDelta.x, 124 + h);
        }
    }
}
namespace TMPro
{
    public class TMP_FontAsset : UnityEngine.Object
    {
        public Func<char, bool> Can = c => c < 128;
        public Func<char, bool> Reports;
        public bool HasCharacter(int c) => (Reports ?? Can)((char)c);
        public Material material = new();
        public TMP_FontAsset Fallback;
        public char Replacement = '?';
        public bool KeepInput;
        public bool SameGlyph;
        public bool HideGlyph;
        public bool StripMesh;
    }
    public sealed class TestArray<T>(T[] entries)
    {
        public int Length => entries.Length;
        public T this[int i] => entries[i];
    }
    public class Element { public uint m_Unicode; public uint glyphIndex; }
    public class LetterInfo
    {
        public char character { get; set; }
        public TMP_FontAsset fontAsset { get; set; }
        public Element textElement;
        public bool isVisible = true;
    }
    public class MeshInfo
    {
        public int characterCount;
        public TestArray<LetterInfo> characterInfo { get; set; }
    }

    public enum TextAlignmentOptions { TopLeft, Left, Center }
    public class TextMeshProUGUI : Graphic
    {
        public string text;
        public float fontSize = 16;
        public TMP_FontAsset font = new();
        public Material fontSharedMaterial = new();
        public MeshInfo textInfo { get; set; }
        public static int Probes;
        public void ForceMeshUpdate(bool ignore, bool parse)
        {
            if (font.StripMesh) throw new NotSupportedException();
            Probes++;
            textInfo = Mesh(text);
        }
        public MeshInfo Mesh(string line)
        {
            var shapes = line.Select(c =>
            {
                var use = font.Can(c) || font.Fallback == null ? font : font.Fallback;
                var resolved = use.Can(c) ? c : use.Replacement;
                return new LetterInfo
                {
                    character = use.KeepInput ? c : resolved,
                    fontAsset = use,
                    textElement = new Element { m_Unicode = resolved, glyphIndex = use.SameGlyph ? 63u : resolved },
                    isVisible = !use.HideGlyph && !char.IsWhiteSpace(resolved)
                };
            }).ToArray();
            return new MeshInfo { characterCount = shapes.Length, characterInfo = new(shapes) };
        }
        public TextAlignmentOptions alignment;
        public bool enableWordWrapping, richText;
        public Vector2 GetPreferredValues(string line, float w = float.MaxValue, float h = 0)
        {
            var s = System.Text.RegularExpressions.Regex.Replace(line, "<[^<>]*>", "");
            float len = s.Sum(c => c > 127 ? 1 : .55f) * fontSize;
            return new(Math.Min(w, len), Math.Max(1, (int)Math.Ceiling(len / w)) * fontSize * 1.25f);
        }
    }
}
public enum HeroType { }
public enum PassiveType { }
public class PassiveInfo : UpgradeInfo { public PassiveType Type; }
public class PassiveInst { public PassiveType Type; public int Lvl; }
public class UpgradeInfo
{
    public string Name, Slug;
    public UpgradeInfo[][] MergeComponents;
    public T TryCast<T>() where T : class => this as T;
    public void ApplyIcon(Image image) => image.IconId = Name;
}
public class HeroInfo : UpgradeInfo { public HeroType Type; }
public class HeroInst { public HeroType Type; public int Lvl; public List<HeroType> CombinedHeroes = new(); }
public class InfoDB { public static InfoDB I; public HeroInfo[] Heroes; public PassiveInfo[] Passives; }
public class UpgradeMgr
{
    public static UpgradeMgr I = new();
    public Dictionary<HeroType, HeroInst> Balls = new();
    public Dictionary<PassiveType, PassiveInst> Gear = new();
    public PassiveInst GetPassive(PassiveType type) => Gear.GetValueOrDefault(type);
    public HeroInst GetHero(HeroType t) => Balls.GetValueOrDefault(t);
}
public class LevelUpBtn { public UpgradeInfo TgtInfo; public int ChoiceIdx; }
public enum LevelUpPage { Other, kPickUpgrade }
public class LevelUpUI : Component
{
    public static LevelUpUI I;
    public LevelUpPage CurPage = LevelUpPage.kPickUpgrade;
    public Component PanelSelectionDetails, LocDetailsDesc;
    public ScrollRect ScrlDetails = new();
}
public enum ControllerBtn { kRightStickVertical }
public enum InputType { kController }
public class InputMgr
{
    public static InputMgr I = new();
    public InputType LastControlType;
    public float Axis;
    public float GetAxis(ControllerBtn b) => Axis;
}
public class EquipmentInfoPanel : Component { public RectTransform Wrapper; }
