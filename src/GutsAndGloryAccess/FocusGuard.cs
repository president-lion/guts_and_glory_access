using System;
using System.Collections.Generic;
using Rewired;
using UnityEngine;

namespace GutsAndGloryAccess;

/// <summary>
/// Keeps what you type in other programs out of the game. The game runs in the background,
/// and Rewired goes on reading the keyboard and mouse there: in the first boot test the arrow
/// keys pressed in another window walked the main menu and cycled the quality preset.
/// So every enabled keyboard and mouse map is switched off while another window is in front,
/// and exactly those maps are switched back on when the game's window returns.
/// (This Rewired has no Controller.enabled, so maps are used.)
/// </summary>
internal static class FocusGuard
{
    private static readonly List<ControllerMap> _off = new List<ControllerMap>();
    private static bool _guarding;

    public static void Tick()
    {
        var focused = Application.isFocused;
        if (focused == !_guarding) return;
        if (!ReInput.isReady) return;
        if (!focused) Guard(); else Release();
    }

    private static void Guard()
    {
        _off.Clear();
        foreach (var p in ReInput.players.AllPlayers)
        {
            Off(p, ControllerType.Keyboard);
            Off(p, ControllerType.Mouse);
        }
        _guarding = true;
        Log.Info("Focus", $"another window is in front: {_off.Count} keyboard and mouse maps off");
    }

    private static void Off(Player p, ControllerType type)
    {
        foreach (var map in p.controllers.maps.GetMaps(type, 0))
            if (map != null && map.enabled) { map.enabled = false; _off.Add(map); }
    }

    private static void Release()
    {
        foreach (var map in _off)
            try { if (map != null) map.enabled = true; } catch (Exception ex) { Log.Once("FocusGuard", ex); }
        Log.Info("Focus", $"game in front again: {_off.Count} maps back on");
        _off.Clear();
        _guarding = false;
    }
}
