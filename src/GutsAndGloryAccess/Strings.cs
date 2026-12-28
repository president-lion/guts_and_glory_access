using System.Collections.Generic;

namespace GutsAndGloryAccess;

/// <summary>
/// Everything the mod says itself, in English. Game text is read as the game shows it.
/// No Unity types (linked into the tests).
/// </summary>
internal static class Strings
{
    public const string Loaded = "Guts and Glory Access loaded";

    // Item parts
    public const string Position = "{0} of {1}";
    public const string RoleSlider = "slider";
    public const string RoleDropdown = "combo box";
    public const string RoleEdit = "edit";
    public const string RoleCheckbox = "check box";
    public const string RoleScrollbar = "scroll bar";
    public const string RoleTab = "tab";
    public const string Checked = "checked";
    public const string NotChecked = "not checked";
    public const string Unavailable = "unavailable";
    public const string Previous = "previous";
    public const string Next = "next";
    public const string Expanded = "expanded";
    public const string Collapsed = "collapsed";
    public const string Wearing = "wearing";

    // Tracks
    public const string NotFinished = "not finished";
    public const string Locked = "locked";
    public const string BestTime = "best {0}";
    public const string VehicleClasses = "classes {0}";
    public const string VehicleClass = "class {0}";
    public const string Minute = "minute";
    public const string Minutes = "minutes";
    public const string Second = "second";
    public const string Seconds = "seconds";

    // Screens
    public const string Paused = "Paused";
    public const string TrackFinished = "Track finished";
    public const string SettingsMenu = "Settings";
    public const string Leaderboards = "Leaderboards";
    public const string Workshop = "Steam Workshop";
    public const string RewardsUnlocked = "rewards unlocked {0}";
    public const string Loading = "Loading {0}";
    public const string Credits = "Credits";
    public const string CreditsHint = "Page Down reads the credits line by line. Enter closes them.";
    public const string PauseMenuButton = "Menu";
    public const string Finish = "Finish!";
    public const string YourTime = "time {0}";

    // Race
    public static readonly string[] Directions =
        { "ahead", "ahead right", "right", "behind right", "behind", "behind left", "left", "ahead left" };
    public const string Close = "close";
    public const string Metres = "{0} metres";
    public const string OneMetre = "1 metre";
    public const string Above = "{0} above";
    public const string Below = "{0} below";
    public const string CheckpointOf = "checkpoint {0} of {1}";
    public const string FinishLine = "finish line";
    public const string SavePoint = "save point";
    public const string Saved = "saved";
    public const string NextIs = "next: {0}";
    public const string NoCheckpoint = "no checkpoint ahead";
    public const string NotRacing = "not driving";
    public const string TrackStart = "{0} checkpoints";
    public const string TrackStartOne = "finish line only";
    public const string RespawnedAt = "respawned at checkpoint {0}";
    public const string Crashed = "Crashed.";
    public const string CrashedHealth = "Killed, out of health.";
    public const string HealthIs = "health {0}";
    public const string Ejected = "Ejected.";
    public const string TimeIs = "time {0}";
    public const string Speed = "{0} {1}";
    public const string MilesPerHour = "miles per hour";
    public const string KilometresPerHour = "kilometres per hour";
    public const string Boost = "boost {0} percent";
    public const string OnGround = "on the ground";
    public const string InAir = "in the air";
    public const string UpsideDown = "upside down";
    public const string Level = "level";
    public const string NoseUp = "nose up {0}";
    public const string NoseDown = "nose down {0}";
    public const string RolledLeft = "rolled left {0}";
    public const string RolledRight = "rolled right {0}";
    public const string Degrees = "{0} degrees";
    public const string RiderOff = "rider off";
    public const string Sign = "Sign: {0}";
    public const string NoHazard = "no hazard near";
    public const string HazardMoving = "moving object";
    public const string HazardExplosive = "explosive";
    public const string HazardShooter = "turret";
    public const string HazardBlade = "saw blade";
    public const string NarrowAhead = "narrow way up, {0} metres ahead, {1} metres wide";
    public const string MiddleLeft = "middle {0} metres left";
    public const string MiddleRight = "middle {0} metres right";
    public const string HazardLaser = "laser";
    public const string HazardBolt = "crossbow bolt";
    public const string CornerEasy = "easy {0}";
    public const string CornerPlain = "{0}";
    public const string CornerSharp = "sharp {0}";
    public const string CornerHairpin = "hairpin {0}";
    public const string Left = "left";
    public const string Right = "right";
    public const string CornerCall = "{0}, {1} metres";
    public const string OffRoad = "off road";
    public const string OnRoad = "on road";
    public const string ByRoad = "{0} metres by road";

    // Control mapper
    public const string ColumnKeyboard = "keyboard";
    public const string ColumnMouse = "mouse";
    public const string ColumnController = "controller";
    public const string NotBound = "not assigned";

    // Review keys
    public const string NothingToRead = "nothing to read";
    public const string End = "end";

    // Dumps
    public const string UiDumpWritten = "screen written to screen.txt";
    public const string InputDumpWritten = "bindings written to rewired.txt";

    // Settings menu
    public const string SettingsTitle = "Guts and Glory Access settings";
    public const string SettingsClosed = "settings closed";
    public const string On = "on";
    public const string Off = "off";
    public const string OptDescriptions = "Descriptions";
    public const string OptDescriptionsHelp = "Read track descriptions, track group descriptions, notes under settings and the loading screen's description after the item.";
    public const string OptPositions = "Positions";
    public const string OptPositionsHelp = "Say where an item is in its list, such as 3 of 7.";
    public const string OptRace = "Race announcements";
    public const string OptRaceHelp = "Say the track at the start, ready, go, crashes and respawns, and the finish.";
    public const string OptCheckpoints = "Checkpoint announcements";
    public const string OptCheckpointsHelp = "When you pass a checkpoint, say its number, whether it saved, and where the next one is.";
    public const string OptStunts = "Stunt names";
    public const string OptStuntsHelp = "Say each stunt the game shows, such as a flip or a wheelie.";
    public const string OptSigns = "Signs";
    public const string OptSignsHelp = "Read the tutorial signs beside the track when you come near one.";
    public const string OptBeacon = "Checkpoint beacon";
    public const string OptBeaconHelp = "A marimba leading to the next checkpoint, faster as you get closer, lower when it is beside or behind you. It leads you in straight through each checkpoint and straight out the other side, so you go through doorways and gaps rather than into their walls; keep it centred. A save point alternates two notes, the finish rolls three.";
    public const string OptCpSounds = "Checkpoint bells";
    public const string OptCpSoundsHelp = "A bell strum when you pass a checkpoint, a longer one at a save point, and a full chord at the finish.";
    public const string OptEdges = "Edge cellos";
    public const string OptEdgesHelp = "A held cello note on each side where the ground drops away within 6 metres, louder the closer, from half a metre out: low C on the left, G on the right. Both at once means a narrow way such as a plank; keep them equally loud. A plank or narrow ramp coming up is also spoken with how wide it is.";
    public const string OptDrops = "Drop flute";
    public const string OptDropsHelp = "A flute while the ground ends ahead of you, such as a cliff, a gap or the end of a ramp. Louder as you reach it, lower for a deeper drop.";
    public const string OptObstacles = "Obstacle drum";
    public const string OptObstaclesHelp = "A low drum from the side of something in your way, beating faster the sooner you would hit it.";
    public const string OptAir = "Air clarinet";
    public const string OptAirHelp = "In the air, a clarinet that bends up when the nose is up and down when it is down, and pans to the side you are rolled. A second, matching note means level and ready to land; a clashing one means upside down.";
    public const string OptHazards = "Hazard sounds";
    public const string OptHazardsHelp = "Dangers, each from its direction and louder nearer: a laser hum on turrets that zaps when one fires, rushing wind for a bolt flying at you, a time bomb beeping on A for explosives, a buzz saw for the next spinning saw ahead that rises in pitch as a blade swings into your path and falls as it swings out (go just after it falls), and a violin tremolo for anything else moving or spinning at you. G says what the nearest is and where.";
    public const string OptHealth = "Health notes";
    public const string OptHealthHelp = "A note each time the rider is hit, its pitch the health left: C5 at full health, falling to C4 near none. H says your health.";
    public const string OptRoads = "Follow roads";
    public const string OptRoadsHelp = "On tracks along roads, the marimba follows the road to the next checkpoint instead of pointing straight at it through houses, and Home also says how far it is by road. It changes to leading you straight in when the checkpoint is close.";
    public const string OptCorners = "Corner calls";
    public const string OptCornersHelp = "On tracks along roads, call each bend before you reach it, the way a rally co-driver does: easy, plain, sharp or hairpin, left or right, and how far. Called earlier the faster you go. Also says off road when you leave the road and on road when you are back.";
    public const string OptBoltDamage = "Bolt damage";
    public const string OptBoltDamageHelp = "How much of a crossbow bolt's damage the rider takes, 0 to 100 percent in quarters. The game's own is 100: up to 20 a hit, and a head shot kills. Left and Right change it.";
    public const string PercentFormat = "{0} percent";
    public const string OptCueVolume = "Sound volume";
    public const string OptCueVolumeHelp = "How loud the mod's sounds are, from 0 (off) to 4. Left and Right change it.";
    public const string OptRescue = "Select on empty screens";
    public const string OptRescueHelp = "When a screen opens with nothing selected, select its first control so the arrow keys work.";
    public const string OptDebug = "Verbose logging";
    public const string OptDebugHelp = "Write extra detail to the MelonLoader log, for fixing problems.";
}

/// <summary>Spoken names for objects that have no text of their own, by object name.</summary>
internal static class Names
{
    private static readonly Dictionary<string, string> _known = new Dictionary<string, string>
    {
        // Main menu
        { "G&G Logo background glow", "Guts and Glory logo" },
        { "Back to Main Menu Btn", "Back" },
        { "Back to Track Groups Btn", "Back to track groups" },
        { "Refresh_Btn_Animated", "Refresh community tracks" },
        { "Workshop_overlay_btn", "Open the Steam Workshop" },
        // Settings tab row
        { "General", "General" },
        { "Visual", "Graphics" },
        { "Audio", "Audio" },
        { "Controls", "Controls" },
        { "Save", "Save and close" },
        { "Exit", "Close" },
        { "ApplyResolution", "Apply resolution" },
        // Vehicle menu
        { "Change Track", "Change track" },
        { "RewardBtn_back", "Previous rewards" },
        { "RewardBtn_forward", "Next rewards" },
        // Pause menu
        { "Screenshot", "Take screenshot" },
        // Workshop browser, leaderboards, popups
        { "ButtonSearch", "Search" },
        { "ButtonPrevious", "Previous page" },
        { "ButtonNext", "Next page" },
        { "CloseMenu", "Close" },
        { "CloseButton", "Close" },
        { "closeBtn", "Close" },
    };

    private static readonly Dictionary<string, string> _screens = new Dictionary<string, string>
    {
        { "Primary Menu", "Main menu" },
        { "Play Menu", "Play" },
        { "Community Track Menu", "Community tracks" },
        { "SteamWorkshopItemBrowser", "Steam Workshop" },
    };

    private static readonly Dictionary<string, string> _vehicles = new Dictionary<string, string>
    {
        { "Bicycle", "bicycle" },
        { "ATV", "ATV" },
        { "Car", "car" },
        { "Lawnchair", "lawn chair" },
        { "BikeAndWagon", "bike and wagon" },
        { "Motorcycle", "motorcycle" },
        { "Truck", "truck" },
        { "HoverBoard", "hoverboard" },
    };

    /// <summary>A name only for objects whose own text is missing or misleading; else null.</summary>
    public static string Known(string objectName)
    {
        string s;
        return _known.TryGetValue(Base(objectName), out s) ? s : null;
    }

    public static bool IsSettingsTab(string objectName)
    {
        return objectName == "General" || objectName == "Visual" || objectName == "Audio" || objectName == "Controls";
    }

    /// <summary>A spoken name for any object: the known name, else the object name made readable.</summary>
    public static string For(string objectName) { return Known(objectName) ?? TextClean.FromObjectName(objectName); }

    public static string Screen(string objectName)
    {
        string s;
        return _screens.TryGetValue(objectName, out s) ? s : null;
    }

    public static string Vehicle(string objectName)
    {
        string s;
        return _vehicles.TryGetValue(Base(objectName), out s) ? s : TextClean.FromObjectName(objectName);
    }

    private static string Base(string n)
    {
        if (n == null) return "";
        var i = n.IndexOf(" (");
        return i > 0 ? n.Substring(0, i) : n;
    }
}
