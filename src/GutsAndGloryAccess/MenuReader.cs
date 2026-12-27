using System;
using System.Collections.Generic;
using LapinerTools.Steam.UI;
using LapinerTools.uMyGUI;
using Rewired;
using Rewired.UI.ControlMapper;
using StatsAndAchievements;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GutsAndGloryAccess;

/// <summary>
/// Reads every menu by following the EventSystem selection, which the keyboard (arrows,
/// Enter, Backspace through Rewired's UI actions) and the gamepad both move. Every screen
/// in the game is uGUI (see FINDINGS.md for the list):
///   TrackGroupCellView / TrackCellView   track lists: name, best time, vehicle classes, description
///   settings rows ("&lt;&lt;" / "&gt;&gt;" buttons, Slider, Dropdown)   row Name + OptionValue
///   VehicleMenu buttons                  character, vehicle, class
///   Reward                               reward name, whether it is the one worn
///   Rewired ControlMapper InputFieldInfo action, controller column, binding
///   Toggle, InputField, Scrollbar, Dropdown items, popups, the loading screen's Go button
/// Anything else: all of its texts, then a name from Strings, then its object name.
/// On selection change: the screen title (when it changed), then the item, then its
/// description queued. While the same item stays selected, a changed value is spoken alone.
/// </summary>
internal static class MenuReader
{
    private static int _lastId;
    private static string _lastValue = "";
    private static string _lastContext = "";
    private static float _nextValuePoll, _nextHiddenCheck;

    public static void OnSceneLoaded()
    {
        _lastId = 0;
        _lastContext = "";
    }

    /// <summary>Forget the last item, so the same one is announced again (a popup closed over it).</summary>
    public static void Forget() { _lastId = 0; _lastContext = ""; }

    public static void Tick()
    {
        var es = EventSystem.current;
        var sel = es != null ? es.currentSelectedGameObject : null;
        // A null selection is a gap during a panel change; keep _lastId so the same item is
        // not announced again when the selection comes back to it.
        if (sel == null) return;

        var now = Time.unscaledTime;
        var id = sel.GetInstanceID();
        // The pause menu keeps its last button selected while hidden: forget it while it is
        // hidden, so the next showing is announced with its title.
        if (id == _lastId && now >= _nextHiddenCheck)
        {
            _nextHiddenCheck = now + 0.25f;
            if (!UiText.Visible(sel.transform)) { Forget(); return; }
        }
        if (id != _lastId)
        {
            if (!UiText.Visible(sel.transform)) return;
            _lastId = id;
            var item = Describe(sel);
            _lastValue = MenuFormat.ValueKey(item);
            Transform root;
            var context = ContextOf(sel.transform, out root);
            var line = MenuFormat.Item(item);
            if (context != _lastContext) line = MenuFormat.WithContext(context, line);
            _lastContext = context;
            Speech.Say(line, ScreenWatch.InterruptAllowed);
            if (Settings.Descriptions && !TextClean.Blank(item.Tip)) Speech.Say(item.Tip, false);
            Log.Append("menu.log", UiText.PathOf(sel.transform) + " -> " + line + (TextClean.Blank(item.Tip) ? "" : " | " + item.Tip));
            return;
        }

        if (now < _nextValuePoll) return;
        _nextValuePoll = now + 0.1f;
        var again = Describe(sel);
        var key = MenuFormat.ValueKey(again);
        if (key == _lastValue) return;
        _lastValue = key;
        if (!TextClean.Blank(again.Value)) Speech.Say(again.Value);
        Log.Append("menu.log", "value " + UiText.PathOf(sel.transform) + " -> " + again.Value);
    }

    // ---- what is selected -----------------------------------------------------------------

    public static MenuItem Describe(GameObject sel)
    {
        var t = sel.transform;
        var it = new MenuItem();

        if (sel.GetComponent<TrackCellView>() is { } track) Track(it, track);
        else if (sel.GetComponent<TrackGroupCellView>() is { } group) TrackGroup(it, group);
        else if (SettingsRow(t) is { } row) SettingsItem(it, sel, row);
        else if (sel.GetComponent<Reward>() is { } reward)
        {
            it.Label = TextClean.Clean(reward.rewardName);
            if (RewardsManager.currentRewardSelection == reward.rewardNumber) it.Value = Strings.Wearing;
        }
        else if (sel.GetComponent<InputFieldInfo>() is { } field) Binding(it, field);
        else if (sel.name == "ExpandCollapse")
        {
            it.Label = Strings.PauseMenuButton;
            var resume = sel.transform.parent != null ? sel.transform.parent.Find("Resume") : null;
            it.Value = resume != null && resume.gameObject.activeSelf ? Strings.Expanded : Strings.Collapsed;
        }
        else if (sel.name == "ScrollView_CreditsPro")
        {
            it.Label = Strings.Credits;
            it.Tip = Strings.CreditsHint;
        }
        else if (Vehicle(it, sel)) { }
        else if (sel.GetComponent<Slider>() is { } slider)
        {
            it.Label = TextClean.Clean(LabelNear(t));
            it.Role = Strings.RoleSlider;
            it.Value = FormatNumber(slider);
        }
        else if (sel.GetComponent<Dropdown>() is { } dd)
        {
            it.Label = TextClean.Clean(LabelNear(t));
            it.Role = Strings.RoleDropdown;
            it.Value = TextClean.Clean(UiText.Of(dd.captionText));
        }
        else if (sel.GetComponent<InputField>() is { } inf)
        {
            var placeholder = inf.placeholder as Text;
            it.Label = TextClean.Clean(placeholder != null ? placeholder.text : LabelNear(t));
            it.Role = Strings.RoleEdit;
            it.Value = inf.text;
        }
        else if (sel.GetComponent<Toggle>() is { } toggle)
        {
            it.Label = TextClean.Clean(UiText.First(t) ?? Names.For(t.name));
            it.Role = Strings.RoleCheckbox;
            it.Value = toggle.isOn ? Strings.Checked : Strings.NotChecked;
        }
        else if (sel.GetComponent<Scrollbar>() is { } bar)
        {
            it.Label = TextClean.Clean(LabelNear(t));
            it.Role = Strings.RoleScrollbar;
            it.Value = Mathf.RoundToInt(bar.value * 100) + "%";
        }
        else
        {
            var name = Names.Known(t.name);
            it.Label = name ?? TextClean.Join(UiText.All(t));
            var node = UiText.Up<SteamWorkshopItemNode>(t);
            if (node != null && node.transform != t)
            {
                var nodeName = TextClean.Clean(UiText.First(node.transform));
                if (!TextClean.Blank(nodeName)) it.Label = TextClean.Blank(it.Label) ? nodeName : it.Label + ", " + nodeName;
            }
        }

        if (TextClean.Blank(it.Label)) it.Label = Names.For(t.name);

        var selectable = sel.GetComponent<Selectable>();
        if (selectable != null && !selectable.IsInteractable())
            it.Role = TextClean.Blank(it.Role) ? Strings.Unavailable : it.Role + ", " + Strings.Unavailable;

        if (it.Position == 0 && Settings.Positions) PositionOf(t, out it.Position, out it.Count);
        if (!Settings.Positions) it.Position = it.Count = 0;
        return it;
    }

    /// <summary>A track in the list: name, best time (or not finished), vehicle classes; description after.</summary>
    private static void Track(MenuItem it, TrackCellView c)
    {
        it.Label = TextClean.Clean(UiText.Of(c.trackDisplayNameText) ?? UiText.Of(c.trackNameText));
        var parts = new List<string>();
        var best = UiText.Of(c.personalBestTime);
        if (TextClean.IsZeroTime(best)) parts.Add(Strings.NotFinished);
        else if (!TextClean.Blank(best)) parts.Add(string.Format(Strings.BestTime, TextClean.SpeakTime(best)));
        var classes = new List<string>();
        if (c.classA != null && c.classA.enabled) classes.Add("A");
        if (c.classB != null && c.classB.enabled) classes.Add("B");
        if (c.classC != null && c.classC.enabled) classes.Add("C");
        if (c.classF != null && c.classF.enabled) classes.Add("F");
        if (classes.Count > 0) parts.Add(string.Format(Strings.VehicleClasses, string.Join(" ", classes.ToArray())));
        it.Value = string.Join(", ", parts.ToArray());
        it.Tip = TextClean.Clean(UiText.Of(c.trackDescriptionText));
        CellPosition(it, c.scrollerController, c.dataIndex);
    }

    private static void TrackGroup(MenuItem it, TrackGroupCellView c)
    {
        it.Label = TextClean.Clean(UiText.Of(c.trackDisplayNameText) ?? UiText.Of(c.trackNameText));
        it.Tip = TextClean.Join(new[] { UiText.Of(c.trackDescriptionText), UiText.Of(c.trackDescriptionText2) });
        CellPosition(it, c.scrollerController, c.dataIndex);
    }

    private static void CellPosition(MenuItem it, ScrollerController sc, int dataIndex)
    {
        if (sc == null || sc.myScroller == null) return;
        it.Position = dataIndex + 1;
        it.Count = sc.myScroller.NumberOfCells;
    }

    /// <summary>
    /// The settings menu (bl_AllOptionsPro): each row holds a "Name" text, an "OptionValue"
    /// text and either a pair of "&lt;&lt;" / "&gt;&gt;" buttons, a Slider or a Dropdown.
    /// Returns the row for a control inside one, else null.
    /// </summary>
    private static Transform SettingsRow(Transform t)
    {
        var row = t.parent;
        if (row == null) return null;
        if (row.Find("Name") == null) return null;
        if (row.Find("OptionValue") == null && t.GetComponent<Dropdown>() == null) return null;
        return row;
    }

    private static void SettingsItem(MenuItem it, GameObject sel, Transform row)
    {
        it.Label = TextClean.Clean(UiText.Child(row, "Name"));
        it.Tip = TextClean.Clean(UiText.Child(row, "Name (1)"));
        var dd = sel.GetComponent<Dropdown>();
        if (dd != null)
        {
            it.Role = Strings.RoleDropdown;
            it.Value = TextClean.Clean(UiText.Of(dd.captionText));
        }
        else
        {
            var value = UiText.Child(row, "OptionValue");
            if (sel.GetComponent<Slider>() != null) it.Role = Strings.RoleSlider;
            else if (sel.name == "<<") it.Role = Strings.Previous;
            else if (sel.name == ">>") it.Role = Strings.Next;
            it.Value = TextClean.Clean(value);
        }
        // Position: the row among the visible rows of its tab.
        var list = row.parent;
        if (list == null) return;
        int pos = 0, count = 0;
        for (var i = 0; i < list.childCount; i++)
        {
            var c = list.GetChild(i);
            if (!c.gameObject.activeInHierarchy || !HasInteractable(c)) continue;
            count++;
            if (c == row) pos = count;
        }
        it.Position = pos;
        it.Count = count;
    }

    private static bool HasInteractable(Transform t)
    {
        foreach (var s in t.GetComponentsInChildren<Selectable>())
            if (s.IsInteractable() && s.gameObject.activeInHierarchy && !(s is Scrollbar)) return true;
        return false;
    }

    /// <summary>A character on the vehicle menu: "Earl, ATV, class B".</summary>
    private static bool Vehicle(MenuItem it, GameObject sel)
    {
        var t = sel.transform;
        if (t.parent == null || t.parent.name != "Vehicles") return false;
        var who = TextClean.Join(UiText.All(t));
        var kind = Names.Vehicle(t.name);
        var cls = VehicleClass(sel);
        var parts = new List<string> { who };
        if (!TextClean.Blank(kind)) parts.Add(kind);
        if (cls != null) parts.Add(string.Format(Strings.VehicleClass, cls));
        it.Label = TextClean.Join(parts);
        return true;
    }

    private static string VehicleClass(GameObject sel)
    {
        var cva = UiText.Up<CheckVehiclesAllowed>(sel.transform);
        if (cva == null) cva = UnityEngine.Object.FindObjectOfType<CheckVehiclesAllowed>();
        if (cva == null) return null;
        if (Array.IndexOf(cva.vehiclesClassA ?? new GameObject[0], sel) >= 0) return "A";
        if (Array.IndexOf(cva.vehiclesClassB ?? new GameObject[0], sel) >= 0) return "B";
        if (Array.IndexOf(cva.vehiclesClassC ?? new GameObject[0], sel) >= 0) return "C";
        if (Array.IndexOf(cva.vehiclesClassF ?? new GameObject[0], sel) >= 0) return "F";
        return null;
    }

    /// <summary>A key binding cell of Rewired's control mapper: "Steer Left, keyboard, Left Arrow".</summary>
    private static void Binding(MenuItem it, InputFieldInfo f)
    {
        string action = null;
        try
        {
            var a = ReInput.mapping.GetAction(f.actionId);
            if (a != null)
            {
                if (f.axisRange == AxisRange.Positive && !TextClean.Blank(a.positiveDescriptiveName)) action = a.positiveDescriptiveName;
                else if (f.axisRange == AxisRange.Negative && !TextClean.Blank(a.negativeDescriptiveName)) action = a.negativeDescriptiveName;
                else action = !TextClean.Blank(a.descriptiveName) ? a.descriptiveName : a.name;
            }
        }
        catch (Exception ex) { Log.Once("MenuReader.Binding", ex); }
        it.Label = TextClean.Clean(action ?? Names.For(f.name));
        it.Role = f.controllerType == ControllerType.Keyboard ? Strings.ColumnKeyboard
                : f.controllerType == ControllerType.Mouse ? Strings.ColumnMouse : Strings.ColumnController;
        var bound = f.text != null ? f.text.text : null;
        it.Value = TextClean.Blank(bound) ? Strings.NotBound : TextClean.Clean(bound);
    }

    private static string FormatNumber(Slider s)
    {
        if (s.wholeNumbers) return Mathf.RoundToInt(s.value).ToString();
        if (s.minValue >= 0f && s.maxValue <= 1f) return Mathf.RoundToInt(s.value * 100f) + "%";
        return s.value.ToString("0.##");
    }

    /// <summary>The label of a control with no text of its own: a sibling text called Name,
    /// *Title*, *Label* or Text, else the first sibling text, else the parent's name.</summary>
    private static string LabelNear(Transform t)
    {
        var parent = t.parent;
        if (parent == null) return Names.For(t.name);
        string loose = null;
        for (var i = 0; i < parent.childCount; i++)
        {
            var c = parent.GetChild(i);
            if (c == t || !c.gameObject.activeInHierarchy || c.GetComponent<Selectable>() != null) continue;
            var text = UiText.Own(c);
            if (text == null) continue;
            var n = c.name;
            if (n == "Name" || n.Contains("Title") || n.Contains("Label") || n == "Text") return text;
            if (loose == null) loose = text;
        }
        return loose ?? Names.For(parent.name);
    }

    /// <summary>Position among the visible, interactable selectables that share the parent.</summary>
    private static void PositionOf(Transform t, out int pos, out int count)
    {
        pos = count = 0;
        var list = t.parent;
        if (list == null) return;
        for (var i = 0; i < list.childCount; i++)
        {
            var c = list.GetChild(i);
            var s = c.GetComponent<Selectable>();
            if (s == null || !s.IsInteractable() || s is Scrollbar || !UiText.Visible(c)) continue;
            count++;
            if (c == t) pos = count;
        }
    }

    // ---- which screen ---------------------------------------------------------------------

    /// <summary>
    /// The title of the screen the selection is on, and that screen's root (for the review
    /// keys). Popups, the settings tabs, the pause/finish menu and the named panels of the
    /// main menu are known by name; anything else uses a visible "Title" child of an ancestor.
    /// </summary>
    public static string ContextOf(Transform sel, out Transform root)
    {
        root = null;
        for (var a = sel; a != null; a = a.parent)
        {
            var popup = a.GetComponent<uMyGUI_Popup>();
            if (popup != null) { root = a; return PopupTitle(a); }
            var title = Names.Screen(a.name);
            if (a.name == "AllSettingsPro") { root = a; return SettingsTitle(sel); }
            if (a.name == "PauseMenu")
            {
                root = a;
                return Checkpoint.finishLineReached ? Strings.TrackFinished : Strings.Paused;
            }
            if (a.name == "VehicleMenu")
            {
                root = a;
                var counter = UiText.Child(a, "Rewards Unlocked Counter");
                var t = TextClean.Clean(UiText.Child(a, "Title"));
                return TextClean.Blank(counter) ? t : t + ", " + string.Format(Strings.RewardsUnlocked, counter.Trim());
            }
            if (a.name == "SceneLoader (Complex)") { root = a; return TextClean.Clean(UiText.Child(a.Find("LoaderRoot/ContinueUI"), "Text")); }
            if (title != null) { root = a; return title; }
            var own = UiText.Child(a, "Title");
            if (own != null && !UiText.Under(sel, "Title")) { root = a; return TextClean.Clean(own); }
        }
        return "";
    }

    private static string PopupTitle(Transform popup)
    {
        // uMyGUI text popups: BG/Separator/Head. The Steam leaderboard: its name text.
        var head = popup.Find("BG/Separator/Head");
        if (head != null && UiText.Own(head) != null) return TextClean.Clean(UiText.Own(head));
        var lb = popup.GetComponentInChildren<SteamLeaderboardsUI>();
        if (lb != null) return Strings.Leaderboards;
        if (popup.GetComponentInChildren<SteamWorkshopUIBrowse>() != null) return Strings.Workshop;
        return Names.For(popup.name);
    }

    /// <summary>"Settings" on the tab row, "Settings, audio" inside a tab.</summary>
    private static string SettingsTitle(Transform sel)
    {
        for (var a = sel; a != null; a = a.parent)
        {
            if (a.name == "TopMenu") return Strings.SettingsMenu;
            if (a.parent != null && a.parent.name == "Content" && a.parent.parent != null && a.parent.parent.name == "Options")
                return Strings.SettingsMenu + ", " + Names.For(a.name);
            if (a.name == "ControlMapper") return Strings.SettingsMenu + ", " + Names.For("Controls");
        }
        return Strings.SettingsMenu;
    }
}
