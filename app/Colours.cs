// Colours.cs -- Enhanced VR Presence, RE8-181 (2026-12-18, Tefa: "is it possible to add a colour picker to these spheres,
// balls doesn't sound right" -> they are ZONE SPHERES, "zones" for short): the zone spheres' colours, by group.
//
//   colours.txt   one line "r g b" (0..1) a group, in the mod's order (Visceral RE8 native/src/pool.h Colour): the slide /
//                 bolt / pump, the magazine, the front grip, the drum, the well, the holster spots, the hand wall's test
//                 shapes, the finger shapes. The mod reads it again within half a second of a change and repaints every
//                 zone sphere of a group that changed. Written whole, by a swap.
// A zone sphere added on a hand (HandZones.cs) may have its OWN colour instead; it lives in handzones.json.
using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

static class Colours {
    public const int MOVING = 0, MAG = 1, FRONT_GRIP = 2, DRUM = 3, WELL = 4, HOLSTER = 5, WALL = 6, FINGER = 7, COUNT = 8;
    public static readonly string[] NAMES = { "slide, bolt, pump", "magazine", "front grip", "drum", "the well", "holster spots", "hand wall", "finger shapes" };
    // the mod's own colours (pool.cpp COLOURS), used when colours.txt names none
    public static readonly double[][] BUILT_IN = {
        new[] { 1.00, 0.45, 0.00 }, new[] { 0.10, 0.40, 1.00 }, new[] { 0.10, 0.80, 0.20 }, new[] { 0.60, 0.20, 0.90 },
        new[] { 0.00, 0.80, 0.80 }, new[] { 1.00, 0.85, 0.10 }, new[] { 0.60, 0.60, 0.60 }, new[] { 1.00, 0.40, 0.70 } };

    // the zones tab's row to its group (the mod's leftgrip.cpp colour_of; the well: reload.cpp)
    public static int GroupOfRow(string row) {
        switch (row) {
            case "mag": case "mag-hc": return MAG;
            case "grip": return FRONT_GRIP;
            case "well": return WELL;
            case "drum": return DRUM;
            default: return MOVING;
        }
    }

    public static double[][] Load(string dataDir) {
        var c = new double[COUNT][];
        for (int i = 0; i < COUNT; i++) c[i] = (double[])BUILT_IN[i].Clone();
        try {
            string p = Path.Combine(dataDir, "colours.txt");
            if (!File.Exists(p)) return c;
            // a line a group; what follows a # is a note (the group's name)
            var lines = File.ReadAllLines(p);
            for (int i = 0; i < COUNT && i < lines.Length; i++) {
                string line = lines[i];
                int hash = line.IndexOf('#');
                if (hash >= 0) line = line.Substring(0, hash);
                var words = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                for (int j = 0; j < 3 && j < words.Length; j++) {
                    double v;
                    if (double.TryParse(words[j], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) c[i][j] = Math.Max(0, Math.Min(1, v));
                }
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return c;
    }
    public static bool Save(string dataDir, double[][] c) {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < COUNT; i++)
            sb.Append(c[i][0].ToString("0.###", CultureInfo.InvariantCulture)).Append(' ').Append(c[i][1].ToString("0.###", CultureInfo.InvariantCulture))
              .Append(' ').Append(c[i][2].ToString("0.###", CultureInfo.InvariantCulture)).Append("   # ").Append(NAMES[i]).Append('\n');
        string p = Path.Combine(dataDir, "colours.txt"), tmp = p + ".evp-new";
        try {
            File.WriteAllText(tmp, sb.ToString());
            if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p);
            return true;
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return false;
    }
    public static Color ToColor(double[] c) { return Color.FromArgb((int)Math.Round(c[0] * 255), (int)Math.Round(c[1] * 255), (int)Math.Round(c[2] * 255)); }
    public static double[] FromColor(Color k) { return new[] { Math.Round(k.R / 255.0, 3), Math.Round(k.G / 255.0, 3), Math.Round(k.B / 255.0, 3) }; }

    // Windows' own colour picker, starting on `now`; null = cancelled
    public static double[] Pick(IWin32Window owner, double[] now) {
        using (var d = new ColorDialog { FullOpen = true, AnyColor = true, Color = ToColor(now) }) {
            return d.ShowDialog(owner) == DialogResult.OK ? FromColor(d.Color) : null;
        }
    }
    // a group's colour picked and written (false = cancelled or not written)
    public static bool PickGroup(IWin32Window owner, string dataDir, int group) {
        if (dataDir == null || group < 0 || group >= COUNT) return false;
        var all = Load(dataDir);
        var c = Pick(owner, all[group]);
        if (c == null) return false;
        all[group] = c;
        return Save(dataDir, all);
    }
}
