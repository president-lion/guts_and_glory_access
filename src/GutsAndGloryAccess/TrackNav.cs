using System.Collections.Generic;
using EnhancedUI.EnhancedScroller;
using UnityEngine;
using UnityEngine.UI;

namespace GutsAndGloryAccess;

/// <summary>
/// Up/Down in the track lists. The cells (TrackGroupCellView, TrackCellView) use Unity's
/// automatic navigation, which picks the nearest control on screen: from the last visible
/// cell, Down went to the list's scroll bar. Here every active cell gets explicit
/// navigation by data index: Down is the next track, Up the previous one, Left the Back
/// button. TrackCellView.Update already scrolls the list when the selection reaches the
/// edge of what is shown, so the neighbour is created before it is needed.
/// Locked tracks (button not interactable) can now be reached too, and are read as locked;
/// Enter does nothing on them, as before.
/// The scroll bar is taken out of keyboard navigation.
/// </summary>
internal static class TrackNav
{
    private static ScrollerController _sc;
    private static float _nextSearch;
    private static readonly Dictionary<int, Selectable> _byIndex = new Dictionary<int, Selectable>();

    public static void OnSceneLoaded() { _sc = null; _nextSearch = 0; }

    public static void Tick()
    {
        if (_sc == null)
        {
            if (Time.unscaledTime < _nextSearch) return;
            _nextSearch = Time.unscaledTime + 1f;
            _sc = Object.FindObjectOfType<ScrollerController>();
            if (_sc == null) return;
        }
        var scroller = _sc.myScroller;
        if (scroller == null || !scroller.gameObject.activeInHierarchy) return;

        _byIndex.Clear();
        foreach (var cell in scroller.GetComponentsInChildren<EnhancedScrollerCellView>(false))
        {
            if (cell == null || !cell.gameObject.activeInHierarchy) continue;
            var s = cell.GetComponent<Selectable>();
            if (s != null) _byIndex[cell.dataIndex] = s;
        }

        var back = BackButton();
        foreach (var pair in _byIndex)
        {
            Selectable up, down;
            _byIndex.TryGetValue(pair.Key - 1, out up);
            _byIndex.TryGetValue(pair.Key + 1, out down);
            var nav = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = up,
                selectOnDown = down,
                selectOnLeft = back,
                selectOnRight = null
            };
            var cur = pair.Value.navigation;
            if (cur.mode != nav.mode || cur.selectOnUp != up || cur.selectOnDown != down || cur.selectOnLeft != back)
                pair.Value.navigation = nav;
        }

        var rect = scroller.GetComponent<ScrollRect>();
        var sb = rect != null ? rect.verticalScrollbar : null;
        if (sb != null && sb.navigation.mode != Navigation.Mode.None)
            sb.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    private static Selectable BackButton()
    {
        foreach (var go in new[] { _sc.trackBackBtn, _sc.mainMenuBackBtn })
            if (go != null && go.activeInHierarchy)
            {
                var s = go.GetComponent<Selectable>();
                if (s != null) return s;
            }
        return null;
    }
}
