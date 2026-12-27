using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace GutsAndGloryAccess;

/// <summary>
/// Records what the game was doing when it stops responding. The main thread reports every frame
/// (Frame) and which part of the mod it is in (At); a thread of its own notices when the reports stop
/// while watched, and writes freeze.log and a small dump with every thread's stack next to it.
/// It writes the files itself: MelonLoader's logger may be the very thing that is stuck.
/// At "game" means the freeze is outside the mod's own update. No Unity types.
/// </summary>
internal static class FreezeWatch
{
    private const int KeepDumps = 3;
    // Normal, unloaded modules, memory the stacks point to, thread times.
    private const int DumpType = 0x0 | 0x20 | 0x40 | 0x1000;

    [DllImport("dbghelp.dll", SetLastError = true)]
    private static extern bool MiniDumpWriteDump(IntPtr process, int processId, SafeFileHandle file, int type,
                                                 IntPtr exception, IntPtr userStream, IntPtr callback);

    private static readonly Stopwatch _clock = Stopwatch.StartNew();
    private static volatile string _at = "start", _key = "none";
    private static volatile bool _watch, _stop;
    private static long _last, _keyAt;
    private static string _dir;
    private static Thread _thread;

    private static long Now { get { return _clock.ElapsedMilliseconds; } }

    /// <summary>Call on the main thread.</summary>
    public static void Start(string dir, int limitMs = 6000, int checkMs = 1000)
    {
        if (_thread != null) return;
        _dir = dir;
        _stop = false;
        Interlocked.Exchange(ref _last, Now);
        _thread = new Thread(() => Watch(limitMs, checkMs)) { IsBackground = true, Name = "FreezeWatch" };
        _thread.Start();
    }

    public static void Stop()
    {
        _stop = true;
        if (_thread != null) _thread.Join(5000);
        _thread = null;
    }

    /// <summary>A frame began. Loading screens stop for seconds, so only menus and play in focus are watched.</summary>
    public static void Frame(bool watch)
    {
        _watch = watch;
        Interlocked.Exchange(ref _last, Now);
    }

    public static void At(string what) { _at = what; }

    public static void Key(string key)
    {
        _key = key;
        Interlocked.Exchange(ref _keyAt, Now);
    }

    private static void Watch(int limitMs, int checkMs)
    {
        long reported = -1;
        while (!_stop)
        {
            Thread.Sleep(checkMs);
            var last = Interlocked.Read(ref _last);
            var still = Now - last;
            if (last == reported || !_watch || still < limitMs) continue;
            reported = last;
            try { Report(still, last); } catch { }

            while (!_stop && Interlocked.Read(ref _last) == last) Thread.Sleep(checkMs);
            if (!_stop) Write($"running again after {(Interlocked.Read(ref _last) - last) / 1000.0:0.0} s");
        }
    }

    private static void Report(long still, long last)
    {
        Write($"no frame for {still / 1000.0:0.0} s. In: {_at}. Last key: {_key}, " +
              $"{(last - Interlocked.Read(ref _keyAt)) / 1000.0:0.0} s before the last frame");
        foreach (var old in Directory.GetFiles(_dir, "freeze-*.dmp").OrderByDescending(f => f).Skip(KeepDumps - 1))
            File.Delete(old);
        var path = Path.Combine(_dir, $"freeze-{DateTime.Now:yyyyMMdd-HHmmss}.dmp");
        using (var process = Process.GetCurrentProcess())
        using (var file = File.Create(path))
        {
            var ok = MiniDumpWriteDump(process.Handle, process.Id, file.SafeFileHandle, DumpType, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            Write(ok ? "stacks in " + Path.GetFileName(path) : $"no dump, error 0x{Marshal.GetLastWin32Error():X}");
        }
    }

    private static void Write(string line)
    {
        try { File.AppendAllText(Path.Combine(_dir, "freeze.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {line}\n"); }
        catch { }
    }
}
