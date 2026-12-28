// TabKick.cs -- Enhanced VR Presence, RE8-133 (2026-12-11): THE RECOIL KICK on the Timings tab, under FIRE. Tefa, 2026-12-06:
// "same for recoil kick, to make sure that hands ride the gun all the way through the recoil animation"; 2026-12-11: "please
// also just do the recoil part".
//
// The kick is keys on the shot's own frames (Visceral RE8 b224, kick.h): at each key the gun is this far BACK, this far UP
// and its muzzle tipped this far UP; straight lines between keys; past the last key the gun is back. The file is kick.json in
// the mod's folder: {"default": {"keys": [[frame, back_cm, up_cm, muzzle_deg], ...]}, "3046": {...}}; a gun with keys of its
// own uses them whole, else "default", else the mod's built-in (0: nothing, 2: 2.5 cm / 0.6 cm / 7 deg, 10: nothing).
// HOW TO TUNE: FIRE (the shot is held on a frame), step to a frame, KICK KEY HERE, then the three sliders set that key; the
// gun shows it at once, and a left hand on the gun rides it. LET GO and fire: the kick plays on every shot.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class MainWindow {
    static readonly double[][] KICK_BUILT_IN = { new[] { 0.0, 0, 0, 0 }, new[] { 2.0, 2.5, 0.6, 7.0 }, new[] { 10.0, 0, 0, 0 } };
    static readonly string[] KICK_NAMES = { "back", "up", "muzzle up" };
    static readonly string[] KICK_UNITS = { "cm", "cm", "°" };
    static readonly double[] KICK_MIN = { 0, -10, 0 }, KICK_MAX = { 15, 10, 45 };
    readonly FancySlider[] kickSliders = new FancySlider[3];
    readonly SkinLabel[] kickValues = new SkinLabel[3];
    readonly SkinCheckBox[] kickTicks = new SkinCheckBox[3];
    SkinPanel kickPanel;
    SkinButton kickKeyHere, kickRemove, kickReset;
    SkinLabel kickInfo;
    bool kickSyncing;
    string kickShown;

    void BuildKickPanel(SkinPanel page, int y) {
        kickPanel = new SkinPanel { Location = new Point(10, y), Size = new Size(1300, 118), Tint = Term.BoxTint };
        page.Controls.Add(kickPanel);
        Label("RECOIL KICK", 8, 10, 110, 20, Term.Ink, kickPanel).Font = Term.Bold(10f);
        kickKeyHere = Small("KICK KEY HERE", 122, 6, 130, KickKeyHere, kickPanel, "KICK KEY HERE: the frame the shot is held on becomes a kick key, with the kick the gun shows there now (nothing jumps). The three sliders then set it.");
        kickRemove = Small("REMOVE KICK KEY", 256, 6, 140, KickRemove, kickPanel, "REMOVE KICK KEY: the key on this frame goes; the kick runs straight past it.");
        // RE8-161 (2026-12-14, Tefa: "again the all weapons button is not needed ... these are sometimes grayed out, depending on
        // the frame and i don't understand why i cannot just tune every frame's kick height ... let me have control over the
        // whole thing"): no ALL WEAPONS (each weapon its own kick); the sliders are always there with a weapon in hand, and a
        // slider moved on a frame that is not a key makes it one (KICK KEY HERE is then only a shortcut).
        kickReset = Small("RESET THIS KICK", 1300 - 150, 6, 140, KickResetAll, kickPanel, "RESET THIS KICK: this weapon's own keys go: it is back to the mod's built-in kick.");
        for (int i = 0; i < 3; i++) {
            int row = i, x0 = 8 + i * 430;
            kickTicks[i] = new SkinCheckBox { Location = new Point(x0, 54), Size = new Size(22, 22), BackColor = Color.Transparent, Tag = "kick:" + i };
            kickPanel.Controls.Add(kickTicks[i]);
            Say(kickTicks[i], "TICK: Q / E step the key's " + KICK_NAMES[i] + " (0.1 cm / 1 degree; Shift: five times). In the headset: the right stick.");
            Label(KICK_NAMES[i], x0 + 26, 55, 84, 20, Term.Ink, kickPanel).Font = Term.Bold(10f);
            var s = new FancySlider { Location = new Point(x0 + 110, 44), Size = new Size(210, 44), Minimum = (int)(KICK_MIN[i] * 10), Maximum = (int)(KICK_MAX[i] * 10), SmallChange = i == 2 ? 10 : 1, LargeChange = i == 2 ? 50 : 5, Signed = i == 1 };
            s.LeftText = KICK_MIN[i] + ""; s.RightText = KICK_MAX[i] + " " + KICK_UNITS[i];
            s.ValueChanged += (o, e) => { if (!kickSyncing) KickSet(row, kickSliders[row].Value / 10.0); };
            kickPanel.Controls.Add(s);
            kickSliders[i] = s;
            Say(s, "The kick key on this frame: the gun " + (i == 0 ? "pushed BACK toward you" : i == 1 ? "lifted UP" : "tipped MUZZLE UP") + ". On any frame: moving it makes the frame a key.");
            kickValues[i] = Label("", x0 + 326, 55, 90, 20, Term.Ink, kickPanel);
            kickValues[i].Font = Term.F(10f);
        }
        kickInfo = Label("", 8, 94, 1280, 20, Term.Dim, kickPanel);
        kickInfo.Font = Term.F(9.5f);
        Say(kickInfo, "The kick's keys for this weapon: frame: back / up / muzzle.");
    }

    string KickPath { get { return link.DataDir == null || !TimingsAnswered /* 2026-12-28: any game that lists "timings" (TabFire.cs) */ ? null : Path.Combine(link.DataDir, "kick.json"); } }
    string KickGroup { get { return state.Gun <= 0 ? "default" : state.Gun.ToString(); } }
    int KickFrame { get { return (int)Math.Round(link.FireFrame); } }
    Dictionary<string, object> KickLoad() {
        try { string p = KickPath; if (p != null && File.Exists(p)) { var d = Json.Obj(Json.Parse(File.ReadAllText(p))); if (d != null) return d; } } catch (Exception) { }
        return new Dictionary<string, object>();
    }
    static List<double[]> KickKeysOf(Dictionary<string, object> all, string group) {
        var list = new List<double[]>();
        var arr = Json.Arr(Sub(all, group, false) != null && Sub(all, group, false).ContainsKey("keys") ? Sub(all, group, false)["keys"] : null);
        if (arr == null) return null;
        foreach (var k in arr) { var a = Json.Arr(k); if (a != null && a.Count >= 4) list.Add(new[] { Json.Num(a[0], 0), Json.Num(a[1], 0), Json.Num(a[2], 0), Json.Num(a[3], 0) }); }
        list.Sort((x, y) => x[0].CompareTo(y[0]));
        return list.Count > 0 ? list : null;
    }
    // the keys the game uses for a group: its own, else default's, else the built-in
    List<double[]> KickEffective(Dictionary<string, object> all, string group) {
        var k = KickKeysOf(all, group) ?? KickKeysOf(all, "default");
        if (k != null) return k;
        var b = new List<double[]>();
        foreach (var x in KICK_BUILT_IN) b.Add((double[])x.Clone());
        return b;
    }
    static double[] KickAt(List<double[]> keys, double frame) {
        if (keys.Count == 0 || frame <= keys[0][0]) return new[] { frame, 0.0, 0, 0 };
        for (int i = 1; i < keys.Count; i++) {
            if (frame > keys[i][0]) continue;
            double[] a = keys[i - 1], b = keys[i];
            double t = b[0] > a[0] ? (frame - a[0]) / (b[0] - a[0]) : 1;
            return new[] { frame, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t, a[3] + (b[3] - a[3]) * t };
        }
        return new[] { frame, 0.0, 0, 0 };
    }
    void KickSave(Dictionary<string, object> all, List<double[]> keys) {
        string p = KickPath;
        if (p == null) return;
        keys.Sort((x, y) => x[0].CompareTo(y[0]));
        var arr = new List<object>();
        foreach (var k in keys) arr.Add(new List<object> { k[0], Math.Round(k[1], 2), Math.Round(k[2], 2), Math.Round(k[3], 2) });
        Sub(all, KickGroup, true)["keys"] = arr;
        try { string tmp = p + ".evp-new"; File.WriteAllText(tmp, Json.Write(all)); if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p); }
        catch (Exception) { Notice("kick.json could not be written"); return; }
        Changed();
        kickShown = null;
        RefreshKick();
    }
    bool KickHeld { get { return state.FireState == "held"; } }
    // 2026-12-26 (EVP-T-278, F-688): with no shot held there is no frame to see: the kick's buttons and sliders then worked on
    // the last held frame (frame 0 after FIRE) unseen, and REMOVE KICK KEY took the first key away
    bool KickNoShot() { if (KickHeld) return false; Notice("THE KICK: hold a shot first (FIRE), then its frame's kick is set here"); return true; }
    void KickKeyHere() {
        if (state.Gun <= 0 || KickNoShot()) return;
        var all = KickLoad();
        var keys = KickEffective(all, KickGroup);
        if (keys.Exists(k => (int)Math.Round(k[0]) == KickFrame)) { KickSave(all, keys); return; }
        var at = KickAt(keys, KickFrame);
        keys.Add(new[] { (double)KickFrame, at[1], at[2], at[3] });
        KickSave(all, keys);
    }
    void KickRemove() {
        if (KickNoShot()) return;
        var all = KickLoad();
        var keys = KickEffective(all, KickGroup);
        if (keys.RemoveAll(k => (int)Math.Round(k[0]) == KickFrame) > 0) KickSave(all, keys);
    }
    void KickSet(int which, double v) {
        if (state.Gun <= 0 || KickNoShot()) return;
        var all = KickLoad();
        var keys = KickEffective(all, KickGroup);
        var key = keys.Find(k => (int)Math.Round(k[0]) == KickFrame);
        if (key == null) {   // not a key yet: this frame becomes one, from what the kick is here now (nothing jumps)
            var at = KickAt(keys, KickFrame);
            key = new[] { (double)KickFrame, at[1], at[2], at[3] };
            keys.Add(key);
        }
        v = Math.Max(KICK_MIN[which], Math.Min(KICK_MAX[which], v));
        if (Math.Abs(key[1 + which] - v) < 1e-6) return;
        key[1 + which] = v;
        KickSave(all, keys);
    }
    void KickStepBy(int which, double amount) {
        var keys = KickEffective(KickLoad(), KickGroup);
        var key = keys.Find(k => (int)Math.Round(k[0]) == KickFrame) ?? KickAt(keys, KickFrame);
        KickSet(which, key[1 + which] + amount);
    }
    void KickResetAll() {
        var all = KickLoad();
        var g = Sub(all, KickGroup, false);
        if (g == null || !g.Remove("keys")) return;
        string p = KickPath;
        try { File.WriteAllText(p, Json.Write(all)); } catch (Exception) { }
        Changed();
        kickShown = null;
        RefreshKick();
    }

    // five times a second (RefreshFire calls it)
    void RefreshKick() {
        if (kickInfo == null) return;
        string p = KickPath;
        string sig = (p == null ? "none" : (File.Exists(p) ? File.GetLastWriteTimeUtc(p).Ticks : 0) + "") + "|" + KickGroup + "|" + KickFrame + "|" + KickHeld;
        if (sig == kickShown) return;
        kickShown = sig;
        var all = KickLoad();
        var keys = KickEffective(all, KickGroup);
        var key = keys.Find(k => (int)Math.Round(k[0]) == KickFrame);
        bool on = state.Gun > 0;
        var show = key ?? KickAt(keys, KickFrame);
        bool dragging = false;
        foreach (var s in kickSliders) if (s.Capture) dragging = true;
        kickSyncing = true;
        for (int i = 0; i < 3; i++) {
            kickSliders[i].Enabled = on;
            if (!dragging) kickSliders[i].Value = (int)Math.Round(Math.Max(KICK_MIN[i], Math.Min(KICK_MAX[i], show[1 + i])) * 10);
            kickValues[i].Text = show[1 + i].ToString("0.0") + " " + KICK_UNITS[i];
        }
        kickSyncing = false;
        kickKeyHere.Enabled = on && key == null;
        kickRemove.Enabled = on && key != null;
        var parts = new List<string>();
        foreach (var k in keys) parts.Add("frame " + k[0].ToString("0") + ": " + k[1].ToString("0.0") + " / " + k[2].ToString("0.0") + " cm / " + k[3].ToString("0") + "°");
        bool own = KickKeysOf(all, KickGroup) != null;
        kickInfo.Text = (state.Gun <= 0 ? "no weapon in hand" : state.Gun == 3046 ? "LEMI" : "weapon " + state.Gun) + (own ? "" : " (the mod's built-in)") +
                        "   keys  " + string.Join("   |   ", parts.ToArray()) + (key != null ? "      · THIS FRAME IS A KEY" : "") + (KickHeld ? "" : "      · FIRE to see it on the gun");
    }
}
