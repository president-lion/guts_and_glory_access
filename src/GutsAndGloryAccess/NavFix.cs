using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GutsAndGloryAccess;

/// <summary>
/// Controls set to explicit navigation with no neighbour in any direction are traps: automatic
/// navigation from a nearby control can land on them (Unity only skips Navigation.None), and then
/// the arrow keys go nowhere. The main menu's HakJak.com link (MENUS/Canvas/WebsiteLink, below the
/// Play menu's Back button) is one. Every half second such controls get automatic navigation.
/// </summary>
internal static class NavFix
{
    private static float _next;
    private static readonly HashSet<int> _logged = new HashSet<int>();

    public static void Tick()
    {
        var now = Time.unscaledTime;
        if (now < _next) return;
        _next = now + 0.5f;
        foreach (var s in Selectable.allSelectables)
        {
            if (s == null) continue;
            var n = s.navigation;
            if (n.mode != Navigation.Mode.Explicit) continue;
            if (n.selectOnUp != null || n.selectOnDown != null || n.selectOnLeft != null || n.selectOnRight != null) continue;
            s.navigation = new Navigation { mode = Navigation.Mode.Automatic };
            if (_logged.Add(s.GetInstanceID())) Log.Append("menu.log", "nav fix: dead end made automatic " + UiText.PathOf(s.transform));
        }
    }
}
