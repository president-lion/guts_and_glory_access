using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;

namespace GutsAndGloryAccess;

/// <summary>
/// Live sound cues: CalmSynth patches (UserData\GutsAndGloryAccess\sounds\name.calmsynth) played by
/// cuesynth.dll, CalmSynth's engine behind a C interface (built in the Portal 2 mod, src/cuesynth,
/// x86, cdecl). Control calls are queued in the DLL and applied at the start of the next block;
/// CueMixer renders the blocks inside Unity's own audio output (OnAudioFilterRead), so the mod never
/// opens an audio device. With no DLL or no patch, Load returns null and nothing plays.
/// </summary>
internal static class CueSynth
{
    private const string Dll = "cuesynth";

    [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibraryW(string path);

    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr cs_open(byte[] patchText, double sampleRate, StringBuilder error, UIntPtr errorLen);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void cs_close(IntPtr s);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void cs_note_on(IntPtr s, byte key, float velocity);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void cs_note_off(IntPtr s, byte key);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void cs_macro(IntPtr s, uint index, float value);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void cs_bend(IntPtr s, float value);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void cs_process(IntPtr s, float[] left, float[] right, UIntPtr frames);
    [DllImport(Dll, CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool cs_idle(IntPtr s);

    internal sealed class Cue
    {
        public string Name;
        public IntPtr Handle;
        public volatile float Volume = 1f;
        public volatile float Pan;
        internal float LastL = -1f, LastR = -1f;
        internal float[] L = new float[0], R = new float[0];

        public void NoteOn(int key, float velocity) { if (Handle != IntPtr.Zero) cs_note_on(Handle, (byte)Mathf.Clamp(key, 0, 127), velocity); }
        public void NoteOff(int key) { if (Handle != IntPtr.Zero) cs_note_off(Handle, (byte)Mathf.Clamp(key, 0, 127)); }
        public void Macro(int index, float value) { if (Handle != IntPtr.Zero) cs_macro(Handle, (uint)index, value); }
        public void Bend(float value) { if (Handle != IntPtr.Zero) cs_bend(Handle, value); }
        public void Level(float volume, float pan) { Volume = volume; Pan = Mathf.Clamp(pan, -1f, 1f); }

        internal bool Idle() { return cs_idle(Handle); }
        internal void Process(int frames) { cs_process(Handle, L, R, (UIntPtr)frames); }
    }

    private static bool _available;
    private static readonly List<Cue> _cues = new List<Cue>();
    public static bool Available { get { return _available; } }

    /// <summary>Loads cuesynth.dll from UserLibs. Call once at start-up.</summary>
    public static void Init(string userLibsDir)
    {
        var path = Path.Combine(userLibsDir, "cuesynth.dll");
        if (!File.Exists(path)) { Log.Info("Cues", "no cuesynth.dll in UserLibs, sound cues off"); return; }
        if (LoadLibraryW(path) == IntPtr.Zero)
        {
            Log.Error("Cues", "LoadLibrary cuesynth.dll failed, error " + Marshal.GetLastWin32Error());
            return;
        }
        _available = true;
        CueMixer.Create();
    }

    /// <summary>Opens sounds\name.calmsynth, or null.</summary>
    public static Cue Load(string name)
    {
        if (!_available) return null;
        try
        {
            var file = Path.Combine(Path.Combine(Log.Dir, "sounds"), name + ".calmsynth");
            if (!File.Exists(file)) { Log.Info("Cues", "missing " + file); return null; }
            var text = File.ReadAllText(file, Encoding.UTF8);
            var bytes = Encoding.UTF8.GetBytes(text + "\0");
            var err = new StringBuilder(512);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var h = cs_open(bytes, CueMixer.SampleRate, err, (UIntPtr)err.Capacity);
            if (h == IntPtr.Zero) { Log.Error("Cues", name + ": " + err); return null; }
            Log.Info("Cues", name + " loaded in " + sw.ElapsedMilliseconds + " ms");
            var cue = new Cue { Name = name, Handle = h };
            lock (_cues) _cues.Add(cue);
            return cue;
        }
        catch (Exception ex) { Log.Once("Cues.Load", ex); return null; }
    }

    /// <summary>Audio thread: adds every cue's next block into Unity's interleaved buffer.</summary>
    internal static void MixAll(float[] data, int channels)
    {
        if (channels < 1) return;
        var frames = data.Length / channels;
        lock (_cues)
        {
            foreach (var c in _cues)
            {
                if (c.Handle == IntPtr.Zero || c.Idle()) { c.LastL = c.LastR = -1f; continue; }
                if (c.L.Length < frames) { c.L = new float[frames]; c.R = new float[frames]; }
                c.Process(frames);
                // Equal-power pan of the patch's stereo, the centre keeping its level; gains ramp
                // across the block from the last block's so moving sources do not click.
                var a = (c.Pan + 1f) * 0.25f * Mathf.PI;
                var gl = Mathf.Cos(a) * 1.41421356f * c.Volume;
                var gr = Mathf.Sin(a) * 1.41421356f * c.Volume;
                var sl = c.LastL < 0 ? gl : c.LastL;
                var sr = c.LastR < 0 ? gr : c.LastR;
                for (var i = 0; i < frames; i++)
                {
                    var t = (float)i / frames;
                    var l = c.L[i] * (sl + (gl - sl) * t);
                    var r = c.R[i] * (sr + (gr - sr) * t);
                    if (channels == 1) data[i] += (l + r) * 0.5f;
                    else { data[i * channels] += l; data[i * channels + 1] += r; }
                }
                c.LastL = gl; c.LastR = gr;
            }
        }
    }

    public static void Shutdown()
    {
        lock (_cues)
        {
            foreach (var c in _cues) if (c.Handle != IntPtr.Zero) { cs_close(c.Handle); c.Handle = IntPtr.Zero; }
            _cues.Clear();
        }
    }
}

/// <summary>
/// A hidden, scene-surviving AudioSource playing a silent loop, so Unity calls OnAudioFilterRead on
/// its audio thread; the cues are added there. It ignores the game's pause and listener volume (the
/// mod has its own cue volume), and is 2D: the mod pans the cues itself.
/// </summary>
internal sealed class CueMixer : MonoBehaviour
{
    public static int SampleRate = 48000;
    private static CueMixer _instance;

    public static void Create()
    {
        if (_instance != null) return;
        SampleRate = AudioSettings.outputSampleRate;
        var go = new GameObject("GutsAndGloryAccess.Cues");
        go.hideFlags = HideFlags.HideAndDontSave;
        DontDestroyOnLoad(go);
        var src = go.AddComponent<AudioSource>();
        src.clip = AudioClip.Create("silence", SampleRate, 1, SampleRate, false);
        src.loop = true;
        src.spatialBlend = 0f;
        src.ignoreListenerPause = true;
        src.ignoreListenerVolume = true;
        src.bypassEffects = true;
        src.bypassListenerEffects = true;
        src.bypassReverbZones = true;
        src.priority = 0;
        src.volume = 1f;
        _instance = go.AddComponent<CueMixer>();
        src.Play();
        Log.Info("Cues", "mixer at " + SampleRate + " Hz");
    }

    private void OnAudioFilterRead(float[] data, int channels)
    {
        try { CueSynth.MixAll(data, channels); }
        catch (Exception) { }
    }
}
