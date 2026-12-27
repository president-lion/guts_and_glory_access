using System;
using System.IO;
using System.Text;
using Rewired;

namespace GutsAndGloryAccess;

/// <summary>
/// Writes UserData\GutsAndGloryAccess\rewired.txt: every Rewired action, and every binding
/// each player has on keyboard, mouse and joysticks as the game is set up right now
/// (including the player's own remapping). Used to keep mod keys off game keys.
/// </summary>
internal static class RewiredDump
{
    public static void Write()
    {
        var sb = new StringBuilder();
        try
        {
            if (!ReInput.isReady) { sb.AppendLine("Rewired not ready"); }
            else
            {
                sb.AppendLine("== Actions");
                foreach (var a in ReInput.mapping.Actions)
                    sb.AppendLine($"{a.id} {a.name} | {a.descriptiveName} | + {a.positiveDescriptiveName} | - {a.negativeDescriptiveName}");
                foreach (var p in ReInput.players.AllPlayers)
                {
                    sb.AppendLine().AppendLine($"== Player {p.id} {p.name}");
                    foreach (var map in p.controllers.maps.GetAllMaps())
                    {
                        sb.AppendLine($"-- {map.controllerType} map {map.id} category {map.categoryId} layout {map.layoutId} enabled={map.enabled}");
                        foreach (var aem in map.AllMaps)
                            sb.AppendLine($"   {aem.elementIdentifierName} ({aem.keyCode}, mods {aem.modifierKey1} {aem.modifierKey2}) -> {ReInput.mapping.GetAction(aem.actionId)?.name} {aem.axisContribution}");
                    }
                }
            }
        }
        catch (Exception ex) { sb.AppendLine("failed: " + ex); }
        var path = Path.Combine(Log.Dir, "rewired.txt");
        File.WriteAllText(path, sb.ToString());
        Log.Info("RewiredDump", "written " + path);
    }
}
