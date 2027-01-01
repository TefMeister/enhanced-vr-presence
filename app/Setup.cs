// Setup.cs -- Enhanced VR Presence (2026-12-06): SAVES PER GUN. Tefa, 2026-12-06: "can you please make a save button next to
// HELP & INFO, so i can actually save this setup as a file that the app recognizes"; then, on the first version (one file for
// everything): "i would like there to be a system where every gun gets a separate save file, so even if i wanted to delete
// the tuned automatic save for the shotgun for example, all the other tuned weapons will not be affected. the same with
// manual saves, so that i can just load a previous, maybe 2 saves back preset and it only affects Lemi and doesn't load in
// any other weapons tuning from 2 saves back".
//
// So a save holds ONE gun's tuning only, and lives in that gun's own folder:
//   Documents\Enhanced VR Presence\setups\<gun name>\
//       autosave.evpsetup        written by itself a moment after every change made here to that gun (Autosave below)
//       <name>.evpsetup          SAVE SETUP: the gun in hand, a name of your choice
//       before-load\<time>.evpsetup   what that gun had, kept before every load (nothing is ever lost)
// What a gun's save holds, cut out of the shared files the mod reads (the mod still reads one file of each; a load writes
// back only that gun's part of each, everything else in them is left as it is):
//   tracks.json   its entry ("3046": its moves, keys, finish marks)
//   zones.json    its entry (its own grip zone numbers; "default", for all guns, is not a gun's)
//   gripdata.txt  its lines ("hold ri3046_Inventory ...": the hand's holds on its parts)
//   magtune.json  its entry (2026-12-17, RE8-151 / RE8-152: the magazine in the hand and the spare; "default" is not a gun's)
//
//   { "app": "Enhanced VR Presence", "kind": "gun", "version": 2, "gun": 3046, "gun_name": "LEMI", "saved": "...",
//     "tracks": { ... } or null, "zones": { ... } or null, "grip": [ "hold ri3046_Inventory grip ...", ... ] }
//
// The app knows the file: LOAD SETUP, a file dropped on the window, or a double click (the app tells Windows the file type is
// its own, for this user). A first-version file (one for everything, "files") still loads, whole, as it was saved.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

static class Setup {
    public const string EXT = ".evpsetup", AUTOSAVE = "autosave";
    // 2026-12-16: --setups <folder> puts the saves (and, beside them, the theme and the hotkeys) somewhere else: a look-test
    // against a stand-in game folder must never write a real gun's automatic save
    public static string RootOverride;
    public static string Root { get { return RootOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Enhanced VR Presence", "setups"); } }
    public static string Folder { get { return Root; } }

    static readonly Dictionary<int, string> Names = new Dictionary<int, string> {   // the Grip Zones app's table (grip-zones-vr GripZones.cs)
        {3040, "M1911"}, {3046, "LEMI"}, {3047, "V61 Custom"}, {3050, "S.T.A.K.E"}, {3115, "Rocket Pistol"},
        {3122, "Samurai Edge - AW Model-01"}, {3124, "USM-AI"}, {3135, "LEMI - Shadows of Rose"}, {3081, "LEMI - Mercenaries"},
        {3082, "M1911 - Mercenaries"}, {3083, "V61 Custom - Mercenaries"}, {3130, "USM-AI - Mercenaries"}, {3042, "F2 Rifle"},
        {3087, "F2 Rifle - Mercenaries"}, {3049, "WCX"}, {3125, "Dragoon"}, {3129, "Dragoon - Mercenaries"}, {3048, "SYG-12"},
        {3086, "SYG-12 - Mercenaries"}, {3021, "W870 TAC"}, {3085, "W870 TAC - Mercenaries"}, {3036, "M1897"},
        {3084, "M1897 - Mercenaries"}, {3147, "M1897 - Shadows of Rose"}, {3023, "GM 79"}, {3008, "M1851 Wolfsbane"},
        {3116, "Handcannon PZ"},
    };
    public static string GunName(int gun) {
        if (Link.Current == GameKind.Shared) return "weapon " + gun;   // its plain name comes in the state file (gunname)
        if (Link.Current == GameKind.Darkness) return "The Darkness gun " + gun;   // its model numbers, not Village's
        if (Link.Current == GameKind.Condemned2) return "Condemned 2 weapon " + gun;
        if (Link.Current == GameKind.Fallout) return "Fallout weapon " + gun.ToString("X8");   // the weapon's form id; its plain name comes in the state file (gunname)
        if (Link.Current == GameKind.Ashes) return "Ashes weapon " + gun.ToString("X8");   // a number made from the weapon's class name (evp_link.h); the name comes in the state file (gunname)
        if (Link.Current == GameKind.SilentHill2) return gun == 1 ? "the pistol" : gun == 2 ? "the shotgun" : gun == 3 ? "the rifle" : "Silent Hill 2 weapon " + gun;   // the mod's own numbers (evplink.cpp)
        string n; return Names.TryGetValue(gun, out n) ? n : "gun " + gun;
    }
    // a gun's own folder (its name, with the number for guns that share one)
    public static string GunFolder(int gun, string root = null) {
        string name = GunName(gun) + " (" + gun + ")";
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '-');
        return Path.Combine(root ?? Root, name);
    }
    static string GripTag(int gun) { return "ri" + gun + "_"; }

    static Dictionary<string, object> ReadJson(string path) {
        try { if (File.Exists(path)) return Json.Obj(Json.Parse(File.ReadAllText(path))); } catch (IOException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { }
        return null;
    }
    static void WriteWhole(string path, string text) {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        string tmp = path + ".evp-new";
        File.WriteAllText(tmp, text);
        if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
    }
    static bool IsGunLine(string line, int gun) {
        var w = line.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        return w.Length > 2 && !w[0].StartsWith("#") && w[1].StartsWith(GripTag(gun), StringComparison.Ordinal);
    }

    // ONE gun's tuning, cut out of the shared files; null parts are simply not there yet
    public static Dictionary<string, object> Cut(string dataDir, int gun) {
        string key = gun.ToString();
        object v;
        var tracks = ReadJson(Path.Combine(dataDir, "tracks.json"));
        var zones = ReadJson(Path.Combine(dataDir, "zones.json"));
        var magtune = ReadJson(Path.Combine(dataDir, "magtune.json"));
        string grip = Path.Combine(dataDir, "gripdata.txt");
        var lines = File.Exists(grip) ? File.ReadAllLines(grip).Where(l => IsGunLine(l, gun)).Select(l => (object)l).ToList() : new List<object>();
        return new Dictionary<string, object> {
            {"app", "Enhanced VR Presence"}, {"kind", "gun"}, {"version", 2.0}, {"gun", (double)gun}, {"gun_name", GunName(gun)},
            {"saved", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")},
            {"tracks", tracks != null && tracks.TryGetValue(key, out v) ? v : null},
            {"zones", zones != null && zones.TryGetValue(key, out v) ? v : null},
            {"grip", lines},
            {"magtune", magtune != null && magtune.TryGetValue(key, out v) ? v : null},
        };
    }

    // SAVE SETUP: the gun's tuning into a file (the dialog puts it in the gun's own folder); returns what it holds, in words
    public static string Save(string dataDir, int gun, string path) {
        var d = Cut(dataDir, gun);
        WriteWhole(path, Json.Write(d));
        return Holds(d);
    }
    static string Holds(Dictionary<string, object> d) {
        var parts = new List<string>();
        object v;
        if (d.TryGetValue("tracks", out v) && v != null) parts.Add("moves");
        if (d.TryGetValue("zones", out v) && v != null) parts.Add("grip zones");
        if (d.TryGetValue("magtune", out v) && v != null) parts.Add("the magazine in the hand");
        if (d.TryGetValue("grip", out v) && Json.Arr(v) != null && Json.Arr(v).Count > 0) parts.Add(Json.Arr(v).Count + " hand holds");
        return parts.Count == 0 ? "nothing tuned yet" : string.Join(", ", parts);
    }

    // the gun a file is for (0 = a first-version file for everything, -1 = not a setup of this app)
    public static int GunOf(string path) {
        var d = ReadJson(path);
        object app, gun, files;
        if (d == null || !d.TryGetValue("app", out app) || Json.Str(app) != "Enhanced VR Presence") return -1;
        if (d.TryGetValue("gun", out gun)) return (int)Json.Num(gun, -1);
        return d.TryGetValue("files", out files) ? 0 : -1;
    }

    // LOAD SETUP: that gun's part of each shared file replaced by the file's; every other gun's left as it is. What the gun
    // had is kept first in its folder's before-load. Returns the gun loaded (0: a first-version file, whole), -1: not a setup.
    public static int Load(string dataDir, string path, string root = null) {
        int gun = GunOf(path);
        if (gun < 0) return -1;
        var d = ReadJson(path);
        if (gun == 0) return LoadWhole(dataDir, d, root) ? 0 : -1;
        WriteWhole(Path.Combine(GunFolder(gun, root), "before-load", DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss") + EXT), Json.Write(Cut(dataDir, gun)));
        string key = gun.ToString();
        object v;
        foreach (var file in new[] { "tracks", "zones", "magtune" }) {
            // a save made before magtune.json (no "magtune" in it at all) leaves the gun's magazine tuning as it is
            if (file == "magtune" && !d.ContainsKey(file)) continue;
            string p = Path.Combine(dataDir, file + ".json");
            var all = ReadJson(p) ?? new Dictionary<string, object>();
            if (d.TryGetValue(file, out v) && v != null) all[key] = v; else all.Remove(key);
            WriteWhole(p, Json.Write(all));
        }
        string grip = Path.Combine(dataDir, "gripdata.txt");
        var keep = File.Exists(grip) ? File.ReadAllLines(grip).Where(l => !IsGunLine(l, gun)).ToList() : new List<string>();
        var mine = d.TryGetValue("grip", out v) && Json.Arr(v) != null ? Json.Arr(v).Select(o => Json.Str(o)).Where(s => s != null && IsGunLine(s, gun)) : Enumerable.Empty<string>();
        keep.AddRange(mine);
        WriteWhole(grip, string.Join("\n", keep) + "\n");
        return gun;
    }

    // a first-version setup (everything in one): loaded whole, as it was saved; the files kept aside first
    static readonly string[] OLD_FILES = { "tracks.json", "zones.json", "gripdata.txt", "reload.txt", "wall.txt" };
    static bool LoadWhole(string dataDir, Dictionary<string, object> d, string root) {
        object f; var files = d.TryGetValue("files", out f) ? Json.Obj(f) : null;
        if (files == null) return false;
        string keep = Path.Combine(root ?? Root, "before-load", DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"));
        Directory.CreateDirectory(keep);
        foreach (var name in OLD_FILES) { string p = Path.Combine(dataDir, name); if (File.Exists(p)) File.Copy(p, Path.Combine(keep, name), true); }
        foreach (var kv in files) if (OLD_FILES.Contains(kv.Key) && Json.Str(kv.Value) != null) WriteWhole(Path.Combine(dataDir, kv.Key), Json.Str(kv.Value));
        return true;
    }

    // THE AUTOMATIC SAVE: the gun's autosave.evpsetup, written a moment after a change made here (MainWindow.Changed)
    public static void Autosave(string dataDir, int gun, string root = null) {
        if (gun <= 0 || dataDir == null) return;
        try { WriteWhole(Path.Combine(GunFolder(gun, root), AUTOSAVE + EXT), Json.Write(Cut(dataDir, gun))); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // tell Windows (this user only) that .evpsetup files open with this app, if it does not know yet or points elsewhere
    public static void Register(string exe) {
        try {
            const string ROOT = @"Software\Classes\";
            const string KIND = "EnhancedVRPresence.Setup";
            string open = "\"" + exe + "\" \"%1\"";
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ROOT + KIND + @"\shell\open\command"))
                if (k != null && (k.GetValue("") as string) == open) return;
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ROOT + EXT)) k.SetValue("", KIND);
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ROOT + KIND)) k.SetValue("", "Enhanced Virtual Presence setup");
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ROOT + KIND + @"\DefaultIcon")) k.SetValue("", "\"" + exe + "\",0");
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ROOT + KIND + @"\shell\open\command")) k.SetValue("", open);
        } catch (Exception) { }   // no harm: LOAD SETUP and dropping a file on the window still work
    }
}
