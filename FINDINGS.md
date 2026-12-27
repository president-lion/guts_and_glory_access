# Guts and Glory Access: findings

## Game and stack

| | |
|---|---|
| Install | `D:\steamlib\steamapps\common\guts and glory` (Steam) |
| Engine | Unity 5.6.3f1, Mono, 32-bit (x86) |
| app.info | `HakJak Productions LLC` / `Guts and Glory` |
| Code | `Guts and Glory_Data\Managed\Assembly-CSharp.dll`, not obfuscated. Decompile with `ilspycmd -p -o research\decomp` |
| Loader | MelonLoader 0.7.1 x86 (newest that boots here, see below), installed as `version.dll`; references from `MelonLoader\net35` |
| Speech | Prism x86 (`src\prism\build-x86\prism.dll`, built for Setsuna), deployed to `UserLibs` |
| Input | Rewired (`Rewired_Core.dll`), `RewiredEventSystem` with `RewiredStandaloneInputModule` in every scene |
| UI | uGUI `Text` only (no TextMeshPro on screen), I2 Localization |
| Saves | ES2 files under `%USERPROFILE%\AppData\LocalLow\HakJak Productions LLC\Guts and Glory`; settings in PlayerPrefs (registry `HKCU\Software\HakJak Productions LLC\Guts and Glory`). Neither existed on 2026-12-26: the game had never been run, so there was nothing to back up. |

Offline research tools in `research\tools` (run with `research\venv`, UnityPy plus TypeTreeGeneratorAPI):
- `scenes.py <Data>` lists the build's scenes (`research\scenes.txt`).
- `uitree.py <Data> levelN` dumps a scene's UI hierarchy with texts, buttons, navigation modes and onClick targets (`research\ui\*.txt`).
  UnityPy's PPtr resolution fails for MonoScript pointers here; the script reads the m_Script PPtr from the raw bytes (offset 16).
- `rewired.py <Data> level1` dumps the Rewired InputManager (`research\rewired_raw.json`, summary `research\rewired_keys.txt`).

## MelonLoader version: 0.7.1 is the newest that boots

Tested 2026-12-26 with `tools/try_ml.sh <tag>` (swaps the build in, boots windowed 45 s, prints the log, closes the game). Logs in `tools/ml_logs`, crash folders in `research/ml_crashes`.

| Version | Result |
|---|---|
| 0.7.5 | Proxy is `winhttp.dll`; the game exits at once, no Unity or MelonLoader log. |
| 0.7.4 | `winhttp.dll`; game runs, `[MelonLoader.Bootstrap] Unable to find UnityPlayer library to apply plthook` (Unity 5.6 has no UnityPlayer.dll). |
| 0.7.3 | Starts, then `Failed to initialize MelonLoader`: TypeInitializationException in `MelonPreferences` (Tomlet on old Mono, as in Setsuna); the game then segfaults. |
| 0.7.2 | Game runs, MelonLoader never writes a log. |
| **0.7.1** | **Boots, loads `Mods\GutsAndGloryAccess.dll`, hooks bind, NVDA found, scenes followed.** |
| 0.7.0 | Segfaults right after "Loading .NET Standard 2.0 overrides". |

0.7.1 hooks `SceneManager.Internal_ActiveSceneChanged`, so OnSceneWasLoaded works here; the mod still polls the scene name.
Paths: `MelonLoader.Utils.MelonEnvironment.UserDataDirectory` / `UserLibsDirectory`.

## Background input

The game keeps running without focus and Rewired keeps reading the keyboard: in the first boot test, arrow keys pressed in
another window walked the main menu and cycled the quality preset (Unity saved `UnityGraphicsQuality`). FocusGuard switches
off every keyboard and mouse ControllerMap while unfocused and restores exactly those. The boot tests' registry key
(`HKCU\Software\HakJak Productions LLC\Guts and Glory`) was exported to `research/ml_crashes/prefs_after_tests.reg` and deleted,
since the game had never been run before them.

## Scenes

level0 splash, level1 `_Main Menu`, level2 `__LevelEditor`, level3 `__LevelEditor_LoadedScene`, level4 `__Community_LoadedScene`,
level5..67 tracks (track groups are the folder names), level68 `Halls of Glory` (a 3D gallery of backers), 69/70 easter eggs.
Every track scene has the same `Canvas` with `VehicleMenu`, `GGPauseMenu` and `CheckVehiclesAllowed` on it.

## Keyboard (Rewired default keyboard map, Player0)

Arrows steer/accelerate/brake and move the UI selection. Space e-brake, W/S pitch, A/D roll, R/F camera up/down,
Q/E camera rotate, X camera, Left Shift boost, N restart level, V respawn at checkpoint, Z eject ("Lights"),
C slow motion, Enter UI submit, **Backspace UI cancel**, Escape pause, Ctrl+Alt+D demo mode.
SRDebugger owns Ctrl+Shift+F1..F4. `bl_AllOptionsPro.Update` also reads raw Escape to close settings.

Mod keys: F3 repeat, PageUp/PageDown/Home review the screen's text (menus only), Ctrl+M mod settings, F10 screen.txt, F11 rewired.txt.

## Menus: how selection moves

The game drives the EventSystem selection itself on most screens, so the reader follows
`EventSystem.current.currentSelectedGameObject`:
- `MenuManager.OpenMainMenu` / `HighlightPlayMenu` / `OpenCommunityTrackMenu` select the first button.
- `ScrollerController.GetCellView` selects the first track group / track cell (EnhancedScroller recycles cells; `dataIndex` is the real index, `myScroller.NumberOfCells` the count).
  Locked tracks have `button.interactable = false`, so navigation skips them (positions jump).
- `VehicleMenu.Start` selects the first allowed vehicle (`CheckVehiclesAllowed.vehiclesClassA..F`).
- `GGPauseMenu.PauseGame` selects `UIStartPauseMenu` (the MENU expand button) or, after the finish, `UIStartFinishTrackMenu`.
  `ActivateFinishLineMenu` runs 5 s after `Checkpoint.finishLineReached`.
- `bl_SceneLoader.OnFinish` selects the Go! button (`UIStartLoadScreen`); `canSkipWithKey` means any key continues.
- `uMyGUI_PopupButtons.ShowButton` does **not** select the popup's button (OnButtonClick reselects Screenshot / ExpandCollapse / Resume after it closes). The mod selects it.
- Leaderboards: `OpenLeaderboardMenu` selects `popup_steam_leaderboard_root(Clone)/BG/CloseButton`; entries (`SteamLeaderboardsScoreEntryNode`) are not selectable, so they are read with PageDown.

Screens and how each is read:
- Main menu `Primary Menu` (Play, Create, Halls of Glory, Settings, Credits, Quit), `Play Menu` (Official / Community Tracks, Back).
- Track Menu: title "Choose Your Challenge"; `TrackGroupCellView` (name, two descriptions); `TrackCellView` (display name, personal best `00:00.000` = never finished, class letters A B C F enabled, description).
  Back buttons are image-only (named in Strings `Names`).
- Settings (`bl_AllOptionsPro`, canvas `ASP`): tab buttons under `TopMenu` are icon-only (General, Visual, Audio, Controls, Save, Exit).
  Rows under `Options/Content/<tab>`: `Name` text, `OptionValue` text, then either `<<` / `>>` buttons (click cycles the value), a `Slider`, or the Language `Dropdown`. Optional note in `Name (1)`.
  Controls tab = Rewired `ControlMapper` (`InputFieldInfo.actionId/axisRange/controllerType`, binding in `.text`), its popups are `Rewired.UI.ControlMapper.Window` (titleText, contentText).
- Credits: `ScrollView_CreditsPro` is one Button over a scroll view of Text lines; Enter closes.
- Vehicle menu ("Choose Your Hero"): buttons under `Vehicles`, text = character name, object name = vehicle; `UnlockMsg` child on the hoverboard. Rewards row: `Reward` buttons (`rewardName`, worn = `RewardsManager.currentRewardSelection == rewardNumber`), `RewardBtn_back/forward`, counter "Rewards Unlocked Counter".
- Pause / finish menu: `PauseMenu` with ExpandCollapse ("MENU") that shows/hides Resume, Respawn, Start Over, Next Track, Change Track, Leaderboards, Main Menu, Report Bug; Screenshot (image only).
- Loading screen `SceneLoader (Complex)` (`bl_SceneLoader.SetupUI` fills SceneNameText / DescriptionText from I2 terms `TrackName/..`, `TrackDescription/..`).
- Popups (`uMyGUI_PopupText.SetText(header, body)`): screenshot saved, "Whoaaa there!" next-track refusals, level editor messages.
- Steam Workshop browser (`SteamWorkshopUIBrowse`, `SteamWorkshopItemNode`).
- HUD (race): `VehicleMenu.cueText` ("Ready?", "Go!"), `victoryObject` / `victoryText` (random victory phrase), `timerText`, `fastestTimeText`; `GGPauseMenu.resetInstructions` appears when the rider is dismounted.

Not covered: the level editor (`__LevelEditor`, Multiplatform Runtime Level Editor) is a 3D building tool, not a menu.

## Mod layout

`Mod.OnUpdate`: FocusGuard -> Hotkeys (and the Ctrl+M menu) -> FocusRescue -> ScreenWatch -> MenuReader, each in its own try/catch with `Log.Once`.
Scene changes are polled (`SceneManager.GetActiveScene().name`), not taken from OnSceneWasLoaded.
Logs in `UserData\GutsAndGloryAccess`: speech.log, menu.log (every item read with its object path, value changes, popups, focus rescues), unhandled.log, freeze.log; previous session as `.old`.

## Status

2026-12-26: menus pass built and deployed. Boot test with 0.7.1 (no player): loaded line spoken, main menu and settings read
correctly from menu.log (main menu items with positions, settings tabs, rows with previous/next and values, value changes).
Since then: FocusGuard, settings title only "Settings" (tab buttons say "tab"). Not yet played by the user.
