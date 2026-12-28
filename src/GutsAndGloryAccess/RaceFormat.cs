using System;
using System.Collections.Generic;

namespace GutsAndGloryAccess;

/// <summary>
/// Wording for race information, kept free of Unity so it can be unit tested.
/// Directions are 8 sectors relative to where the vehicle points; distances in whole metres,
/// "close" under 1 m, height mentioned past 1.5 m (the mod standard).
/// </summary>
internal static class RaceFormat
{
    /// <summary>Sector 0..7 for a bearing in degrees (0 ahead, positive to the right).</summary>
    public static int Sector(double relativeDegrees)
    {
        var a = relativeDegrees % 360.0;
        if (a < 0) a += 360.0;
        return (int)Math.Floor((a + 22.5) / 45.0) % 8;
    }

    public static string Direction(double relativeDegrees) { return Strings.Directions[Sector(relativeDegrees)]; }

    public static string Distance(double metres)
    {
        if (metres < 1.0) return Strings.Close;
        var m = (int)Math.Round(metres);
        return m == 1 ? Strings.OneMetre : string.Format(Strings.Metres, m);
    }

    /// <summary>"45 metres ahead left, 6 metres below".</summary>
    public static string Where(double horizontalMetres, double relativeDegrees, double heightMetres)
    {
        var parts = new List<string>();
        if (horizontalMetres < 1.0) parts.Add(Strings.Close);
        else parts.Add(Distance(horizontalMetres) + " " + Direction(relativeDegrees));
        if (heightMetres > 1.5) parts.Add(string.Format(Strings.Above, Distance(heightMetres)));
        else if (heightMetres < -1.5) parts.Add(string.Format(Strings.Below, Distance(-heightMetres)));
        return string.Join(", ", parts.ToArray());
    }

    /// <summary>"checkpoint 3 of 12" or "finish line".</summary>
    /// <summary>A short length to the half metre under 10 m ("2.5", "3"), whole metres above.</summary>
    public static string Metres(double metres)
    {
        if (metres >= 10) return Math.Round(metres).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var half = Math.Round(metres * 2) / 2;
        return half.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    }

    public static string Checkpoint(int number, int total, bool finish)
    {
        if (finish) return Strings.FinishLine;
        return string.Format(Strings.CheckpointOf, number, total);
    }

    /// <summary>"34 MPH" or "54 KPH" as the HUD shows it, spoken with the unit in words.</summary>
    public static string Speed(string hud)
    {
        if (TextClean.Blank(hud)) return "";
        var t = hud.Trim();
        var sp = t.IndexOf(' ');
        if (sp < 0) return t;
        var num = t.Substring(0, sp);
        var unit = t.Substring(sp + 1).Trim().ToUpperInvariant();
        if (unit == "MPH") return string.Format(Strings.Speed, num, Strings.MilesPerHour);
        if (unit == "KPH") return string.Format(Strings.Speed, num, Strings.KilometresPerHour);
        return t;
    }

    /// <summary>
    /// False for a stunt that is only short jumps or drifts ("Jump: 0 m"): parts "name: N m" under
    /// 3 m are dropped, and what is left must have letters (a flip's name, or a longer part).
    /// </summary>
    public static bool StuntWorthSaying(string stunt)
    {
        if (TextClean.Blank(stunt)) return false;
        var rest = System.Text.RegularExpressions.Regex.Replace(stunt, @"[A-Za-z][^:+]*:\s*([0-9][0-9,.]*)\s*m", m =>
        {
            double v;
            var num = m.Groups[1].Value.Replace(",", "");
            return double.TryParse(num, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) && v < 3 ? "" : m.Value;
        });
        foreach (var ch in rest) if (char.IsLetter(ch)) return true;
        return false;
    }

    public static string Percent(float fraction)
    {
        if (fraction < 0) fraction = 0;
        if (fraction > 1) fraction = 1;
        return string.Format(Strings.Boost, (int)Math.Round(fraction * 100));
    }

    /// <summary>
    /// "in the air, nose up 30 degrees, rolled left 15 degrees". Angles under 10 degrees count as level.
    /// pitch: positive nose up. roll: positive right side down.
    /// </summary>
    public static string Attitude(bool grounded, bool upsideDown, double pitch, double roll)
    {
        var parts = new List<string> { grounded ? Strings.OnGround : Strings.InAir };
        if (upsideDown) parts.Add(Strings.UpsideDown);
        var p = (int)Math.Round(pitch);
        var r = (int)Math.Round(roll);
        if (Math.Abs(p) < 10 && Math.Abs(r) < 10 && !upsideDown) parts.Add(Strings.Level);
        if (Math.Abs(p) >= 10)
            parts.Add(string.Format(p > 0 ? Strings.NoseUp : Strings.NoseDown, string.Format(Strings.Degrees, Math.Abs(p))));
        if (Math.Abs(r) >= 10)
            parts.Add(string.Format(r > 0 ? Strings.RolledRight : Strings.RolledLeft, string.Format(Strings.Degrees, Math.Abs(r))));
        return string.Join(", ", parts.ToArray());
    }

    /// <summary>"sharp left, 40 metres": angle in degrees, positive right; under 55 easy, under 95 plain, under 140 sharp, else hairpin.</summary>
    public static string Corner(double angle, double metres)
    {
        var a = Math.Abs(angle);
        var side = angle > 0 ? Strings.Right : Strings.Left;
        var kind = a < 55 ? Strings.CornerEasy : a < 95 ? Strings.CornerPlain : a < 140 ? Strings.CornerSharp : Strings.CornerHairpin;
        var m = metres < 10 ? (int)(Math.Round(metres / 5.0) * 5) : (int)(Math.Round(metres / 10.0) * 10);
        if (m < 5) m = 5;
        return string.Format(Strings.CornerCall, string.Format(kind, side), m);
    }
}
