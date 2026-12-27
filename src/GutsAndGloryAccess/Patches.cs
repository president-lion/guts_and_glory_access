using System;
using System.Reflection;
using HarmonyLib;
using LapinerTools.uMyGUI;
using UnityEngine.UI;

namespace GutsAndGloryAccess;

/// <summary>
/// Harmony hooks. Each is applied on its own and logged, so one that fails to bind
/// (a signature the game does not have) is reported once and does not stop the others.
///   uMyGUI_PopupText.SetText(header, body)       popup text -> ScreenWatch.OnPopupText
///   uMyGUI_PopupButtons.ShowButton(name, action)  popup button shown -> select it
///   bl_SceneLoader.SetupUI(info)                  loading screen -> track name and description
/// </summary>
internal static class Patches
{
    public static void Apply(HarmonyLib.Harmony h)
    {
        Patch(h, typeof(uMyGUI_PopupText), "SetText", new[] { typeof(string), typeof(string) }, nameof(PopupTextPost));
        Patch(h, typeof(uMyGUI_PopupButtons), "ShowButton", new[] { typeof(string), typeof(Action) }, nameof(ShowButtonPost));
        Patch(h, typeof(bl_SceneLoader), "SetupUI", null, nameof(LoaderSetupPost));
        try
        {
            var hit = AccessTools.Method(typeof(ImpaleProjectile), "OnTriggerEnter");
            h.Patch(hit, prefix: new HarmonyMethod(typeof(Patches).GetMethod(nameof(BoltPre), BindingFlags.Static | BindingFlags.NonPublic)),
                postfix: new HarmonyMethod(typeof(Patches).GetMethod(nameof(BoltPost), BindingFlags.Static | BindingFlags.NonPublic)));
            Log.Info("Patches", "ImpaleProjectile.OnTriggerEnter hooked");
        }
        catch (Exception ex) { Log.Once("Patches.ImpaleProjectile", ex); }
    }

    // Bolt damage setting. ImpaleProjectile.OnTriggerEnter takes riderHealth straight away (10-20,
    // plus 100 for a head shot); RiderDismount checks riderHealth <= 0 later in its own Update, so
    // giving part of the loss back here is in time.
    private static void BoltPre(out float __state) { __state = RiderDismount.riderHealth; }

    private static void BoltPost(float __state)
    {
        try
        {
            var lost = __state - RiderDismount.riderHealth;
            if (lost > 0f && !RiderDismount.riderIsDismounted)
                RiderDismount.riderHealth = __state - lost * Settings.BoltDamage;
        }
        catch (Exception ex) { Log.Once("Patches.BoltPost", ex); }
    }

    private static void Patch(HarmonyLib.Harmony h, Type type, string method, Type[] args, string postfix)
    {
        try
        {
            var target = args != null ? AccessTools.Method(type, method, args) : AccessTools.Method(type, method);
            if (target == null) { Log.Warn("Patches", $"{type.Name}.{method} not found"); return; }
            h.Patch(target, postfix: new HarmonyMethod(typeof(Patches).GetMethod(postfix, BindingFlags.Static | BindingFlags.NonPublic)));
            Log.Info("Patches", $"{type.Name}.{method} hooked");
        }
        catch (Exception ex) { Log.Once("Patches." + type.Name + "." + method, ex); }
    }

    private static void PopupTextPost(string p_headerText, string p_bodyText)
    {
        try { ScreenWatch.OnPopupText(p_headerText, p_bodyText); }
        catch (Exception ex) { Log.Once("Patches.PopupText", ex); }
    }

    private static void ShowButtonPost(uMyGUI_PopupButtons __instance, string p_buttonName)
    {
        try { ScreenWatch.OnPopupButton(__instance, p_buttonName); }
        catch (Exception ex) { Log.Once("Patches.ShowButton", ex); }
    }

    private static void LoaderSetupPost(bl_SceneLoader __instance)
    {
        try
        {
            var tr = Traverse.Create(__instance);
            var name = tr.Field("SceneNameText").GetValue<Text>();
            var desc = tr.Field("DescriptionText").GetValue<Text>();
            ScreenWatch.OnLoaderSetup(name != null ? name.text : "", desc != null ? desc.text : "");
        }
        catch (Exception ex) { Log.Once("Patches.LoaderSetup", ex); }
    }
}
