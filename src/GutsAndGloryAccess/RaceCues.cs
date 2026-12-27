using System.Collections.Generic;
using UnityEngine;

namespace GutsAndGloryAccess;

/// <summary>
/// Race sounds, played by CueSynth:
/// - Beacon (pulse.calmsynth): a short pluck from the next checkpoint's direction, repeating faster
///   as it gets closer (0.12 s at the checkpoint to 0.72 s at 150 m and beyond). Pan follows the
///   bearing; behind is 5 semitones lower and quieter, beside 2 lower. A save checkpoint alternates
///   the note with its fourth, the finish rolls a major triad. Volume 0.2 + 0.8 * (1 - d/150)^2.
///   Silent while the rider is off, paused, or before the intro.
/// - Bells (bell.calmsynth): passing a checkpoint strums C E G, a save point C E G C E, the finish
///   the whole F chord.
/// </summary>
internal static class RaceCues
{
    private const float Range = 150f;
    private const int Ahead = 76; // E5

    private static bool _loaded;
    private static CueSynth.Cue _pulse, _bell;
    private static float _nextBeat;
    private static int _beat;
    private static int _heldKey = -1;
    private static float _releaseAt;
    private static bool _finished;

    private struct Pending { public float At; public int Key; public float Velocity; public bool Off; }
    private static readonly List<Pending> _pending = new List<Pending>();

    private static float Master
    {
        get { return Settings.CueVolume * 0.25f * 0.7f; }
    }

    /// <summary>Opens the patches; the engine's first open takes about 190 ms, so this runs at start-up.</summary>
    public static void EnsureLoaded()
    {
        if (_loaded || !CueSynth.Available) return;
        _loaded = true;
        _pulse = CueSynth.Load("pulse");
        _bell = CueSynth.Load("bell");
    }

    public static void OnSceneLoaded() { StopBeacon(); _finished = false; }

    /// <summary>Per frame from RaceWatch while a vehicle is spawned. next: null when there is none.</summary>
    public static void Tick(bool active, Vector3 carPos, Vector3 carForward, Vector3? next, bool save, bool finish)
    {
        EnsureLoaded();
        var now = Time.unscaledTime;
        RunPending(now);

        if (Checkpoint.finishLineReached && !_finished)
        {
            _finished = true;
            Strum(_bell, new[] { 65, 69, 72, 77, 81, 84 }, 0.07f, 1.8f);
        }

        if (_heldKey >= 0 && now >= _releaseAt) { _pulse?.NoteOff(_heldKey); _heldKey = -1; }
        if (_pulse == null || !active || next == null || !Settings.Beacon || Master <= 0f) { StopBeacon(); return; }

        var to = next.Value - carPos;
        var flat = new Vector3(to.x, 0f, to.z);
        var fwd = new Vector3(carForward.x, 0f, carForward.z);
        var angle = fwd.sqrMagnitude < 0.0001f ? 0f : Vector3.Angle(fwd, flat);
        if (fwd.sqrMagnitude >= 0.0001f && Vector3.Cross(fwd, flat).y < 0) angle = -angle;
        var dist = flat.magnitude;
        var near = Mathf.Clamp01(1f - dist / Range);
        var behind = Mathf.Abs(angle) > 112.5f;
        var vol = (0.2f + 0.8f * near * near) * (behind ? 0.8f : 1f) * Master;
        _pulse.Level(vol, Mathf.Sin(angle * Mathf.Deg2Rad));

        if (now < _nextBeat) return;
        var interval = 0.12f + 0.6f * Mathf.Clamp01(dist / Range);
        _nextBeat = now + interval;

        var key = Ahead - (behind ? 5 : Mathf.Abs(angle) > 67.5f ? 2 : 0);
        if (finish) key += new[] { 0, 4, 7 }[_beat % 3];
        else if (save && _beat % 2 == 1) key += 5;
        _beat++;
        if (_heldKey >= 0) _pulse.NoteOff(_heldKey);
        _pulse.NoteOn(key, 0.8f);
        _heldKey = key;
        _releaseAt = now + Mathf.Min(0.08f, interval * 0.5f);
    }

    /// <summary>A checkpoint was passed (not the finish, which rings on its own).</summary>
    public static void Passed(bool save)
    {
        EnsureLoaded();
        if (!Settings.CheckpointSounds || Master <= 0f) return;
        Strum(_bell, save ? new[] { 72, 76, 79, 84, 88 } : new[] { 72, 76, 79 }, 0.05f, save ? 0.9f : 0.5f);
    }

    private static void Strum(CueSynth.Cue cue, int[] keys, float gap, float hold)
    {
        if (cue == null || Master <= 0f) return;
        if (cue == _bell && !Settings.CheckpointSounds) return;
        cue.Level(Master * 1.8f, 0f); // the bell patch peaks at half the pulse's level
        var now = Time.unscaledTime;
        for (var i = 0; i < keys.Length; i++)
        {
            _pending.Add(new Pending { At = now + i * gap, Key = keys[i], Velocity = 0.75f });
            _pending.Add(new Pending { At = now + i * gap + hold, Key = keys[i], Off = true });
        }
    }

    private static void RunPending(float now)
    {
        for (var i = _pending.Count - 1; i >= 0; i--)
        {
            var p = _pending[i];
            if (p.At > now) continue;
            if (_bell != null) { if (p.Off) _bell.NoteOff(p.Key); else _bell.NoteOn(p.Key, p.Velocity); }
            _pending.RemoveAt(i);
        }
    }

    private static void StopBeacon()
    {
        if (_heldKey >= 0 && _pulse != null) _pulse.NoteOff(_heldKey);
        _heldKey = -1;
        _nextBeat = 0;
    }

    /// <summary>Outside a race: let pending bells finish.</summary>
    public static void Idle()
    {
        RunPending(Time.unscaledTime);
        if (_heldKey >= 0) StopBeacon();
    }
}
