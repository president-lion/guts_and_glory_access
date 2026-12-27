using System;
using System.Collections.Generic;
using LapinerTools.uMyGUI;
using Rewired.UI.ControlMapper;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GutsAndGloryAccess;

/// <summary>
/// Things that appear on screen without moving the selection:
///   popups (uMyGUI_PopupText.SetText: header and body; the button is selected if nothing in the popup is)
///   the loading screen (bl_SceneLoader.SetupUI: track name and description)
///   Rewired control mapper windows (press a key to assign, conflicts, calibration)
///   in a race: the ready / go cue, the finish phrase, the respawn hint
/// Hooks are in Patches.cs; the rest is polled here.
/// </summary>
internal static class ScreenWatch
{
    private static float _queueUntil;
    private static VehicleMenu _vm;
    private static float _nextVmSearch, _nextWindowScan;
    private static string _lastCue = "";
    private static bool _victoryShown, _resetShown;
    private static GameObject _resetHint;
    private static readonly HashSet<int> _windowsSaid = new HashSet<int>();

    /// <summary>False just after a screen announcement, so the next menu item queues behind it.</summary>
    public static bool InterruptAllowed { get { return Time.unscaledTime >= _queueUntil; } }

    public static void OnSceneLoaded()
    {
        _vm = null;
        _nextVmSearch = 0;
        _lastCue = "";
        _victoryShown = _resetShown = false;
        _resetHint = null;
        _windowsSaid.Clear();
    }

    /// <summary>Speaks a screen announcement and lets the next item queue after it.</summary>
    public static void Announce(string text)
    {
        if (TextClean.Blank(text)) return;
        Speech.Say(text, true);
        _queueUntil = Time.unscaledTime + 0.6f;
        MenuReader.Forget();
        Log.Append("menu.log", "screen -> " + text);
    }

    // ---- hooks (Patches.cs) ---------------------------------------------------------------

    public static void OnPopupText(string header, string body)
    {
        var line = TextClean.Join(new[] { header, body });
        Announce(line);
    }

    /// <summary>uMyGUI shows a popup button but never selects it: without this a keyboard user
    /// cannot press OK. Selects it unless something in the popup already has the selection.</summary>
    public static void OnPopupButton(uMyGUI_PopupButtons popup, string buttonName)
    {
        if (popup == null || EventSystem.current == null) return;
        var cur = EventSystem.current.currentSelectedGameObject;
        if (cur != null && cur.activeInHierarchy && cur.transform.IsChildOf(popup.transform)) return;
        var btn = FindChild(popup.transform, buttonName);
        if (btn == null || !btn.gameObject.activeInHierarchy) return;
        EventSystem.current.SetSelectedGameObject(btn.gameObject);
        Log.Append("menu.log", "popup button selected " + UiText.PathOf(btn));
    }

    public static void OnLoaderSetup(string name, string description)
    {
        var line = string.Format(Strings.Loading, TextClean.Clean(name));
        if (Settings.Descriptions && !TextClean.Blank(description)) line += ". " + TextClean.Clean(description);
        Announce(line);
    }

    private static Transform FindChild(Transform t, string name)
    {
        if (t.name == name) return t;
        for (var i = 0; i < t.childCount; i++)
        {
            var f = FindChild(t.GetChild(i), name);
            if (f != null) return f;
        }
        return null;
    }

    // ---- polled ---------------------------------------------------------------------------

    public static void Tick()
    {
        var now = Time.unscaledTime;
        if (now >= _nextWindowScan)
        {
            _nextWindowScan = now + 0.3f;
            ControlMapperWindows();
        }
        Race(now);
    }

    private static void ControlMapperWindows()
    {
        if (UnityEngine.Object.FindObjectOfType<ControlMapper>() == null) { _windowsSaid.Clear(); return; }
        var live = new HashSet<int>();
        foreach (var w in UnityEngine.Object.FindObjectsOfType<Window>())
        {
            if (w == null || !w.gameObject.activeInHierarchy) continue;
            var id = w.GetInstanceID();
            live.Add(id);
            if (_windowsSaid.Contains(id)) continue;
            _windowsSaid.Add(id);
            var parts = new List<string>();
            if (w.titleText != null) parts.Add(w.titleText.text);
            if (w.contentText != null) foreach (var c in w.contentText) if (c != null && c.isActiveAndEnabled) parts.Add(c.text);
            Announce(TextClean.Join(parts));
        }
        _windowsSaid.IntersectWith(live);
    }

    private static void Race(float now)
    {
        if (_vm == null)
        {
            if (now < _nextVmSearch) return;
            _nextVmSearch = now + 1f;
            _vm = UnityEngine.Object.FindObjectOfType<VehicleMenu>();
            if (_vm == null) return;
            var pm = UnityEngine.Object.FindObjectOfType<GGPauseMenu>();
            _resetHint = pm != null ? pm.resetInstructions : null;
        }
        if (!Settings.RaceAnnouncements) return;

        // Ready? / Go! (VehicleMenu.TimerStart writes them into cueText, then a blank).
        var cue = _vm.cueText != null && _vm.cueText.isActiveAndEnabled ? (_vm.cueText.text ?? "").Trim() : "";
        if (cue != _lastCue)
        {
            _lastCue = cue;
            if (cue.Length > 0) Speech.Say(TextClean.Clean(cue));
        }

        var victory = _vm.victoryObject != null && _vm.victoryObject.activeInHierarchy;
        if (victory && !_victoryShown)
        {
            var phrase = _vm.victoryText != null ? _vm.victoryText.text : "";
            var time = _vm.timerText != null ? _vm.timerText.text : "";
            var best = _vm.fastestTimeText != null ? _vm.fastestTimeText.text : "";
            var parts = new List<string> { Strings.Finish, phrase };
            if (!TextClean.Blank(time)) parts.Add(string.Format(Strings.YourTime, TextClean.SpeakTime(time)));
            if (!TextClean.Blank(best) && !TextClean.IsZeroTime(best)) parts.Add(string.Format(Strings.BestTime, TextClean.SpeakTime(best)));
            Speech.Say(TextClean.Join(parts));
        }
        _victoryShown = victory;

        var reset = _resetHint != null && UiText.Visible(_resetHint.transform);
        if (reset && !_resetShown) Speech.Say(TextClean.Clean(UiText.Own(_resetHint.transform)), false);
        _resetShown = reset;
    }
}
