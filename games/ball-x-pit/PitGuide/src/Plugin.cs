using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace PitGuide;

[BepInPlugin("local.ballxpit.pitguide", "PitGuide", "1.3.0")]
public sealed class Plugin : BasePlugin
{
    internal static ManualLogSource LogSink;
    static readonly HashSet<string> warned = new();

    internal static void Warn(string where, Exception error)
    {
        if (warned.Add(where)) LogSink.LogWarning(where + " | " + error);
    }

    public override void Load()
    {
        LogSink = Log;
        AddComponent<GuideLoop>();
        int attached = 0;
        foreach (var patch in new[] {typeof(Focus),typeof(PickBall),typeof(PickUpgrade),
                 typeof(PickPassive),typeof(Closed),typeof(Equipment),typeof(EquippedPassive),
                 typeof(Baby),typeof(Character),typeof(EquipmentReset)})
        {
            try { Harmony.CreateAndPatchAll(patch, "local.ballxpit.pitguide." + patch.Name); attached++; }
            catch (Exception e) { Warn("Failed to bind " + patch.Name, e); }
        }
        Log.LogInfo("PitGuide 1.3.0 loaded. UI hooks = " + attached + "/10. Offline rows = " +
                    Book.Reference.Recipes.Count + " + " + Book.GearReference.Recipes.Count);
    }
}

// Resolve the highlighted button itself. Focus is also fired by controller navigation.
[HarmonyPatch(typeof(LevelUpUI), "HoverBtn")]
internal static class Focus
{
    [HarmonyPostfix]
    static void After(LevelUpBtn bItem)
    {
        try { if (bItem != null) Pick.Highlight(bItem); }
        catch (Exception e) { Plugin.Warn("Highlight", e); }
    }
}

[HarmonyPatch(typeof(LevelUpBtn), "SetHero")]
internal static class PickBall
{
    [HarmonyPostfix] static void After(LevelUpBtn __instance, int idx) => Pick.Offer(__instance, idx);
}
[HarmonyPatch(typeof(LevelUpBtn), "SetUpgrade")]
internal static class PickUpgrade
{
    [HarmonyPostfix] static void After(LevelUpBtn __instance, int idx) => Pick.Offer(__instance, idx);
}
[HarmonyPatch(typeof(LevelUpBtn), "SetPassive")]
internal static class PickPassive
{
    [HarmonyPostfix] static void After(LevelUpBtn __instance, int idx) => Pick.Offer(__instance, idx);
}
[HarmonyPatch(typeof(LevelUpUI), "Deactivate")]
internal static class Closed
{
    [HarmonyPostfix] static void After() => Pick.Clear();
}

public sealed class GuideLoop : MonoBehaviour
{
    public GuideLoop(IntPtr p) : base(p) { }
    void LateUpdate()
    {
        try { Pick.Tick(); }
        catch (Exception e) { Pick.Clear(); Plugin.Warn("Choice layout", e); }
        try { Details.Tick(); }
        catch (Exception e) { Plugin.Warn("Equipment layout", e); }
    }
}

internal static class Pick
{
    static LevelUpBtn current;
    static Live balls, gear;
    static Panel panel;
    static string rendered;
    static bool dirty, drawing, firstLog;
    static int choice = -1;
    static ScrollRect enabledScroll;
    static Scrollbar shownBar;
    static int positionFrames;
    static void RestoreScroll()
    {
        if (shownBar != null) shownBar.gameObject.SetActive(false);
        if (enabledScroll != null) enabledScroll.vertical = false;
        shownBar = null;
        enabledScroll = null;
        positionFrames = 0;
    }
    static void Hide()
    {
        panel?.Hide();
        RestoreScroll();
    }

    internal static void Highlight(LevelUpBtn button)
    {
        var index = button.ChoiceIdx;
        if (index == choice && current == button) return;
        current = button;
        choice = index;
        dirty = true;
    }
    internal static void Offer(LevelUpBtn button, int index)
    {
        try
        {
            // The first slot is rebuilt on rerolls and when another point is spent.
            if (index == 0) { balls = gear = null; choice = -1; current = null; rendered = null; dirty = true; }
            if (choice < 0 || choice == index) { current = button; choice = index; dirty = true; }
        }
        catch (Exception e) { Plugin.Warn("Offer event", e); }
    }
    internal static void Clear()
    {
        current = null; choice = -1; balls = gear = null; dirty = false; drawing = false; rendered = null;
        try { Hide(); } catch (Exception e) { panel = null; Plugin.Warn("Hide panel", e); }
    }

    internal static void Tick()
    {
        if (current == null && !drawing) return;
        var ui = LevelUpUI.I;
        if (ui == null || current == null || !ui.gameObject.activeInHierarchy ||
            ui.CurPage != LevelUpPage.kPickUpgrade)
        {
            if (drawing) { Hide(); drawing = false; rendered = null; dirty = true; }
            return;
        }
        if (!drawing && !dirty) return;
        var scroll = ui.ScrlDetails;
        if (scroll == null || scroll.content == null || scroll.viewport == null) return;
        var content = scroll.content;
        if (drawing && (balls?.DatabaseReady() == true || gear?.DatabaseReady() == true))
        {
            balls = gear = null;
            rendered = null;
            dirty = true;
        }
        bool refresh = drawing && panel != null && panel.Attached(content) && panel.FontRefreshDue();
        if (dirty || refresh || panel == null || !panel.Attached(content) || panel.WidthChanged)
        {
            var info = current.TgtInfo;
            var isGear = info != null && info.TryCast<PassiveInfo>() != null;
            if (info == null || (!isGear && info.TryCast<HeroInfo>() == null))
            {
                dirty = false; drawing = false; rendered = null; Hide(); return;
            }
            var source = ui.LocDetailsDesc == null ? null : ui.LocDetailsDesc.GetComponent<TMPro.TextMeshProUGUI>();
            if (source == null && ui.PanelSelectionDetails != null)
                source = ui.PanelSelectionDetails.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)
                    .FirstOrDefault(GameFonts.Original);
            if (content.rect.width < 32) return;
            var live = isGear ? (gear ??= new Live(true)) : (balls ??= new Live());
            var key = live.Id(info);
            // The selected card is itself a valid icon source even when the
            // full game database is unavailable and the recipes are offline.
            live.Icons.TryAdd(key, info);
            var stamp = (isGear ? "gear/" : "ball/") + key;
            if (panel == null || !panel.Attached(content))
            {
                panel?.Remove();
                panel = new Panel(content, source, ui);
                rendered = null;
            }
            else panel.Bind(source, ui);
            if (rendered != stamp || panel.WidthChanged || !drawing || refresh)
            {
                panel.Build(live, key, false);
                if (!firstLog) { Plugin.LogSink.LogInfo("Choice panel attached."); firstLog = true; }
                LayoutRebuilder.ForceRebuildLayoutImmediate(content);
                if (rendered != stamp) positionFrames = 2;
                rendered = stamp;
            }
            drawing = true; dirty = false;
        }
        panel.KeepLast();
        float overflow = content.rect.height - scroll.viewport.rect.height;
        if (overflow <= 1f)
        {
            if (scroll.vertical && positionFrames > 0) scroll.verticalNormalizedPosition = 1f;
            RestoreScroll();
            return;
        }
        if (!scroll.vertical) { scroll.vertical = true; enabledScroll = scroll; }
        var bar = scroll.verticalScrollbar;
        if (bar != null && !bar.gameObject.activeSelf) { bar.gameObject.SetActive(true); shownBar = bar; }
        if (positionFrames > 0)
        {
            positionFrames--;
            scroll.verticalNormalizedPosition = panel.StartingPosition(overflow, scroll.viewport.rect.height);
        }
        try
        {
            var im = InputMgr.I;
            if (im == null || im.LastControlType != InputType.kController) return;
            var axis = im.GetAxis(ControllerBtn.kRightStickVertical);
            if (Math.Abs(axis) > .24f)
            {
                positionFrames = 0;
                scroll.verticalNormalizedPosition = Math.Clamp(scroll.verticalNormalizedPosition +
                    axis * Time.unscaledDeltaTime * panel.RowHeight * 6.5f / overflow, 0f, 1f);
            }
        }
        catch (Exception e) { Plugin.Warn("Right stick unavailable", e); }
    }
}

// Optional in-run equipment tooltips. Fixed-size result cards are left untouched.
[HarmonyPatch(typeof(EquipmentInfoPanel), "SetHero")]
internal static class Equipment
{
    [HarmonyPostfix] static void After(EquipmentInfoPanel __instance, HeroInst h) => Details.Show(__instance, h);
}
[HarmonyPatch(typeof(EquipmentInfoPanel), "SetPassive")]
internal static class EquippedPassive
{
    [HarmonyPostfix] static void After(EquipmentInfoPanel __instance, PassiveInst p) => Details.Show(__instance, null, p);
}
[HarmonyPatch(typeof(EquipmentInfoPanel), "SetBaby")]
internal static class Baby
{
    [HarmonyPrefix] static void Before(EquipmentInfoPanel __instance) => Details.Show(__instance, null);
}
[HarmonyPatch(typeof(EquipmentInfoPanel), "SetChar")]
internal static class Character
{
    [HarmonyPrefix] static void Before(EquipmentInfoPanel __instance) => Details.Show(__instance, null);
}
[HarmonyPatch(typeof(EquipmentInfoPanel), "SetUpgrade")]
internal static class EquipmentReset
{
    [HarmonyPrefix] static void Before(EquipmentInfoPanel __instance) => Details.Show(__instance, null);
}

internal static class Details
{
    sealed class Target
    {
        internal EquipmentInfoPanel Owner;
        internal HeroType Type;
        internal PassiveType Passive;
        internal bool IsGear;
        internal Panel Block;
        internal Live Snapshot;
        internal bool Active, Dirty;
    }
    static readonly Dictionary<IntPtr, Target> targets = new();

    internal static void Show(EquipmentInfoPanel owner, HeroInst hero, PassiveInst passive = null)
    {
        try
        {
            if (owner == null) return;
            if (!targets.TryGetValue(owner.Pointer, out var t))
            {
                if (hero == null && passive == null) return;
                targets[owner.Pointer] = t = new Target { Owner = owner };
            }
            t.Snapshot = null; t.Dirty = true;
            t.IsGear = passive != null;
            t.Active = hero != null || t.IsGear;
            if (passive != null) t.Passive = passive.Type;
            if (hero != null) t.Type = hero.Type;
        }
        catch (Exception e) { Plugin.Warn("Inspect equipment", e); }
    }

    internal static void Tick()
    {
        IntPtr? expired = null;
        foreach (var (ptr, t) in targets)
        {
            if (t.Owner == null) { expired = ptr; continue; }
            if (!t.Active)
            {
                if (t.Dirty) { t.Dirty = false; t.Block?.Hide(); }
                continue;
            }
            if (!t.Owner.gameObject.activeInHierarchy)
            {
                if (!t.Dirty) { t.Block?.Hide(); t.Snapshot = null; t.Dirty = true; }
                continue;
            }
            if (t.Snapshot?.DatabaseReady() == true) { t.Snapshot = null; t.Dirty = true; }
            if (!t.Dirty && (t.Block == null || (!t.Block.WidthChanged && !t.Block.FontRefreshDue()))) continue;
            var parent = t.Owner.Wrapper;
            if (parent == null) parent = t.Owner.transform.TryCast<RectTransform>();
            if (parent == null || parent.GetComponent<VerticalLayoutGroup>() == null)
            {
                t.Dirty = false; t.Block?.Hide(); continue;
            }
            if (parent.rect.width < 32f) continue;
            t.Dirty = false;
            var live = t.Snapshot ??= new Live(t.IsGear);
            string id;
            if (t.IsGear ? !live.PassiveKeys.TryGetValue(t.Passive, out id)
                         : !live.Keys.TryGetValue(t.Type, out id)) { t.Block?.Hide(); continue; }
            var src = t.Owner.transform.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true)
                .Where(GameFonts.Original).OrderBy(x => Math.Abs(x.fontSize - 16f)).FirstOrDefault();
            if (t.Block == null || !t.Block.Attached(parent))
            {
                t.Block?.Remove();
                t.Block = new Panel(parent, src, t.Owner);
            }
            else t.Block.Bind(src, t.Owner);
            t.Block.Build(live, id, true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(parent);
        }
        if (expired.HasValue) targets.Remove(expired.Value);
    }
}
