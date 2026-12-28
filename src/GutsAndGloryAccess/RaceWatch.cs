using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace GutsAndGloryAccess;

/// <summary>
/// Speech during a race (decompiled Checkpoint, VehicleMenu, RiderDismount, StuntDetect):
/// - Only the next checkpoint is active; touching it activates checkpointNumber + 1. The finish
///   point is renumbered to the checkpoint count, so "k of N" counts the finish as N.
/// - Respawn (V) and restart (N) reload the scene; VehicleMenu.lastCheckpointNumber survives and
///   says where the vehicle came back.
/// - A crash is RiderDismount.riderIsDismounted; GGPauseMenu then shows the respawn hint, which
///   ScreenWatch reads after the "Crashed" said here (this runs first each frame).
/// - Stunts: StuntDetect.stuntString grows while the stunt lasts ("Jump: 12 m"); it is spoken once
///   when it ends, and only if StuntDetect.score went up, so bumps are not read.
/// - Signs: world-space canvases with text (the tutorial panels), read once per track when the
///   vehicle comes within 20 m.
/// Keys in a race: Home where is the next checkpoint, T time and progress, G speed and boost,
/// Y the vehicle's attitude, G the nearest hazard, H health, B speed and boost.
/// </summary>
internal static class RaceWatch
{
    private sealed class Cp
    {
        public Checkpoint C;
        public int Number;
        public bool Finish;
        public bool Save;
    }

    private sealed class SignInfo
    {
        public string Key;
        public string Text;
        public Transform T;
    }

    private const float SignRange = 20f;

    private static VehicleMenu _vm;
    private static float _nextVmSearch;
    private static bool _spawned;
    private static float _spawnTime;
    private static bool _introDone;
    private static readonly List<Cp> _cps = new List<Cp>();
    private static int _total;
    private static int _nextNumber;
    private static float _nextPoll;
    private static bool _dismounted;
    private static float _ejectPressed = -10f;
    private static StuntDetect _stunter;
    private static string _stunt = "";
    private static float _health = -1f;
    private static float _hitStart = -1f;
    private static float _introTime;
    private static float _stuntStartScore;
    private static readonly List<SignInfo> _signs = new List<SignInfo>();
    private static readonly HashSet<string> _signsRead = new HashSet<string>();
    private static string _signTrack = "";

    public static void OnSceneLoaded()
    {
        _vm = null;
        _nextVmSearch = 0;
        _spawned = false;
        _introDone = false;
        _cps.Clear();
        _signs.Clear();
        _total = 0;
        _nextNumber = 0;
        _dismounted = false;
        _stunter = null;
        _stunt = "";
        RaceCues.OnSceneLoaded();
    }

    public static void Tick()
    {
        var now = Time.unscaledTime;
        if (Input.GetKeyDown(KeyCode.Z)) _ejectPressed = now;

        if (_vm == null)
        {
            if (now < _nextVmSearch) return;
            _nextVmSearch = now + 1f;
            _vm = UnityEngine.Object.FindObjectOfType<VehicleMenu>();
            if (_vm == null) return;
            // A new VehicleMenu means the level was loaded again: start over.
            _spawned = false;
            _introDone = false;
        }

        if (!VehicleMenu.playerIsSpawned || _vm.newVehicle == null)
        {
            _spawned = false;
            RaceCues.Idle();
            return;
        }
        if (!_spawned)
        {
            _spawned = true;
            _spawnTime = now;
            _introDone = false;
            _dismounted = RiderDismount.riderIsDismounted;
            _stunter = _vm.newVehicle.GetComponent<StuntDetect>();
            Terrain.Attach(_vm.newVehicle);
            _stunt = "";
        }

        // The finish point is renumbered 0.11 s after the scene starts, and at the start "Ready? Go!"
        // takes a second; a respawn has no countdown.
        var introDelay = VehicleMenu.lastCheckpointNumber > 0 ? 0.4f : 1.2f;
        if (!_introDone && now - _spawnTime >= introDelay)
        {
            _introDone = true;
            _introTime = now;
            _health = -1f;
            _hitStart = -1f;
            Collect();
            CollectSigns();
            _nextNumber = Next() != null ? Next().Number : 0;
            _exitOn = false;
            _narrowId = 0;
            RoadsStart();
            var from = _cps.Find(c => !c.Finish && c.Number == VehicleMenu.lastCheckpointNumber);
            if (VehicleMenu.lastCheckpointNumber > 0 && from != null && from.C != null) StartExit(from);
            Intro();
        }
        if (!_introDone) { RaceCues.Idle(); return; }

        if (now >= _nextPoll)
        {
            _nextPoll = now + 0.1f;
            Progress();
        }
        Health(now);
        Crash(now);
        Beacon();
        Stunts();
        Signs();
        NarrowWay();
    }

    private static int _narrowId;

    /// <summary>
    /// Says a plank or narrow ramp coming up (Terrain.Narrow), once per surface: how far, how wide,
    /// and where its middle is when that is off your line by half a metre or more.
    /// </summary>
    private static void NarrowWay()
    {
        var n = Terrain.Narrow;
        if (!n.Found || n.Id == _narrowId || !Settings.RaceAnnouncements || RiderDismount.riderIsDismounted) return;
        _narrowId = n.Id;
        var text = string.Format(Strings.NarrowAhead, Mathf.RoundToInt(n.Distance), RaceFormat.Metres(n.Width));
        if (Mathf.Abs(n.Offset) >= 0.5f)
            text += ", " + string.Format(n.Offset > 0f ? Strings.MiddleRight : Strings.MiddleLeft, RaceFormat.Metres(Mathf.Abs(n.Offset)));
        Log.Append("cues.log", "narrow: " + text);
        Speech.Say(text);
    }

    // ---- checkpoints ---------------------------------------------------------------------

    private static void Collect()
    {
        _cps.Clear();
        var scene = _vm.gameObject.scene;
        foreach (var c in Resources.FindObjectsOfTypeAll<Checkpoint>())
        {
            if (c == null || c.gameObject.scene != scene) continue;
            var t = Traverse.Create(c);
            _cps.Add(new Cp
            {
                C = c,
                Number = c.checkpointNumber,
                Finish = t.Field("m_isFinishPoint").GetValue<bool>(),
                Save = c.m_isSaveCheckPoint
            });
        }
        _total = _cps.Count;
        foreach (var cp in _cps) if (cp.Number > _total) _total = cp.Number;
        Log.Debug("race",  + _cps.Count + " checkpoints, total " + _total + ", last saved " + VehicleMenu.lastCheckpointNumber);
    }

    /// <summary>
    /// The active checkpoint with the lowest number past the last one saved; the finish only when no
    /// other is active. Just after a respawn the finish can still be active (and numbered 0) before the
    /// game's LinkCheckpoints runs: it was taken for the next checkpoint and the beacon led there.
    /// </summary>
    private static Cp Next()
    {
        Cp best = null, finish = null;
        var after = VehicleMenu.lastCheckpointNumber;
        foreach (var cp in _cps)
        {
            if (cp.C == null || !cp.C.gameObject.activeInHierarchy) continue;
            cp.Number = cp.C.checkpointNumber;
            if (cp.Finish) { finish = cp; continue; }
            if (cp.Number <= after) continue;
            if (best == null || cp.Number < best.Number) best = cp;
        }
        if (best == null && finish != null && finish.Number < _total) finish.Number = _total;
        return best ?? finish;
    }

    private static Vector3 PositionOf(Cp cp)
    {
        var col = cp.C.GetComponent<Collider>();
        if (col != null && col.enabled) return col.bounds.center;
        return cp.C.transform.position;
    }

    private static string WhereIs(Cp cp)
    {
        var car = _vm.newVehicle.transform;
        var to = PositionOf(cp) - car.position;
        var flat = new Vector3(to.x, 0f, to.z);
        var fwd = new Vector3(car.forward.x, 0f, car.forward.z);
        if (fwd.sqrMagnitude < 0.0001f) fwd = new Vector3(car.up.x, 0f, car.up.z);
        var angle = Vector3.Angle(fwd, flat);
        if (Vector3.Cross(fwd, flat).y < 0) angle = -angle;
        return RaceFormat.Where(flat.magnitude, angle, to.y);
    }

    private static string Name(Cp cp) { return RaceFormat.Checkpoint(cp.Number, _total, cp.Finish); }

    private static void Intro()
    {
        if (!Settings.RaceAnnouncements) return;
        var parts = new List<string>();
        if (VehicleMenu.lastCheckpointNumber > 0)
            parts.Add(string.Format(Strings.RespawnedAt, VehicleMenu.lastCheckpointNumber));
        else if (_total > 1)
            parts.Add(string.Format(Strings.TrackStart, _total));
        else if (_total == 1)
            parts.Add(Strings.TrackStartOne);
        var next = Next();
        if (next != null) parts.Add(string.Format(Strings.NextIs, Name(next) + ", " + WhereIs(next)));
        Speech.Say(TextClean.Join(parts), false);
    }

    private static void Progress()
    {
        var next = Next();
        if (next == null || next.Number == _nextNumber) return;
        if (next.Number < _nextNumber) { _nextNumber = next.Number; return; }
        var passed = _cps.Find(c => c.Number == _nextNumber);
        _nextNumber = next.Number;
        if (passed != null && passed.C != null) StartExit(passed);
        if (passed != null) RaceCues.Passed(passed.Save);
        if (!Settings.Checkpoints || passed == null) return;
        var parts = new List<string> { Name(passed) };
        if (passed.Save) parts.Add(Strings.Saved);
        parts.Add(string.Format(Strings.NextIs, (next.Finish ? Strings.FinishLine + ", " : "") + WhereIs(next)));
        Speech.Say(TextClean.Join(parts));
    }

    // ---- crash, stunts, signs ------------------------------------------------------------

    private static void Beacon()
    {
        var car = _vm.newVehicle.transform;
        var next = Next();
        var active = Hotkeys.InRace() && !RiderDismount.riderIsDismounted && !Checkpoint.finishLineReached;
        var vp = _vm.newVehicle.GetComponent<VehicleParent>();
        var grounded = vp == null || vp.groundedWheels > 0;
        RoadTick(car.position, next, active);
        Vector3? aim = null;
        if (next != null) aim = (_exitOn ? null : RoadAim(car.position)) ?? AimFor(next, car.position);
        RaceCues.Tick(active, car, grounded, next != null ? PositionOf(next) : (Vector3?)null, aim,
            next != null && next.Save, next != null && next.Finish);
    }

    // Guiding through gates. A checkpoint's forward axis is the direction of travel through it
    // (checked on Pedal Pushin Papa: every gate faces from one checkpoint to the next). Checkpoint 1
    // there stands in a walled pavilion whose doors are 2.5 to 2.8 m wide and lie on that axis; the
    // straight line from the start ran into the entrance post and the line to checkpoint 2 into the
    // exit post, so the rider stopped inside with four turrets firing (user report, 22:33 log).
    // The beacon now leads onto the gate's axis well before the gate (pure pursuit with a lookahead)
    // and, after a gate or a respawn at one, straight on along its axis for ExitLength metres.
    private const float ExitLength = 14f;
    private static bool _exitOn;
    private static Vector3 _exitPoint, _exitDir;
    private static float _exitUntil;

    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    private static void StartExit(Cp cp)
    {
        var f = Flat(cp.C.transform.forward);
        if (f.sqrMagnitude < 0.25f || _vm == null || _vm.newVehicle == null) return;
        f.Normalize();
        var car = _vm.newVehicle.transform;
        var body = _vm.newVehicle.GetComponent<Rigidbody>();
        var heading = body != null && body.velocity.sqrMagnitude > 1f ? body.velocity : car.forward;
        _exitDir = Vector3.Dot(Flat(heading), f) >= 0f ? f : -f;
        _exitPoint = PositionOf(cp);
        _exitUntil = Time.unscaledTime + 8f;
        _exitOn = true;
    }

    /// <summary>The point the beacon sounds from: on the way out of the last gate, then onto the next gate's axis.</summary>
    private static Vector3 AimFor(Cp next, Vector3 car)
    {
        var target = PositionOf(next);
        if (_exitOn)
        {
            var rel = Flat(car - _exitPoint);
            var b = Vector3.Dot(rel, _exitDir);
            var side = (rel - _exitDir * b).magnitude;
            if (b < ExitLength && side < 6f && Time.unscaledTime < _exitUntil)
                return _exitPoint + _exitDir * (Mathf.Max(b, 0f) + 6f);
            _exitOn = false;
        }
        var f = Flat(next.C.transform.forward);
        if (f.sqrMagnitude < 0.25f) return target;
        f.Normalize();
        var r = Flat(car - target);
        var along = Vector3.Dot(r, f);
        var through = along > 0f ? -f : f;
        var a = Mathf.Abs(along);
        var lateral = (r - f * along).magnitude;
        if (a < 3f || lateral > a * 2f + 10f) return target;
        var look = Mathf.Clamp(a * 0.4f, 6f, 20f);
        return target - through * Mathf.Max(a - look, 0f);
    }

    // ---- roads ---------------------------------------------------------------------------
    // On Road Trip (user log 23:06) the beacon pointed straight at checkpoint 1, 865 m away through a
    // town; two minutes of driving into houses and garages got the car 1 m closer. The road there
    // is 954 m long and reaches every checkpoint. RoadMap finds the roads; the beacon follows the
    // route along them and bends are called ahead, as a sighted driver reads them off the screen.

    private static Route _route;
    private static int _routeCp = -1, _routePending, _routeIdx = -1;
    private static float _routeNextAsk, _offSince = -1f;
    private static bool _offRoad;
    private static readonly List<P2> _called = new List<P2>();

    private static void RoadsStart()
    {
        _route = null; _routeCp = -1; _routePending = 0; _routeIdx = -1; _routeNextAsk = 0f;
        _offSince = -1f; _offRoad = false;
        _called.Clear();
        var course = new List<Vector3> { _vm.newVehicle.transform.position };
        foreach (var cp in _cps) if (cp.C != null) course.Add(PositionOf(cp));
        RoadMap.Prepare(_vm.gameObject.scene.name, course);
    }

    private static void RoadTick(Vector3 car, Cp next, bool active)
    {
        if (RoadMap.Grid == null || next == null || !(Settings.Roads || Settings.Corners)) { _route = null; return; }
        var now = Time.unscaledTime;
        if (_routePending != 0 && RoadMap.TakeResult(_routePending, out var r))
        {
            _routePending = 0;
            var straight = Flat(PositionOf(next) - car).magnitude;
            if (r != null && _routeCp == next.Number && r.OnRoad >= 0.6f && r.Length <= straight * 2f + 150f)
            {
                _route = r; _routeIdx = -1;
                Log.Append("cues.log", "route to " + next.Number + ": " + Mathf.RoundToInt(r.Length) + " m, straight " + Mathf.RoundToInt(straight) +
                    " m, on road " + Mathf.RoundToInt(r.OnRoad * 100f) + "%, " + r.Corners.Count + " bends");
            }
            else
            {
                _route = null;
                _routeNextAsk = now + 6f;
                Log.Append("cues.log", "route to " + next.Number + " not used" + (r == null ? ", none found" :
                    ": " + Mathf.RoundToInt(r.Length) + " m, straight " + Mathf.RoundToInt(straight) + " m, on road " + Mathf.RoundToInt(r.OnRoad * 100f) + "%"));
            }
        }
        var p = new P2(car.x, car.z);
        var off = 0f;
        if (_route != null)
        {
            _routeIdx = _route.Nearest(p, _routeIdx, out off);
            if (off > 20f) _routeIdx = _route.Nearest(p, -1, out off);
        }
        var changed = _routeCp != next.Number;
        if (changed) { _route = null; _routeNextAsk = 0f; }
        var need = changed || _route == null || off > 15f;
        if (need && _routePending == 0 && now >= _routeNextAsk && RoadMap.Request(car, PositionOf(next), out var id))
        {
            _routePending = id;
            _routeCp = next.Number;
            _routeNextAsk = now + 1.5f;
        }
        if (_route == null || !active || !Settings.Corners) { _offSince = -1f; return; }

        var sNear = _route.S[_routeIdx];
        var reach = Mathf.Max(40f, Terrain.Speed * 3.5f);
        foreach (var c in _route.Corners)
        {
            var ahead = c.S - sNear;
            if (ahead < 8f || ahead > reach || Called(c.Where)) continue;
            _called.Add(c.Where);
            var text = RaceFormat.Corner(c.Angle, ahead);
            Log.Append("cues.log", "bend: " + text + " (" + Mathf.RoundToInt(c.Angle) + " degrees)");
            Speech.Say(text, false);
            break;
        }

        if (!RoadMap.Grid.Near(car.x, car.z))
        {
            if (_offSince < 0f) _offSince = now;
            if (!_offRoad && now - _offSince > 1.5f) { _offRoad = true; Speech.Say(Strings.OffRoad, false); Log.Append("cues.log", "off road"); }
        }
        else
        {
            _offSince = -1f;
            if (_offRoad) { _offRoad = false; Speech.Say(Strings.OnRoad, false); Log.Append("cues.log", "on road"); }
        }
    }

    private static bool Called(P2 where)
    {
        foreach (var c in _called) if ((c - where).Length < 20f) return true;
        return false;
    }

    /// <summary>A point ahead on the road route, or null near its end (the gate guidance takes over).</summary>
    private static Vector3? RoadAim(Vector3 car)
    {
        if (!Settings.Roads || _route == null || _routeIdx < 0) return null;
        var sNear = _route.S[_routeIdx];
        if (_route.Length - sNear < 30f) return null;
        var look = Mathf.Clamp(Terrain.Speed, 8f, 25f);
        var a = _route.At(sNear + look);
        return new Vector3(a.X, car.y, a.Z);
    }

    /// <summary>
    /// Bolts and other weapons take RiderDismount.riderHealth (a bolt 10 to 20, a head shot 100); at 0
    /// the rider is thrown off. A respawn sets it back to 100. Hits are spoken as they land, a few
    /// close together as one.
    /// </summary>
    private static void Health(float now)
    {
        var h = RiderDismount.riderHealth;
        if (_health < 0f || h > _health) { _health = h; return; }
        if (h < _health)
        {
            if (_hitStart < 0f) _hitStart = now;
            _health = h;
        }
        if (_hitStart >= 0f && now - _hitStart >= 0.05f)
        {
            _hitStart = -1f;
            Log.Append("cues.log", "hit, health " + Mathf.RoundToInt(h));
            RaceCues.Hit(h);
        }
    }

    private static void Crash(float now)
    {
        var off = RiderDismount.riderIsDismounted;
        if (off && !_dismounted && !Checkpoint.finishLineReached)
        {
            var why = now - _ejectPressed < 1.5f ? Strings.Ejected : RiderDismount.riderHealth <= 0f ? Strings.CrashedHealth : Strings.Crashed;
            Log.Append("cues.log", "crash: " + why + " health " + Mathf.RoundToInt(RiderDismount.riderHealth) +
                ", speed " + Mathf.RoundToInt(Terrain.Speed) + " m/s" +
                (Terrain.ObstacleFound ? ", obstacle " + Terrain.ObstacleName + " in " + Terrain.ObstacleTime.ToString("0.0") + " s" : "") +
                (Terrain.Nearest.Found ? ", nearest hazard " + Terrain.Nearest.Kind + " " + Terrain.Nearest.Name + " at " + Mathf.RoundToInt(Terrain.Nearest.Distance) + " m" : ""));
            if (Settings.RaceAnnouncements) Speech.Say(why);
        }
        _dismounted = off;
    }

    private static void Stunts()
    {
        if (_stunter == null) return;
        var s = _stunter.stuntString ?? "";
        if (s.Length > 0 && _stunt.Length == 0) _stuntStartScore = _stunter.score;
        // Just after a spawn the game measures a "jump" from where the last run ended ("Jump: 738 m").
        if (Time.unscaledTime - _introTime < 2f) { _stunt = s; _stuntStartScore = _stunter.score; return; }
        if (s.Length == 0 && _stunt.Length > 0)
        {
            if (Settings.Stunts && _stunter.score > _stuntStartScore && !RiderDismount.riderIsDismounted && RaceFormat.StuntWorthSaying(_stunt))
                Speech.Say(TextClean.Clean(_stunt), false);
        }
        _stunt = s;
    }

    private static void CollectSigns()
    {
        var track = _vm.gameObject.scene.name;
        if (track != _signTrack) { _signTrack = track; _signsRead.Clear(); }
        _signs.Clear();
        foreach (var canvas in UnityEngine.Object.FindObjectsOfType<Canvas>())
        {
            if (canvas == null || canvas.renderMode != RenderMode.WorldSpace || !canvas.isRootCanvas) continue;
            if (canvas.GetComponentInParent<Checkpoint>() != null || canvas.transform.root.GetComponentInChildren<Checkpoint>(true) != null) continue;
            var texts = new List<string>();
            foreach (var t in canvas.GetComponentsInChildren<Text>(false)) texts.Add(t.text);
            var text = TextClean.Clean(TextClean.Join(texts));
            if (TextClean.Blank(text)) continue;
            var p = canvas.transform.position;
            _signs.Add(new SignInfo
            {
                Key = canvas.transform.root.name + "@" + Mathf.RoundToInt(p.x) + "," + Mathf.RoundToInt(p.z),
                Text = text,
                T = canvas.transform
            });
        }
        Log.Debug("race",  + _signs.Count + " signs");
    }

    private static void Signs()
    {
        if (!Settings.Signs || _signs.Count == 0) return;
        var car = _vm.newVehicle.transform.position;
        foreach (var s in _signs)
        {
            if (s.T == null || !s.T.gameObject.activeInHierarchy || _signsRead.Contains(s.Key)) continue;
            var d = s.T.position - car;
            d.y = 0;
            if (d.magnitude > SignRange) continue;
            _signsRead.Add(s.Key);
            Speech.Say(string.Format(Strings.Sign, s.Text), false);
        }
    }

    // ---- keys ----------------------------------------------------------------------------

    private static bool Ready()
    {
        if (_vm != null && _introDone && _vm.newVehicle != null) return true;
        Speech.Say(Strings.NotRacing);
        return false;
    }

    /// <summary>Home: the next checkpoint's number, distance, direction and height.</summary>
    public static void SayWhere()
    {
        if (!Ready()) return;
        var next = Next();
        if (next == null) { Speech.Say(Strings.NoCheckpoint); return; }
        var parts = new List<string> { Name(next) };
        if (next.Save) parts.Add(Strings.SavePoint);
        parts.Add(WhereIs(next));
        if (_route != null && _routeIdx >= 0 && _routeCp == next.Number)
        {
            _route.Nearest(new P2(_vm.newVehicle.transform.position.x, _vm.newVehicle.transform.position.z), _routeIdx, out var off);
            parts.Add(string.Format(Strings.ByRoad, Mathf.RoundToInt(_route.Length - _route.S[_routeIdx] + off)));
        }
        Speech.Say(TextClean.Join(parts));
    }

    /// <summary>G: the nearest hazard, what kind and where.</summary>
    public static void SayHazard()
    {
        if (!Ready()) return;
        var h = Terrain.Nearest;
        if (!h.Found) { Speech.Say(Strings.NoHazard); return; }
        var car = _vm.newVehicle.transform;
        var kind = h.Kind == HazardKind.Explosive ? Strings.HazardExplosive
            : h.Kind == HazardKind.Shooter ? Strings.HazardShooter
            : h.Kind == HazardKind.Blade ? Strings.HazardBlade
            : h.Kind == HazardKind.Laser ? Strings.HazardLaser
            : h.Kind == HazardKind.Bolt ? Strings.HazardBolt
            : Strings.HazardMoving;
        var to = h.Point - car.position;
        Speech.Say(kind + ", " + RaceFormat.Where(new Vector3(to.x, 0, to.z).magnitude, h.Bearing, to.y));
    }

    /// <summary>T: race time, next checkpoint of the total, best time.</summary>
    public static void SayTime()
    {
        if (!Ready()) return;
        var parts = new List<string>();
        var time = _vm.timerText != null ? _vm.timerText.text : "";
        if (!TextClean.Blank(time)) parts.Add(string.Format(Strings.TimeIs, TextClean.SpeakTime(time)));
        var next = Next();
        if (next != null) parts.Add(string.Format(Strings.NextIs, Name(next)));
        var best = _vm.fastestTimeText != null ? _vm.fastestTimeText.text : "";
        if (!TextClean.Blank(best) && !TextClean.IsZeroTime(best)) parts.Add(string.Format(Strings.BestTime, TextClean.SpeakTime(best)));
        Speech.Say(TextClean.Join(parts));
    }

    /// <summary>H: the rider's health.</summary>
    public static void SayHealth()
    {
        if (!Ready()) return;
        Speech.Say(string.Format(Strings.HealthIs, Mathf.Max(0, Mathf.RoundToInt(RiderDismount.riderHealth))));
    }

    /// <summary>B: speed, boost, and the gear when the HUD shows one.</summary>
    public static void SaySpeed()
    {
        if (!Ready()) return;
        var parts = new List<string>();
        if (_vm.speedText != null) parts.Add(RaceFormat.Speed(_vm.speedText.text));
        if (_vm.boostMeter != null) parts.Add(RaceFormat.Percent(_vm.boostMeter.value));
        if (_vm.gearText != null && _vm.gearText.isActiveAndEnabled) parts.Add(TextClean.Clean(_vm.gearText.text));
        Speech.Say(TextClean.Join(parts));
    }

    /// <summary>Y: on the ground or in the air, upside down, pitch and roll.</summary>
    public static void SayAttitude()
    {
        if (!Ready()) return;
        var car = _vm.newVehicle.transform;
        var vp = _vm.newVehicle.GetComponent<VehicleParent>();
        var grounded = vp != null && vp.groundedWheels > 0;
        var pitch = Mathf.Asin(Mathf.Clamp(car.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        var roll = -Mathf.Asin(Mathf.Clamp(car.right.y, -1f, 1f)) * Mathf.Rad2Deg;
        var text = RaceFormat.Attitude(grounded, car.up.y < 0f, pitch, roll);
        if (RiderDismount.riderIsDismounted) text = Strings.RiderOff + ", " + text;
        Speech.Say(text);
    }
}
