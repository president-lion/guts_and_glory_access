using System.Collections.Generic;
using LapinerTools.Steam.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GutsAndGloryAccess;

/// <summary>
/// PageUp / PageDown in menus read the current screen's text line by line, including text
/// that cannot be selected: the credits, leaderboard entries, the vehicle class legend, the
/// workshop note, a popup's body. Home reads the first line again. A leaderboard row or a
/// track row is one line. The screen is the one MenuReader.ContextOf finds for the selection
/// (else the visible popup, else everything visible).
/// </summary>
internal static class Review
{
    private static readonly List<string> _lines = new List<string>();
    private static int _index = -1;
    private static int _rootId;

    public static void OnSceneLoaded() { _rootId = 0; _index = -1; }

    public static void Step(int step)
    {
        var root = Root();
        var id = root != null ? root.GetInstanceID() : -1;
        Collect(root);
        if (id != _rootId) { _rootId = id; _index = -1; }
        if (_lines.Count == 0) { Speech.Say(Strings.NothingToRead); return; }
        _index = Mathf.Clamp(_index + step, 0, _lines.Count - 1);
        Speech.Say(_lines[_index] + (_index == _lines.Count - 1 ? ", " + Strings.End : ""));
    }

    public static void First()
    {
        _index = -1;
        Step(1);
    }

    private static Transform Root()
    {
        var sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (sel != null && sel.activeInHierarchy)
        {
            // The credits are a single button over a scroll view: read the scroll view.
            if (sel.name == "ScrollView_CreditsPro") return sel.transform;
            Transform root;
            MenuReader.ContextOf(sel.transform, out root);
            if (root != null) return root;
        }
        return null;
    }

    private static void Collect(Transform root)
    {
        _lines.Clear();
        var texts = root != null ? root.GetComponentsInChildren<Text>(false) : Object.FindObjectsOfType<Text>();
        var grouped = new HashSet<int>();
        foreach (var t in texts)
        {
            if (t == null || !t.isActiveAndEnabled || TextClean.Blank(t.text)) continue;
            if (!UiText.Visible(t.transform) && root == null) continue;
            var row = RowOf(t.transform);
            if (row != null)
            {
                if (!grouped.Add(row.GetInstanceID())) continue;
                Add(TextClean.Join(UiText.All(row)));
                continue;
            }
            Add(TextClean.Clean(t.text));
        }
    }

    /// <summary>Rows whose texts belong together: leaderboard entries, workshop items, track cells.</summary>
    private static Transform RowOf(Transform t)
    {
        for (var a = t; a != null; a = a.parent)
        {
            if (a.GetComponent<SteamLeaderboardsScoreEntryNode>() != null) return a;
            if (a.GetComponent<SteamWorkshopItemNode>() != null) return a;
            if (a.GetComponent<TrackCellView>() != null) return a;
            if (a.GetComponent<TrackGroupCellView>() != null) return a;
        }
        return null;
    }

    private static void Add(string line)
    {
        if (TextClean.Blank(line)) return;
        if (_lines.Count > 0 && _lines[_lines.Count - 1] == line) return;
        _lines.Add(line);
    }
}
