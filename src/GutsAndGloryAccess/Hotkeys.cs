using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GutsAndGloryAccess;

/// <summary>
/// The mod's own keys, read as raw keyboard state. The game reads input through Rewired;
/// its keyboard bindings (research/rewired_keys.txt, and F11 in game) use the arrows, Space,
/// W A S D, Q E R F X Z C V N, Left Shift, Enter, Backspace and Escape, and Ctrl+Alt+D.
/// SRDebugger owns Ctrl+Shift+F1 to F4. F12 belongs to NVDA and is never bound.
///   F3                   repeat the last line
///   Home                 in a race: where the next checkpoint is
///   T                    in a race: time, next checkpoint of the total, best time
///   G                    in a race: the nearest hazard and where it is
///   H                    in a race: health
///   B                    in a race: speed, boost, gear
///   Y                    in a race: on the ground or in the air, upside down, pitch and roll
///   PageUp / PageDown    in menus: read the screen's text line by line (Review)
///   Home                 in menus: the screen's first line
///   Ctrl+M               the mod's settings
///   F10                  write screen.txt (what is on screen now)
///   F11                  write rewired.txt (every input action and its bindings)
/// </summary>
internal static class Hotkeys
{
    public static void Tick()
    {
        var ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
        var shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        var alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);

        if (ctrl && !shift && !alt && Input.GetKeyDown(KeyCode.M) && !TypingInGame()) { Settings.Toggle(); return; }
        if (Settings.Open) { Settings.Tick(); return; }

        if (!ctrl && !shift && !alt && Input.GetKeyDown(KeyCode.F3)) Speech.Repeat();

        if (InRace() && !ctrl && !alt && !shift)
        {
            if (Input.GetKeyDown(KeyCode.Home)) RaceWatch.SayWhere();
            if (Input.GetKeyDown(KeyCode.T)) RaceWatch.SayTime();
            if (Input.GetKeyDown(KeyCode.B)) RaceWatch.SaySpeed();
            if (Input.GetKeyDown(KeyCode.G)) RaceWatch.SayHazard();
            if (Input.GetKeyDown(KeyCode.Y)) RaceWatch.SayAttitude();
            if (Input.GetKeyDown(KeyCode.H)) RaceWatch.SayHealth();
        }

        if (!InRace() && !TypingInGame())
        {
            if (Input.GetKeyDown(KeyCode.PageDown)) Review.Step(1);
            if (Input.GetKeyDown(KeyCode.PageUp)) Review.Step(-1);
            if (Input.GetKeyDown(KeyCode.Home) && !ctrl) Review.First();
        }

        if (!ctrl && !shift && Input.GetKeyDown(KeyCode.F10))
        {
            UiDump.Write();
            Speech.Say(Strings.UiDumpWritten);
        }
        if (!ctrl && !shift && Input.GetKeyDown(KeyCode.F11))
        {
            RewiredDump.Write();
            Speech.Say(Strings.InputDumpWritten);
        }
    }

    public static bool InRace()
    {
        return VehicleMenu.raceInProgress && VehicleMenu.playerIsSpawned && !GGPauseMenu.gameIsPaused;
    }

    /// <summary>A game text box has focus (workshop search, level editor names): letters are text.</summary>
    public static bool TypingInGame()
    {
        var sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (sel == null) return false;
        var f = sel.GetComponent<InputField>();
        return f != null && f.isFocused;
    }
}
