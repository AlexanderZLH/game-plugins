using UnityEngine;
using UnityEngine.UI;
[assembly: System.Reflection.AssemblyVersion("0.0.0.0")]
namespace TMPro;
public enum TextAlignmentOptions {TopLeft=257,Top=258,Center=514,Left=513}
public class TMP_FontAsset:UnityEngine.Object { public TMP_FontAsset():base(default){} }
public class TMP_Text:Graphic {
 public TMP_FontAsset font{get;set;}
 public Material fontSharedMaterial{get;set;}
 public float fontSize{get;set;}
 public TextAlignmentOptions alignment{get;set;}
 public bool enableWordWrapping{get;set;}
 public bool richText{get;set;}
 public string text{get;set;}
 public UnityEngine.Vector2 GetPreferredValues(string text,float width,float height)=>throw null;
 public UnityEngine.Vector2 GetPreferredValues(string text)=>throw null;
}
public class TextMeshProUGUI:TMP_Text {}
