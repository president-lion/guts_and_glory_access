using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GutsAndGloryAccess;

/// <summary>
/// A selected control with explicit navigation whose every neighbour is missing, hidden or
/// disabled is a trap: the arrow keys go nowhere. Automatic navigation from a nearby control can
/// land on one (Unity only skips Navigation.None). The main menu's HakJak.com link
/// (MENUS/Canvas/WebsiteLink, below the Play menu's Back button) is one: its explicit neighbours
/// belong to the primary menu, which is hidden while the Play menu is open. When the selection sits
/// on such a control, it gets automatic navigation.
/// </summary>
internal static class NavFix
{
    private static readonly HashSet<int> _logged = new HashSet<int>();

    private static bool Usable(Selectable s)
    {
        return s != null && s.IsActive() && s.IsInteractable() && s.navigation.mode != Navigation.Mode.None;
    }

    public static void Tick()
    {
        var es = EventSystem.current;
        var go = es != null ? es.currentSelectedGameObject : null;
        if (go == null) return;
        var s = go.GetComponent<Selectable>();
        if (s == null) return;
        var n = s.navigation;
        if (n.mode != Navigation.Mode.Explicit) return;
        if (Usable(n.selectOnUp) || Usable(n.selectOnDown) || Usable(n.selectOnLeft) || Usable(n.selectOnRight)) return;
        s.navigation = new Navigation { mode = Navigation.Mode.Automatic };
        if (_logged.Add(s.GetInstanceID()))
            Log.Append("menu.log", "nav fix: no usable neighbour, made automatic " + UiText.PathOf(s.transform) +
                " (was up " + Name(n.selectOnUp) + ", down " + Name(n.selectOnDown) + ", left " + Name(n.selectOnLeft) + ", right " + Name(n.selectOnRight) + ")");
    }

    private static string Name(Selectable s) { return s == null ? "none" : s.name + (s.IsActive() ? "" : " hidden") + (s.IsInteractable() ? "" : " disabled"); }
}
