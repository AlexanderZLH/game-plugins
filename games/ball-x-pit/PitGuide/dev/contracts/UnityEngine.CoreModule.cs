// Minimal compile-time declarations. Never install these assemblies in the game.
using System;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
[assembly: System.Reflection.AssemblyVersion("0.0.0.0")]
namespace UnityEngine;
public class Object : Il2CppObjectBase {
 public Object(IntPtr p):base(p){}
 public string name=>throw null;
 public static bool operator ==(Object a,Object b)=>throw null;
 public static bool operator !=(Object a,Object b)=>throw null;
 public override int GetHashCode()=>throw null;
 public override bool Equals(object o)=>throw null;
 public static void Destroy(Object o)=>throw null;
}
public class GameObject : Object {
 public GameObject(string name):base(default){}
 public T AddComponent<T>()=>throw null;
 public bool activeInHierarchy => throw null;
 public bool activeSelf => throw null;
 public void SetActive(bool enabled)=>throw null;
 public int layer {get;set;}
}
public class Component : Object {
 public Component(IntPtr p=default):base(p){}
 public GameObject gameObject=>throw null;
 public Transform transform=>throw null;
 public T GetComponent<T>()=>throw null;
 public T GetComponentInChildren<T>(bool inc)=>throw null;
 public Il2CppArrayBase<T> GetComponentsInChildren<T>(bool inc)=>throw null;
}
public class MonoBehaviour : Component { public MonoBehaviour(IntPtr p=default):base(p){} }
public class Transform : Component {
 public Transform parent=>throw null;
 public void SetParent(Transform t,bool keep)=>throw null;
 public void SetAsLastSibling()=>throw null;
 public int GetSiblingIndex()=>throw null;
 public int childCount=>throw null;
}
public class RectTransform : Transform {
 public Rect rect=>throw null;
 public Vector2 sizeDelta{get;set;}
 public Vector2 anchorMin {get;set;}
 public Vector2 anchorMax {get;set;}
 public Vector2 pivot {get;set;}
 public Vector2 anchoredPosition {get;set;}
}
public class Material:Object { public Material():base(default){} }
public class Sprite:Object { public Sprite():base(default){} }
public class Texture2D:Object {
 public Texture2D(int w,int h):base(default){}
 public void Apply()=>throw null;
 public void SetPixel(int x,int y,Color color)=>throw null;
}
public struct Rect { public Rect(float x,float y,float w,float h){}  public float width=>throw null;public float height=>throw null; }
public struct Color { public Color(float r,float g,float b,float a){} public static Color white=>throw null; }
public struct Vector2 { public float x,y; public Vector2(float x,float y){this.x=x;this.y=y;} }
public static class Time {public static float unscaledDeltaTime=>throw null;}
