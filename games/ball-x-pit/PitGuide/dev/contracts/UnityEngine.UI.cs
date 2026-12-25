[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
namespace UnityEngine.UI;
public class Graphic:MonoBehaviour { public Color color{get;set;} public bool raycastTarget{get;set;} }
public class Image:Graphic { public Sprite sprite{get;set;} public bool preserveAspect{get;set;} }
public class LayoutElement:MonoBehaviour {
 public float minHeight{get;set;}
 public float preferredHeight{get;set;}
 public float flexibleWidth{get;set;}
}
public class Scrollbar:MonoBehaviour {}
public class VerticalLayoutGroup:MonoBehaviour {}
public class ScrollRect:MonoBehaviour {
 public RectTransform content=>throw null;
 public RectTransform viewport=>throw null;
 public bool vertical {get;set;}
 public float verticalNormalizedPosition{get;set;}
 public Scrollbar verticalScrollbar=>throw null;
}
public class LayoutRebuilder { public static void ForceRebuildLayoutImmediate(RectTransform rt)=>throw null; }
