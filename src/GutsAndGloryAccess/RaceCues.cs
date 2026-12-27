using System.Collections.Generic;
using UnityEngine;

namespace GutsAndGloryAccess;

/// <summary>
/// Race sounds, played by CueSynth on CalmSynth's instrument models (patches built by
/// tools/make_cues.sh). Each answers one question, on its own instrument and register:
/// - Where next? Marimba (marimba.calmsynth) from the next checkpoint's direction, faster as it gets
///   closer (0.12 s at it to 0.72 s from 150 m). E5 ahead, D5 beside, B4 behind (and quieter). A save
///   point alternates E and A, the finish rolls E G# B.
/// - Where does the ground end beside me? A held cello note on each side with an edge within 6 m:
///   C3 on the left, G3 on the right, louder the closer. Both together are an open fifth: a narrow way.
/// - Does the ground end ahead? A flute (flute.calmsynth) from the way you are going while the ground
///   drops more than 1.5 m below the highest point on the way within 1.5 s of travel; louder as you
///   reach it, bent lower for a deeper drop (an octave at 30 m). D5 for a plain drop, G5 when the
///   ground rises first: a ramp to jump from.
/// - Am I about to hit something? A low tom (drum.calmsynth) from the obstacle's side, repeating
///   faster as the time to reach it falls from 2.5 s.
/// - How am I flying? In the air (no wheel down, more than 0.7 m up, for 0.15 s) a clarinet holds D4,
///   bent up when the nose is up and down when it is down (12 semitones at 90 degrees), panned to the
///   side you are rolled. Level, it adds the fifth (A4): ready to land. Upside down, a clashing E flat.
/// - What is dangerous near? Each kind on its own sound, from its direction, louder nearer:
///   turrets and lasers within 40 m hum like a laser (laser.calmsynth, A3), and each shot restarts
///   the note so it zaps down two octaves; bolts flying at you within 30 m are rushing wind
///   (whoosh.calmsynth, filtered noise) whistling higher as they close in; explosives within 30 m beep
///   like a time bomb on A5 (bomb.calmsynth, a square wave, every 0.5 s far to 0.12 s close);
///   anything else moving or spinning within 35 m is a high violin tremolo (violin.calmsynth).
/// - Bells (bell.calmsynth): passing a checkpoint strums C E G, a save point C E G C E, the finish
///   the whole F chord.
/// All but the bells stop while the rider is off, paused, or before the intro. Changes go to cues.log.
/// </summary>
internal static class RaceCues
{
    private const float Range = 150f;
    private const int Ahead = 76; // E5

    /// <summary>A held note that starts after its condition holds 0.15 s and stops after it lapses 0.25 s.</summary>
    private sealed class Held
    {
        public CueSynth.Cue Cue;
        public string Name;
        private int _key = -1;
        private float _since, _lapsed;
        private bool _want;

        public bool On { get { return _key >= 0; } }

        public void Set(bool want, int key, float volume, float pan, float now, string detail = null)
        {
            if (Cue == null) return;
            if (want != _want) { _want = want; _since = now; }
            if (want)
            {
                Cue.Level(volume, pan);
                if (_key < 0 && now - _since >= 0.15f)
                {
                    Cue.NoteOn(key, 0.8f);
                    _key = key;
                    Log.Append("cues.log", Name + " on" + (detail != null ? " " + detail : ""));
                }
                else if (_key >= 0 && key != _key)
                {
                    Cue.NoteOff(_key);
                    Cue.NoteOn(key, 0.8f);
                    _key = key;
                }
                _lapsed = now;
            }
            else if (_key >= 0 && now - _lapsed >= 0.25f) Stop();
        }

        /// <summary>Lets the held note go and strikes it again at once (a turret's zap).</summary>
        public void Restart()
        {
            if (_key < 0 || Cue == null) return;
            Cue.NoteOff(_key);
            Cue.NoteOn(_key, 0.8f);
        }

        public void Stop()
        {
            if (_key >= 0 && Cue != null)
            {
                Cue.NoteOff(_key);
                Log.Append("cues.log", Name + " off");
            }
            _key = -1;
            _want = false;
        }
    }

    /// <summary>A repeating struck note.</summary>
    private sealed class Beat
    {
        public CueSynth.Cue Cue;
        public float Next;
        public int Held = -1;
        public float ReleaseAt;

        public void Hit(int key, float velocity, float now, float gate)
        {
            if (Cue == null) return;
            if (Held >= 0) Cue.NoteOff(Held);
            Cue.NoteOn(key, velocity);
            Held = key;
            ReleaseAt = now + gate;
        }

        public void Tick(float now)
        {
            if (Held >= 0 && now >= ReleaseAt && Cue != null) { Cue.NoteOff(Held); Held = -1; }
        }

        public void Stop()
        {
            if (Held >= 0 && Cue != null) Cue.NoteOff(Held);
            Held = -1;
            Next = 0;
        }
    }

    private static bool _loaded;
    private static CueSynth.Cue _bell;
    private static readonly Beat _beacon = new Beat(), _drum = new Beat(), _tremolo = new Beat(), _tick = new Beat();
    private static readonly Held _whoosh = new Held { Name = "bolt" }, _laser = new Held { Name = "turret" }, _buzz = new Held { Name = "saw" };
    private static int _shots;
    private static CueSynth.Cue _hit;
    private static string _hazardLog;
    private static readonly Held _edgeL = new Held { Name = "edge left" }, _edgeR = new Held { Name = "edge right" };
    private static readonly Held _drop = new Held { Name = "drop ahead" };
    private static readonly Held _air = new Held { Name = "air" }, _airFifth = new Held { Name = "air level" };
    private static int _beat;
    private static bool _finished;
    private static float _airborneSince = -1f;
    private static bool _obstacleLogged;

    private struct Pending { public CueSynth.Cue Cue; public float At; public int Key; public float Velocity; public bool Off; }
    private static readonly List<Pending> _pending = new List<Pending>();

    private static float Master { get { return Settings.CueVolume * 0.25f * 0.7f; } }

    /// <summary>Opens the patches; the engine's first open takes about 190 ms, so this runs at start-up.</summary>
    public static void EnsureLoaded()
    {
        if (_loaded || !CueSynth.Available) return;
        _loaded = true;
        _beacon.Cue = CueSynth.Load("marimba");
        _bell = CueSynth.Load("bell");
        _edgeL.Cue = CueSynth.Load("cello");
        _edgeR.Cue = CueSynth.Load("cello");
        _drop.Cue = CueSynth.Load("flute");
        _drum.Cue = CueSynth.Load("drum");
        _air.Cue = CueSynth.Load("clarinet");
        _airFifth.Cue = _air.Cue;
        _tremolo.Cue = CueSynth.Load("violin");
        _whoosh.Cue = CueSynth.Load("whoosh");
        _laser.Cue = CueSynth.Load("laser");
        _tick.Cue = CueSynth.Load("bomb");
        _hit = CueSynth.Load("hit");
        _buzz.Cue = CueSynth.Load("buzzsaw");
    }

    public static void OnSceneLoaded() { StopAll(); _finished = false; }

    /// <summary>Per frame from RaceWatch while a vehicle is spawned. next: null when there is none.</summary>
    /// <param name="next">The next checkpoint (the beacon's speed follows its distance).</param>
    /// <param name="aim">Where the beacon sounds from: on the line through the gates (RaceWatch.AimFor).</param>
    public static void Tick(bool active, Transform car, bool grounded, Vector3? next, Vector3? aim, bool save, bool finish)
    {
        EnsureLoaded();
        var now = Time.unscaledTime;
        RunPending(now);
        _beacon.Tick(now); _drum.Tick(now); _tremolo.Tick(now); _tick.Tick(now);

        if (Checkpoint.finishLineReached && !_finished)
        {
            _finished = true;
            Strum(new[] { 65, 69, 72, 77, 81, 84 }, 0.07f, 1.8f);
        }

        if (!active || Master <= 0f) { StopAll(); return; }
        Terrain.Tick();

        Beacon(now, car, next, aim ?? next, save, finish);
        Edges(now);
        Drop(now);
        Obstacle(now);
        Air(now, car, grounded);
        Hazard(now);
    }

    private static float Pan(float bearing) { return Mathf.Sin(bearing * Mathf.Deg2Rad); }

    /// <summary>
    /// Panned harder than the other cues near the centre (square root of the angle) so a few degrees
    /// off the line can be heard: lining up for a 2.5 m doorway needs that.
    /// </summary>
    private static float BeaconPan(float angle)
    {
        var a = Mathf.Clamp(angle, -90f, 90f) / 90f;
        if (Mathf.Abs(angle) > 90f) a = Mathf.Sign(angle) * (180f - Mathf.Abs(angle)) / 90f;
        return Mathf.Sign(a) * Mathf.Sqrt(Mathf.Abs(a));
    }

    private static void Beacon(float now, Transform car, Vector3? next, Vector3? aim, bool save, bool finish)
    {
        if (_beacon.Cue == null || next == null || aim == null || !Settings.Beacon) { _beacon.Stop(); return; }
        var to = aim.Value - car.position;
        var flat = new Vector3(to.x, 0f, to.z);
        var toNext = next.Value - car.position;
        var fwd = new Vector3(car.forward.x, 0f, car.forward.z);
        var angle = fwd.sqrMagnitude < 0.0001f ? 0f : Vector3.Angle(fwd, flat);
        if (fwd.sqrMagnitude >= 0.0001f && Vector3.Cross(fwd, flat).y < 0) angle = -angle;
        var dist = new Vector3(toNext.x, 0f, toNext.z).magnitude;
        var near = Mathf.Clamp01(1f - dist / Range);
        var behind = Mathf.Abs(angle) > 112.5f;
        _beacon.Cue.Level((0.2f + 0.8f * near * near) * (behind ? 0.8f : 1f) * Master, BeaconPan(angle));

        if (now < _beacon.Next) return;
        var interval = 0.12f + 0.6f * Mathf.Clamp01(dist / Range);
        _beacon.Next = now + interval;
        var key = Ahead - (behind ? 5 : Mathf.Abs(angle) > 67.5f ? 2 : 0);
        if (finish) key += new[] { 0, 4, 7 }[_beat % 3];
        else if (save && _beat % 2 == 1) key += 5;
        _beat++;
        _beacon.Hit(key, 0.8f, now, Mathf.Min(0.15f, interval * 0.6f));
    }

    private static void Edges(float now)
    {
        var on = Settings.Edges;
        var l = Terrain.Left; var r = Terrain.Right;
        _edgeL.Set(on && l.Found, 48, EdgeVolume(l.Distance), -0.85f, now, l.Found ? Mathf.RoundToInt(l.Distance) + " m" : null);
        _edgeR.Set(on && r.Found, 55, EdgeVolume(r.Distance), 0.85f, now, r.Found ? Mathf.RoundToInt(r.Distance) + " m" : null);
    }

    private static float EdgeVolume(float d)
    {
        var near = Mathf.Clamp01(1f - (d - 0.5f) / 5.5f);
        return (0.25f + 0.75f * near * near) * Master;
    }

    private static void Drop(float now)
    {
        var want = Settings.DropAhead && Terrain.DropFound && Terrain.Speed > 2f;
        if (!want) { _drop.Set(false, 74, 0, 0, now); return; }
        var t = Terrain.DropDistance / Mathf.Max(Terrain.Speed, 0.1f);
        var near = 1f - Mathf.Clamp01((t - 0.3f) / 2.2f);
        var semis = Mathf.Lerp(0f, 12f, Mathf.Clamp01(Terrain.DropDepth / 30f));
        _drop.Set(true, Terrain.DropIsRamp ? 79 : 74, (0.3f + 0.7f * near) * Master, Pan(Terrain.DropBearing), now,
            (Terrain.DropIsRamp ? "ramp " : "") + Mathf.RoundToInt(Terrain.DropDistance) + " m ahead, " + Mathf.RoundToInt(Terrain.DropDepth) + " m deep");
        _drop.Cue?.Bend(-semis / 12f);
    }

    private static void Obstacle(float now)
    {
        if (_drum.Cue == null || !Settings.Obstacles || !Terrain.ObstacleFound) { _obstacleLogged = false; return; }
        if (!_obstacleLogged)
        {
            _obstacleLogged = true;
            Log.Append("cues.log", "obstacle " + Terrain.ObstacleName + " in " + Terrain.ObstacleTime.ToString("0.0") + " s");
        }
        var t = Terrain.ObstacleTime;
        var near = 1f - Mathf.Clamp01((t - 0.2f) / 2.3f);
        _drum.Cue.Level((0.35f + 0.65f * near) * Master, Pan(Terrain.ObstacleBearing));
        if (now < _drum.Next) return;
        _drum.Next = now + Mathf.Lerp(0.45f, 0.09f, near);
        _drum.Hit(45, 0.6f + 0.4f * near, now, 0.05f);
    }

    private static void Air(float now, Transform car, bool grounded)
    {
        var up = !grounded && Terrain.HeightAboveGround > 0.7f;
        if (!up) _airborneSince = -1f;
        else if (_airborneSince < 0f) _airborneSince = now;
        var want = Settings.AirTone && up && now - _airborneSince >= 0.15f;
        var pitch = Mathf.Asin(Mathf.Clamp(car.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        var roll = -Mathf.Asin(Mathf.Clamp(car.right.y, -1f, 1f)) * Mathf.Rad2Deg;
        var upside = car.up.y < 0f;
        var level = !upside && Mathf.Abs(pitch) < 12f && Mathf.Abs(roll) < 12f;
        var vol = 0.55f * Master;
        var pan = Mathf.Clamp(roll / 60f, -1f, 1f);
        _air.Set(want, 62, vol, pan, now);
        _airFifth.Set(want && (level || upside), upside ? 63 : 69, vol, pan, now, upside ? "upside down" : "level");
        if (want) _air.Cue?.Bend(Mathf.Clamp(pitch / 90f, -1f, 1f));
    }

    private static void Hazard(float now)
    {
        var on = Settings.Hazards;
        var log = Terrain.Nearest.Found ? Terrain.Nearest.Kind + " " + Terrain.Nearest.Name : null;
        if (log != _hazardLog) { _hazardLog = log; if (log != null) Log.Append("cues.log", "hazard " + log + " at " + Mathf.RoundToInt(Terrain.Nearest.Distance) + " m"); }

        // Moving or spinning things: a high violin tremolo, bent up as it closes in.
        var m = Terrain.Mover;
        if (on && m.Found && _tremolo.Cue != null)
        {
            _tremolo.Cue.Level(Near(m, 35f) * Master, Pan(m.Bearing));
            _tremolo.Cue.Bend(Mathf.Clamp01(m.Closing / 15f) * 5f / 12f);
            if (now >= _tremolo.Next) { _tremolo.Next = now + 0.075f; _tremolo.Hit(84, 0.7f, now, 0.06f); }
        }

        // Bolts in flight: rushing wind, whistling higher as one closes in faster.
        var b = Terrain.Bolt;
        _whoosh.Set(on && b.Found, 69, Near(b, 30f) * 1.2f * Master, Pan(b.Bearing), now, b.Found ? b.Name : null);
        if (b.Found) _whoosh.Cue?.Bend(Mathf.Clamp01(b.Closing / 50f) * 7f / 12f);

        // Turrets and lasers: a laser hum from the nearest; each shot restarts it with a falling zap.
        var t = Terrain.Turret;
        _laser.Set(on && t.Found, 57, Near(t, 40f) * Master, Pan(t.Bearing), now, t.Found ? t.Name : null);
        if (Terrain.Shots != _shots)
        {
            _shots = Terrain.Shots;
            if (on && _laser.On) _laser.Restart();
        }

        // Spinning saws: a buzz saw on A4 from the next saw mill on your line, bent down as far as an
        // octave as its nearest blade swings out of your path (0.8 m to 4.8 m off the line), louder
        // when a blade is in the way. A turning arm swoops up and down; go just after it falls.
        var s = Terrain.Saw;
        var clear = s.Found ? Mathf.Clamp01((Mathf.Abs(s.Lateral) - 0.8f) / 4f) : 1f;
        var sawNear = s.Found ? Mathf.Clamp01(1f - s.Distance / 25f) : 0f;
        _buzz.Set(on && s.Found, 69, (0.25f + 0.75f * sawNear) * (0.35f + 0.65f * (1f - clear)) * Master, Pan(s.Bearing), now, s.Found ? s.Name : null);
        if (s.Found) _buzz.Cue?.Bend(-clear);

        // Explosives: a time bomb beeping on A5, a square wave, faster nearer.
        var e = Terrain.Bomb;
        if (on && e.Found && _tick.Cue != null)
        {
            var near = Mathf.Clamp01(1f - e.Distance / 30f);
            _tick.Cue.Level(Near(e, 30f) * Master, Pan(e.Bearing));
            if (now >= _tick.Next)
            {
                _tick.Next = now + Mathf.Lerp(0.5f, 0.12f, near);
                _tick.Hit(81, 0.8f, now, 0.08f);
            }
        }
    }

    private static float Near(Terrain.Threat t, float range)
    {
        if (!t.Found) return 0f;
        var near = Mathf.Clamp01(1f - t.Distance / range);
        var behind = Mathf.Abs(t.Bearing) > 112.5f;
        return (0.2f + 0.8f * near * near) * (behind ? 0.8f : 1f);
    }

    /// <summary>
    /// The rider was hit: one note on the FM piano (hit.calmsynth) at the health left, C5 at 100 down
    /// to C4 at 0, a semitone about every 8 points.
    /// </summary>
    public static void Hit(float health)
    {
        EnsureLoaded();
        if (_hit == null || !Settings.HealthNotes || Master <= 0f) return;
        var key = 60 + Mathf.RoundToInt(12f * Mathf.Clamp01(health / 100f));
        _hit.Level(Master, 0f);
        var now = Time.unscaledTime;
        _pending.Add(new Pending { Cue = _hit, At = now, Key = key, Velocity = 0.8f });
        _pending.Add(new Pending { Cue = _hit, At = now + 0.5f, Key = key, Off = true });
    }

    /// <summary>A checkpoint was passed (not the finish, which rings on its own).</summary>
    public static void Passed(bool save)
    {
        EnsureLoaded();
        Strum(save ? new[] { 72, 76, 79, 84, 88 } : new[] { 72, 76, 79 }, 0.05f, save ? 0.9f : 0.5f);
    }

    private static void Strum(int[] keys, float gap, float hold)
    {
        if (_bell == null || Master <= 0f || !Settings.CheckpointSounds) return;
        _bell.Level(Master * 1.8f, 0f); // the bell patch peaks at half the others' level
        var now = Time.unscaledTime;
        for (var i = 0; i < keys.Length; i++)
        {
            _pending.Add(new Pending { Cue = _bell, At = now + i * gap, Key = keys[i], Velocity = 0.75f });
            _pending.Add(new Pending { Cue = _bell, At = now + i * gap + hold, Key = keys[i], Off = true });
        }
    }

    private static void RunPending(float now)
    {
        for (var i = _pending.Count - 1; i >= 0; i--)
        {
            var p = _pending[i];
            if (p.At > now) continue;
            if (p.Off) p.Cue.NoteOff(p.Key); else p.Cue.NoteOn(p.Key, p.Velocity);
            _pending.RemoveAt(i);
        }
    }

    private static void StopAll()
    {
        if (_air.On) _air.Cue?.Bend(0f);
        if (_drop.On) _drop.Cue?.Bend(0f);
        if (_whoosh.On) _whoosh.Cue?.Bend(0f);
        _beacon.Stop(); _drum.Stop(); _tremolo.Stop(); _tick.Stop();
        _edgeL.Stop(); _edgeR.Stop(); _drop.Stop(); _air.Stop(); _airFifth.Stop();
        _whoosh.Stop(); _laser.Stop(); _buzz.Stop();
        _hazardLog = null;
        _airborneSince = -1f;
        _obstacleLogged = false;
    }

    /// <summary>Outside a race: let pending bells finish, keep everything else quiet.</summary>
    public static void Idle()
    {
        RunPending(Time.unscaledTime);
        StopAll();
    }
}
