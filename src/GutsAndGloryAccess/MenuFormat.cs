using System.Collections.Generic;

namespace GutsAndGloryAccess;

/// <summary>What the reader knows about one menu item, gathered from the Unity objects.</summary>
internal sealed class MenuItem
{
    public string Label = "";
    public string Role = "";       // Strings.Role*; empty for a plain button
    public string Value = "";      // current setting, if any
    public int Position;           // 1-based place in its list, 0 if unknown
    public int Count;
    public string Tip = "";        // spoken after the item, queued
}

/// <summary>
/// Builds the spoken line for a menu item. Pure logic - no Unity types - so it is unit tested.
/// Order: label, role, value, position. Example: "master volume, slider, 80%, 2 of 3".
/// </summary>
internal static class MenuFormat
{
    public static string Item(MenuItem it)
    {
        var parts = new List<string>();
        if (!TextClean.Blank(it.Label)) parts.Add(it.Label);
        if (!TextClean.Blank(it.Role)) parts.Add(it.Role);
        if (!TextClean.Blank(it.Value) && it.Value != it.Label) parts.Add(it.Value);
        if (it.Position > 0 && it.Count > 1)
            parts.Add(string.Format(Strings.Position, it.Position, it.Count));
        return string.Join(", ", parts.ToArray());
    }

    /// <summary>The key that changes when an item's value changes in place.</summary>
    public static string ValueKey(MenuItem it) { return it.Value ?? ""; }

    /// <summary>Joins the screen title (only when it changed) with the item line.</summary>
    public static string WithContext(string context, string item)
    {
        return TextClean.Blank(context) ? item : context + ". " + item;
    }
}
