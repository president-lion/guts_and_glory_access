using System;
using System.Collections.Generic;
using System.IO;
using MelonLoader;

namespace GutsAndGloryAccess;

/// <summary>
/// Thin wrapper over MelonLoader's logger, plus the files the mod keeps under
/// UserData\GutsAndGloryAccess: speech.log (every spoken line, "!" interrupt, "+" queued),
/// menu.log (every menu item read and where it came from) and unhandled.log.
/// Each session starts fresh; the previous one is kept as .old.
/// </summary>
internal static class Log
{
    private static MelonLogger.Instance _ml;
    private static readonly HashSet<string> _onceKeys = new HashSet<string>();
    private static readonly object _fileLock = new object();

    public static string Dir { get; private set; }

    public static void Init(MelonLogger.Instance logger)
    {
        _ml = logger;
        Dir = Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "GutsAndGloryAccess");
        Directory.CreateDirectory(Dir);
        foreach (var name in new[] { "speech.log", "menu.log", "unhandled.log", "cues.log" })
        {
            var p = Path.Combine(Dir, name);
            try { if (File.Exists(p)) File.Copy(p, p + ".old", true); File.WriteAllText(p, ""); } catch { }
        }
    }

    public static void Info(string area, string msg) { _ml?.Msg($"[{area}] {msg}"); }
    public static void Warn(string area, string msg) { _ml?.Warning($"[{area}] {msg}"); }
    public static void Error(string area, string msg) { _ml?.Error($"[{area}] {msg}"); }

    public static void Debug(string area, string msg)
    {
        if (Settings.DebugLog) _ml?.Msg($"[{area}] {msg}");
    }

    /// <summary>
    /// Logs an exception once per area and failure site, so a failing per-frame hook cannot
    /// flood the log, and one failure does not hide a different one in the same area.
    /// </summary>
    public static void Once(string key, Exception ex)
    {
        var site = key + "|" + ex.GetType().Name + "|" + TopFrame(ex);
        lock (_onceKeys)
            if (!_onceKeys.Add(site)) return;
        _ml?.Error($"[{key}] {ex}");
        Append("unhandled.log", "[" + key + "] " + ex);
    }

    private static string TopFrame(Exception ex)
    {
        var st = ex.StackTrace;
        if (string.IsNullOrEmpty(st)) return "";
        var nl = st.IndexOf('\n');
        return (nl < 0 ? st : st.Substring(0, nl)).Trim();
    }

    public static void Append(string file, string line)
    {
        if (Dir == null) return;
        lock (_fileLock)
        {
            try { File.AppendAllText(Path.Combine(Dir, file), $"{DateTime.Now:HH:mm:ss.fff} {line}\n"); }
            catch { }
        }
    }
}
