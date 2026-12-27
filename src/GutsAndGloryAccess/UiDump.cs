using System;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GutsAndGloryAccess;

/// <summary>
/// Writes what is on screen right now to UserData\GutsAndGloryAccess\screen.txt: the scene,
/// the EventSystem selection and what the reader says for it, every active Selectable, and
/// every active uGUI Text with its hierarchy path. The quickest way to see why something is
/// not being read.
/// </summary>
internal static class UiDump
{
    public static void Write()
    {
        var path = Path.Combine(Log.Dir, "screen.txt");
        var sb = new StringBuilder();
        sb.AppendLine("Scene: " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
        sb.AppendLine($"raceInProgress={VehicleMenu.raceInProgress} playerIsSpawned={VehicleMenu.playerIsSpawned} paused={GGPauseMenu.gameIsPaused} finish={Checkpoint.finishLineReached}");
        var sel = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        sb.AppendLine("EventSystem selected: " + (sel != null ? UiText.PathOf(sel.transform) : "<none>"));
        if (sel != null)
        {
            try
            {
                var names = new StringBuilder();
                foreach (var c in sel.GetComponents<Component>()) names.Append(c != null ? c.GetType().Name : "null").Append(", ");
                sb.AppendLine("  components: " + names);
                Transform root;
                var ctx = MenuReader.ContextOf(sel.transform, out root);
                var item = MenuReader.Describe(sel);
                sb.AppendLine("  reader says: " + MenuFormat.WithContext(ctx, MenuFormat.Item(item)) + (TextClean.Blank(item.Tip) ? "" : " | " + item.Tip));
                sb.AppendLine("  screen root: " + (root != null ? UiText.PathOf(root) : "<none>"));
            }
            catch (Exception ex) { sb.AppendLine("  reader failed: " + ex); }
        }

        Section(sb, "Active Selectables", () =>
        {
            foreach (var s in UnityEngine.Object.FindObjectsOfType<Selectable>())
                if (s != null && s.isActiveAndEnabled)
                    sb.AppendLine($"{UiText.PathOf(s.transform)} type={s.GetType().Name} interactable={s.IsInteractable()} visible={UiText.Visible(s.transform)} nav={s.navigation.mode}");
        });

        Section(sb, "Active UI Text", () =>
        {
            foreach (var t in UnityEngine.Object.FindObjectsOfType<Text>())
                if (t != null && t.isActiveAndEnabled && !TextClean.Blank(t.text))
                    sb.AppendLine($"{UiText.PathOf(t.transform)} visible={UiText.Visible(t.transform)} = \"{t.text.Replace("\n", "\\n")}\"");
        });

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, sb.ToString());
        Log.Info("UiDump", "written " + path);
    }

    private static void Section(StringBuilder sb, string title, Action body)
    {
        sb.AppendLine().AppendLine("== " + title);
        try { body(); }
        catch (Exception ex) { sb.AppendLine(title + " section failed: " + ex.Message); }
    }
}
