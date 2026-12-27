using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GutsAndGloryAccess;

/// <summary>
/// Reading text and visibility out of the uGUI hierarchy. Some panels (the settings menu,
/// the loading screen, the reset hint) fade with CanvasGroup alpha, so "active" is not
/// "visible": Visible() multiplies the CanvasGroup alphas up the parent chain.
/// </summary>
internal static class UiText
{
    public static bool Visible(Transform t)
    {
        if (t == null || !t.gameObject.activeInHierarchy) return false;
        var alpha = 1f;
        for (var p = t; p != null; p = p.parent)
        {
            var g = p.GetComponent<CanvasGroup>();
            if (g == null) continue;
            alpha *= g.alpha;
            if (alpha < 0.05f) return false;
            if (g.ignoreParentGroups) break;
        }
        return true;
    }

    /// <summary>The text of an enabled uGUI Text on this object, or null.</summary>
    public static string Own(Transform t)
    {
        if (t == null) return null;
        var txt = t.GetComponent<Text>();
        if (txt != null && txt.enabled && !TextClean.Blank(txt.text)) return txt.text;
        return null;
    }

    public static string Of(Text t) { return t != null && t.isActiveAndEnabled && !TextClean.Blank(t.text) ? t.text : null; }

    /// <summary>Text of the active child with this name, or null.</summary>
    public static string Child(Transform parent, string name)
    {
        if (parent == null) return null;
        var c = parent.Find(name);
        return c != null && c.gameObject.activeInHierarchy ? Own(c) : null;
    }

    /// <summary>First non-empty active text at or under root, in hierarchy order, not looking
    /// inside other selectables.</summary>
    public static string First(Transform root)
    {
        var all = new List<string>();
        Collect(root, root, all, 1);
        return all.Count > 0 ? all[0] : null;
    }

    /// <summary>Every active text at or under root, in hierarchy order, not looking inside
    /// other selectables (a row's arrow buttons, a list item's own button).</summary>
    public static List<string> All(Transform root)
    {
        var all = new List<string>();
        Collect(root, root, all, int.MaxValue);
        return all;
    }

    private static void Collect(Transform root, Transform t, List<string> into, int max)
    {
        if (t == null || into.Count >= max) return;
        var own = Own(t);
        if (own != null) into.Add(own);
        for (var i = 0; i < t.childCount && into.Count < max; i++)
        {
            var c = t.GetChild(i);
            if (!c.gameObject.activeSelf) continue;
            if (c != root && c.GetComponent<Selectable>() != null) continue;
            Collect(root, c, into, max);
        }
    }

    public static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (; t != null; t = t.parent) parts.Add(t.name);
        parts.Reverse();
        return string.Join("/", parts.ToArray());
    }

    /// <summary>The ancestor (or self) carrying component T, or null.</summary>
    public static T Up<T>(Transform t) where T : Component
    {
        for (; t != null; t = t.parent)
        {
            var c = t.GetComponent<T>();
            if (c != null) return c;
        }
        return null;
    }

    public static bool Under(Transform t, string ancestorName)
    {
        for (; t != null; t = t.parent) if (t.name == ancestorName) return true;
        return false;
    }
}
