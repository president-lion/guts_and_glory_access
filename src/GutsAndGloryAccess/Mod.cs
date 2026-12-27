using System;
using MelonLoader;
using UnityEngine;

[assembly: MelonInfo(typeof(GutsAndGloryAccess.Mod), "Guts and Glory Access", "0.1.0", "president-lion")]
[assembly: MelonGame("HakJak Productions LLC", "Guts and Glory")]

namespace GutsAndGloryAccess;

/// <summary>Entry point: starts speech, applies the hooks, and runs the per-frame tick.</summary>
public sealed class Mod : MelonMod
{
    private float _nextHeartbeat;
    private string _scene = "";
    private int _sceneHandle;

    public override void OnInitializeMelon()
    {
        Log.Init(LoggerInstance);
        Settings.Init();
        FreezeWatch.Start(Log.Dir);
        Speech.Preload(MelonLoader.Utils.MelonEnvironment.UserLibsDirectory);
        Speech.Init(Settings.Backend);
        Patches.Apply(new HarmonyLib.Harmony("GutsAndGloryAccess"));
        Speech.Say(Strings.Loaded);
    }

    private bool _cuesStarted;

    public override void OnUpdate()
    {
        // The sound mixer is an AudioSource, made once Unity is running frames.
        if (!_cuesStarted)
        {
            _cuesStarted = true;
            try { CueSynth.Init(MelonLoader.Utils.MelonEnvironment.UserLibsDirectory); RaceCues.EnsureLoaded(); }
            catch (Exception ex) { Log.Once("CueSynth.Init", ex); }
        }
        try { CueMixer.Ensure(); }
        catch (Exception ex) { Log.Once("CueMixer.Ensure", ex); }

        try { Watched(); }
        catch (Exception ex) { Log.Once("FreezeWatch", ex); }

        // Scene changes are polled: simple, and independent of MelonLoader's scene hooks on old Unity.
        // A respawn (V) or Start Over reloads the same scene: the name stays, the handle changes.
        var active = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        var scene = active.name;
        var handle = active.GetHashCode();
        if (scene != _scene || handle != _sceneHandle) { _scene = scene; _sceneHandle = handle; SceneChanged(scene); }

        if (Settings.DebugLog && Time.unscaledTime >= _nextHeartbeat)
        {
            _nextHeartbeat = Time.unscaledTime + 3f;
            try { Heartbeat(); } catch (Exception ex) { Log.Once("Heartbeat", ex); }
        }

        try { FreezeWatch.At("FocusGuard"); FocusGuard.Tick(); }
        catch (Exception ex) { Log.Once("FocusGuard", ex); }

        try { FreezeWatch.At("Hotkeys"); Hotkeys.Tick(); }
        catch (Exception ex) { Log.Once("Hotkeys", ex); }

        try { FreezeWatch.At("RaceWatch"); RaceWatch.Tick(); }
        catch (Exception ex) { Log.Once("RaceWatch", ex); }

        try { FreezeWatch.At("NavFix"); NavFix.Tick(); }
        catch (Exception ex) { Log.Once("NavFix", ex); }

        try { FreezeWatch.At("TrackNav"); TrackNav.Tick(); }
        catch (Exception ex) { Log.Once("TrackNav", ex); }

        try { FreezeWatch.At("FocusRescue"); FocusRescue.Tick(); }
        catch (Exception ex) { Log.Once("FocusRescue", ex); }

        try { FreezeWatch.At("ScreenWatch"); ScreenWatch.Tick(); }
        catch (Exception ex) { Log.Once("ScreenWatch", ex); }

        try { FreezeWatch.At("MenuReader"); MenuReader.Tick(); }
        catch (Exception ex) { Log.Once("MenuReader", ex); }

        FreezeWatch.At("game");
    }

    /// <summary>Tells FreezeWatch a frame began, and which key was pressed last.</summary>
    private static void Watched()
    {
        FreezeWatch.Frame(Application.isFocused);
        if (!Input.anyKeyDown) return;
        for (var k = KeyCode.Backspace; k <= KeyCode.Mouse6; k++)
            if (Input.GetKeyDown(k)) { FreezeWatch.Key(k.ToString()); return; }
    }

    /// <summary>Diagnostic: proves the tick runs and shows the scene and UI selection.</summary>
    private static void Heartbeat()
    {
        var es = UnityEngine.EventSystems.EventSystem.current;
        var sel = es != null ? es.currentSelectedGameObject : null;
        Log.Info("Beat", $"t={Time.unscaledTime:0} scene={UnityEngine.SceneManagement.SceneManager.GetActiveScene().name} race={VehicleMenu.raceInProgress} spawned={VehicleMenu.playerIsSpawned} paused={GGPauseMenu.gameIsPaused} selected={(sel != null ? UiText.PathOf(sel.transform) : "<none>")}");
    }

    private static void SceneChanged(string scene)
    {
        Log.Info("Scene", "loaded " + scene);
        Log.Append("menu.log", "scene " + scene);
        // Each reset on its own, so one failing module cannot leave the others stale.
        Reset("MenuReader", MenuReader.OnSceneLoaded);
        Reset("ScreenWatch", ScreenWatch.OnSceneLoaded);
        Reset("Review", Review.OnSceneLoaded);
        Reset("TrackNav", TrackNav.OnSceneLoaded);
        Reset("RaceWatch", RaceWatch.OnSceneLoaded);
    }

    private static void Reset(string module, Action reset)
    {
        try { reset(); }
        catch (Exception ex) { Log.Warn("Scene", $"{module} reset failed: {ex.Message}"); Log.Once("Scene." + module, ex); }
    }

    public override void OnDeinitializeMelon()
    {
        FreezeWatch.Stop();
        Speech.Shutdown();
        try { CueSynth.Shutdown(); } catch (Exception) { }
    }
}
