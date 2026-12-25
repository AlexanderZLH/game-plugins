using UnityEngine;
using UnityEngine.UI;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
[assembly: System.Reflection.AssemblyVersion("0.0.0.0")]
public enum HeroType {}
public enum PassiveType {}
public class PassiveInfo:UpgradeInfo { public PassiveType Type=>throw null; }
public class PassiveInst:UpgradeInst<PassiveInfo> {public PassiveType Type=>throw null;}
public class UpgradeInfo:UnityEngine.Object {
 public UpgradeInfo():base(default){}
 public string Name=>throw null;
 public string Slug=>throw null;
 public bool IsInGame=>throw null;
 public int DLCVersion=>throw null;
 public Il2CppReferenceArray<Il2CppReferenceArray<UpgradeInfo>> MergeComponents=>throw null;
 public void ApplyIcon(Image img)=>throw null;
}
public class HeroInfo:UpgradeInfo { public HeroType Type=>throw null; }
public class UpgradeInst<T> {
 public int Lvl=>throw null;
 public Il2CppSystem.Collections.Generic.List<HeroType> CombinedHeroes=>throw null;
}
public class HeroInst:UpgradeInst<HeroInfo> {public HeroType Type=>throw null;}
public class UpgradeMgr:MonoBehaviour {
 public static UpgradeMgr I=>throw null;
 public PassiveInst GetPassive(PassiveType t)=>throw null;
 public HeroInst GetHero(HeroType t)=>throw null;
}
public class InfoDB:MonoBehaviour {
 public static InfoDB I=>throw null;
 public Il2CppReferenceArray<PassiveInfo> Passives=>throw null;
 public Il2CppReferenceArray<HeroInfo> Heroes=>throw null;
}
public class LevelUpBtn:MonoBehaviour {
 public UpgradeInfo TgtInfo=>throw null;
 public int ChoiceIdx=>throw null;
}
public class SlidingPanel:MonoBehaviour {}
public enum LevelUpPage {kPickUpgrade=1}
public class LevelUpUI:MonoBehaviour {
 public static LevelUpUI I=>throw null;
 public LevelUpPage CurPage=>throw null;
 public SlidingPanel PanelSelectionDetails=>throw null;
 public I2.Loc.Localize LocDetailsDesc=>throw null;
 public ScrollRect ScrlDetails=>throw null;
}
public enum ControllerBtn {kRightStickVertical=23}
public enum InputType {kController=1}
public class InputMgr:MonoBehaviour {
 public static InputMgr I=>throw null;
 public float GetAxis(ControllerBtn b)=>throw null;
 public InputType LastControlType=>throw null;
}
public class EquipmentInfoPanel:MonoBehaviour {public RectTransform Wrapper=>throw null;}
namespace I2.Loc {public class Localize:MonoBehaviour {}}
