using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace GutsAndGloryAccess;

/// <summary>
/// Turns on-screen text and object names into something a screen reader speaks well.
/// Pure logic - no Unity types - so it is unit tested.
/// </summary>
internal static class TextClean
{
    private static readonly Regex Tags = new Regex("<[^>]*>", RegexOptions.Compiled);
    private static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.Compiled);
    private static readonly Regex Copies = new Regex(@"\s*\((\d+|Clone)\)$", RegexOptions.Compiled);
    private static readonly Regex ZeroTime = new Regex(@"^0+[:.]0+[:.]0+$", RegexOptions.Compiled);

    public static bool Blank(string s) { return s == null || s.Trim().Length == 0; }

    /// <summary>Strips rich-text tags, collapses whitespace, and lowercases ALL-CAPS text
    /// (several menus are drawn in capitals, which some voices spell out).</summary>
    public static string Clean(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = Tags.Replace(s, " ");
        s = Spaces.Replace(s, " ").Trim();
        if (IsAllCaps(s)) s = s.ToLowerInvariant();
        return s;
    }

    private static bool IsAllCaps(string s)
    {
        var letters = 0;
        foreach (var c in s)
        {
            if (!char.IsLetter(c)) continue;
            if (char.IsLower(c)) return false;
            if (char.IsUpper(c)) letters++;
        }
        return letters >= 3;
    }

    /// <summary>"RewardBtn_forward" -> "reward btn forward"; "Back to Main Menu Btn (1)" -> "back to main menu btn".</summary>
    public static string FromObjectName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        name = Copies.Replace(name, "");
        var sb = new StringBuilder();
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (c == '_' || c == '-') { sb.Append(' '); continue; }
            if (i > 0 && char.IsUpper(c) && (char.IsLower(name[i - 1]) ||
                (i + 1 < name.Length && char.IsLower(name[i + 1]) && char.IsUpper(name[i - 1]))))
                sb.Append(' ');
            sb.Append(c);
        }
        return Spaces.Replace(sb.ToString(), " ").Trim().ToLowerInvariant();
    }

    /// <summary>Joins the non-blank parts with ", ", skipping a part equal to the one before.</summary>
    public static string Join(IEnumerable<string> parts)
    {
        var list = new List<string>();
        foreach (var p in parts)
        {
            var c = Clean(p);
            if (c.Length == 0) continue;
            if (list.Count > 0 && list[list.Count - 1] == c) continue;
            list.Add(c);
        }
        return string.Join(", ", list.ToArray());
    }

    /// <summary>The game shows "00:00.000" (or "00:00:000") for a track never finished.</summary>
    public static bool IsZeroTime(string s) { return !Blank(s) && ZeroTime.IsMatch(s.Trim()); }

    /// <summary>"01:23.456" -> "1 minute 23.456 seconds"; "00:09.120" -> "9.12 seconds". Anything else as is.</summary>
    public static string SpeakTime(string s)
    {
        if (Blank(s)) return "";
        var m = Regex.Match(s.Trim(), @"^(\d+)[:.](\d+)[:.](\d+)$");
        if (!m.Success) return s.Trim();
        var min = int.Parse(m.Groups[1].Value);
        var sec = int.Parse(m.Groups[2].Value);
        var ms = m.Groups[3].Value.TrimEnd('0');
        var secText = ms.Length > 0 ? sec + "." + ms : sec.ToString();
        var secWord = secText == "1" ? Strings.Second : Strings.Seconds;
        if (min == 0) return secText + " " + secWord;
        return min + " " + (min == 1 ? Strings.Minute : Strings.Minutes) + " " + secText + " " + secWord;
    }
}
