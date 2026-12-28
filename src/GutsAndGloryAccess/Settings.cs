using System;
using System.Collections.Generic;
using MelonLoader;
using Rewired;
using UnityEngine;

namespace GutsAndGloryAccess;

/// <summary>
/// The mod's own options, saved in UserData\MelonPreferences.cfg (category GutsAndGloryAccess),
/// and the Ctrl+M menu that changes them. While the menu is open the game gets no keyboard
/// input (its Rewired keyboard maps are switched off): Up/Down choose, Left/Right/Enter/Space change,
/// Home/End jump, H or F1 explains, Escape or Ctrl+M closes.
/// </summary>
internal static class Settings
{
    private sealed class Option
    {
        public string Label;
        public string Help;
        public MelonPreferences_Entry<bool> Entry;
        public MelonPreferences_Entry<int> Number;
        public int Max;
        public string Format;
    }

    private static readonly List<Option> _options = new List<Option>();
    private static MelonPreferences_Category _cat;
    private static MelonPreferences_Entry<bool> _descriptions, _positions, _race, _checkpoints, _stunts, _signs, _beacon, _cpSounds, _edges, _drops, _obstacles, _airTone, _hazards, _healthNotes, _roads, _corners, _rescue, _debug;
    private static MelonPreferences_Entry<int> _cueVolume, _boltDamage;
    private static MelonPreferences_Entry<string> _backend;

    /// <summary>Track and track group descriptions, setting notes, and hints after an item.</summary>
    public static bool Descriptions { get { return Get(_descriptions); } }
    /// <summary>"3 of 7" after each item.</summary>
    public static bool Positions { get { return Get(_positions); } }
    /// <summary>Ready, go, finish, and the respawn hint.</summary>
    public static bool RaceAnnouncements { get { return Get(_race); } }
    /// <summary>Checkpoint number, save, and the next checkpoint's direction when one is passed.</summary>
    public static bool Checkpoints { get { return Get(_checkpoints); } }
    /// <summary>Stunt names as the game shows them.</summary>
    public static bool Stunts { get { return Get(_stunts); } }
    /// <summary>Tutorial signs read when the vehicle comes near.</summary>
    public static bool Signs { get { return Get(_signs); } }
    /// <summary>The pluck from the next checkpoint's direction.</summary>
    public static bool Beacon { get { return Get(_beacon); } }
    /// <summary>Bells when a checkpoint is passed and at the finish.</summary>
    public static bool CheckpointSounds { get { return Get(_cpSounds); } }
    /// <summary>Cellos for the ground ending beside the vehicle.</summary>
    public static bool Edges { get { return Get(_edges); } }
    /// <summary>Flute for the ground ending ahead.</summary>
    public static bool DropAhead { get { return Get(_drops); } }
    /// <summary>Drum for something in the way.</summary>
    public static bool Obstacles { get { return Get(_obstacles); } }
    /// <summary>Clarinet for the vehicle's attitude in the air.</summary>
    public static bool AirTone { get { return Get(_airTone); } }
    /// <summary>Violin tremolo for moving or spinning things.</summary>
    public static bool Hazards { get { return Get(_hazards); } }
    /// <summary>A note per hit, its pitch the health left.</summary>
    public static bool HealthNotes { get { return Get(_healthNotes); } }
    /// <summary>The beacon follows roads on road tracks.</summary>
    public static bool Roads { get { return Get(_roads); } }
    /// <summary>Bends called ahead on road tracks, and off road / on road.</summary>
    public static bool Corners { get { return Get(_corners); } }
    /// <summary>The share of crossbow bolt damage the rider takes, 0 to 1 (setting 0..4 in quarters).</summary>
    public static float BoltDamage { get { return _boltDamage != null ? Mathf.Clamp(_boltDamage.Value, 0, 4) / 4f : 1f; } }
    /// <summary>Loudness of the mod's sounds, 0 (off) to 4.</summary>
    public static int CueVolume { get { return _cueVolume != null ? Mathf.Clamp(_cueVolume.Value, 0, 4) : 3; } }
    /// <summary>Select something when a screen opens with nothing selected.</summary>
    public static bool FocusRescue { get { return Get(_rescue); } }
    public static bool DebugLog { get { return _debug != null && _debug.Value; } }
    public static string Backend { get { return _backend != null ? _backend.Value : "auto"; } }

    public static void Init()
    {
        _cat = MelonPreferences.GetCategory("GutsAndGloryAccess") ?? MelonPreferences.CreateCategory("GutsAndGloryAccess", "Guts and Glory Access");
        _backend = _cat.CreateEntry("Backend", "auto", "Speech backend", "Prism backend name (nvda, jaws, sapi, onecore, ...) or auto");
        _descriptions = Add("Descriptions", true, Strings.OptDescriptions, Strings.OptDescriptionsHelp);
        _positions = Add("Positions", true, Strings.OptPositions, Strings.OptPositionsHelp);
        _race = Add("RaceAnnouncements", true, Strings.OptRace, Strings.OptRaceHelp);
        _checkpoints = Add("Checkpoints", true, Strings.OptCheckpoints, Strings.OptCheckpointsHelp);
        _stunts = Add("Stunts", true, Strings.OptStunts, Strings.OptStuntsHelp);
        _signs = Add("Signs", true, Strings.OptSigns, Strings.OptSignsHelp);
        _beacon = Add("Beacon", true, Strings.OptBeacon, Strings.OptBeaconHelp);
        _cpSounds = Add("CheckpointSounds", true, Strings.OptCpSounds, Strings.OptCpSoundsHelp);
        _edges = Add("Edges", true, Strings.OptEdges, Strings.OptEdgesHelp);
        _drops = Add("DropAhead", true, Strings.OptDrops, Strings.OptDropsHelp);
        _obstacles = Add("Obstacles", true, Strings.OptObstacles, Strings.OptObstaclesHelp);
        _airTone = Add("AirTone", true, Strings.OptAir, Strings.OptAirHelp);
        _hazards = Add("Hazards", true, Strings.OptHazards, Strings.OptHazardsHelp);
        _healthNotes = Add("HealthNotes", true, Strings.OptHealth, Strings.OptHealthHelp);
        _roads = Add("Roads", true, Strings.OptRoads, Strings.OptRoadsHelp);
        _corners = Add("Corners", true, Strings.OptCorners, Strings.OptCornersHelp);
        _cueVolume = _cat.CreateEntry("CueVolume", 3, Strings.OptCueVolume);
        _options.Add(new Option { Label = Strings.OptCueVolume, Help = Strings.OptCueVolumeHelp, Number = _cueVolume, Max = 4 });
        _boltDamage = _cat.CreateEntry("BoltDamage", 4, Strings.OptBoltDamage);
        _options.Add(new Option { Label = Strings.OptBoltDamage, Help = Strings.OptBoltDamageHelp, Number = _boltDamage, Max = 4, Format = Strings.PercentFormat });
        _rescue = Add("FocusRescue", true, Strings.OptRescue, Strings.OptRescueHelp);
        _debug = Add("DebugLog", true, Strings.OptDebug, Strings.OptDebugHelp);
    }

    private static MelonPreferences_Entry<bool> Add(string id, bool def, string label, string help)
    {
        var e = _cat.CreateEntry(id, def, label);
        _options.Add(new Option { Label = label, Help = help, Entry = e });
        return e;
    }

    private static bool Get(MelonPreferences_Entry<bool> e) { return e == null || e.Value; }

    private static void Save()
    {
        try { MelonPreferences.Save(); } catch (Exception ex) { Log.Once("Settings.Save", ex); }
    }

    // ---- the Ctrl+M menu -----------------------------------------------------------------

    private static int _index;
    private static int _openFrame;
    private static readonly List<ControllerMap> _disabledMaps = new List<ControllerMap>();
    public static bool Open { get; private set; }

    public static void Toggle()
    {
        if (Open) { Close(); return; }
        Open = true;
        _openFrame = Time.frameCount;
        BlockGame(true);
        Speech.Say(Strings.SettingsTitle + ". " + Line());
    }

    private static void Close()
    {
        Open = false;
        BlockGame(false);
        Save();
        Speech.Say(Strings.SettingsClosed);
    }

    /// <summary>The game reads keys through Rewired (driving and menu navigation alike).</summary>
    private static void BlockGame(bool block)
    {
        try
        {
            if (!ReInput.isReady) return;
            if (block)
            {
                _disabledMaps.Clear();
                foreach (var p in ReInput.players.AllPlayers)
                    foreach (var map in p.controllers.maps.GetMaps(ControllerType.Keyboard, 0))
                        if (map.enabled) { map.enabled = false; _disabledMaps.Add(map); }
            }
            else
            {
                foreach (var map in _disabledMaps) if (map != null) map.enabled = true;
                _disabledMaps.Clear();
            }
        }
        catch (Exception ex) { Log.Once("Settings.Block", ex); }
    }

    /// <summary>Per frame while open, before the other keys.</summary>
    public static void Tick()
    {
        if (!Open || Time.frameCount == _openFrame) return;
        if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }
        if (Input.GetKeyDown(KeyCode.DownArrow)) Move(1);
        else if (Input.GetKeyDown(KeyCode.UpArrow)) Move(-1);
        else if (Input.GetKeyDown(KeyCode.Home)) { _index = 0; Speech.Say(Line()); }
        else if (Input.GetKeyDown(KeyCode.End)) { _index = _options.Count - 1; Speech.Say(Line()); }
        else if (Input.GetKeyDown(KeyCode.LeftArrow)) Change(-1);
        else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.Return) ||
                 Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space)) Change(1);
        else if (Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.F1)) Speech.Say(_options[_index].Help);
    }

    private static void Move(int step)
    {
        _index = (_index + step + _options.Count) % _options.Count;
        Speech.Say(Line());
    }

    private static void Change(int step)
    {
        var o = _options[_index];
        if (o.Number != null)
        {
            var v = Mathf.Clamp(o.Number.Value, 0, o.Max) + step;
            if (v > o.Max) v = 0;
            if (v < 0) v = o.Max;
            o.Number.Value = v;
        }
        else o.Entry.Value = !o.Entry.Value;
        Save();
        Speech.Say(Value(o));
    }

    private static string Value(Option o)
    {
        if (o.Number != null && o.Format != null) return string.Format(o.Format, Mathf.Clamp(o.Number.Value, 0, o.Max) * 25);
        if (o.Number != null) return Mathf.Clamp(o.Number.Value, 0, o.Max).ToString();
        return o.Entry.Value ? Strings.On : Strings.Off;
    }

    private static string Line()
    {
        var o = _options[_index];
        return o.Label + ", " + Value(o) + ", " + string.Format(Strings.Position, _index + 1, _options.Count);
    }
}
