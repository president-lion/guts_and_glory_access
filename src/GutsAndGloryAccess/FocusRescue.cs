using LapinerTools.uMyGUI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GutsAndGloryAccess;

/// <summary>
/// The game moves the selection itself on most screens (MenuManager, VehicleMenu,
/// GGPauseMenu, ScrollerController, bl_SceneLoader), but a few open with nothing selected,
/// or leave the selection on a button that was just hidden (the Steam workshop browser,
/// some popups, the settings tabs after a mouse click). Rewired's UI module only sends
/// arrow keys to the selected object, so the keyboard would do nothing there.
/// When the selection is empty or hidden for 0.4 s and something on screen can take it,
/// this selects the best candidate: a visible popup's button first, then the topmost,
/// leftmost interactable control of the highest canvas. Never during a race.
/// </summary>
internal static class FocusRescue
{
    private static float _lostSince = -1f;

    public static void Tick()
    {
        if (!Settings.FocusRescue) return;
        var es = EventSystem.current;
        if (es == null) return;
        var sel = es.currentSelectedGameObject;
        if (sel != null && UiText.Visible(sel.transform)) { _lostSince = -1f; return; }
        if (InRace()) { _lostSince = -1f; return; }
        var now = Time.unscaledTime;
        if (_lostSince < 0f) { _lostSince = now; return; }
        if (now - _lostSince < 0.4f) return;
        _lostSince = now + 0.6f; // at most one search a second while nothing qualifies

        var best = Best();
        if (best == null) return;
        es.SetSelectedGameObject(best.gameObject);
        Log.Append("menu.log", "focus rescue -> " + UiText.PathOf(best.transform));
        _lostSince = -1f;
    }

    private static bool InRace()
    {
        return VehicleMenu.raceInProgress && VehicleMenu.playerIsSpawned && !GGPauseMenu.gameIsPaused && !Checkpoint.finishLineReached;
    }

    private static Selectable Best()
    {
        Selectable best = null;
        var bestScore = float.MinValue;
        foreach (var s in Selectable.allSelectables)
        {
            if (s == null || !s.IsInteractable() || s is Scrollbar || !UiText.Visible(s.transform)) continue;
            if (s.navigation.mode == Navigation.Mode.None && s.GetComponentInParent<uMyGUI_Popup>() == null) continue;
            var canvas = s.GetComponentInParent<Canvas>();
            float score = 0;
            if (s.GetComponentInParent<uMyGUI_Popup>() != null) score += 100000;
            if (canvas != null) score += canvas.rootCanvas.sortingOrder * 1000;
            var rt = s.transform as RectTransform;
            if (rt != null)
            {
                var p = rt.position;
                score += p.y * 0.1f - p.x * 0.01f; // higher, then further left
            }
            if (score > bestScore) { bestScore = score; best = s; }
        }
        return best;
    }
}
