// Setup.cs -- Enhanced VR Presence (2026-12-06): SAVE SETUP and LOAD SETUP. Tefa, 2026-12-06: "can you please make a save
// button next to HELP & INFO, so i can actually save this setup as a file that the app recognizes".
//
// A setup is ONE file, "<name>.evpsetup", holding a copy of every tuning file the tabs work on (the same files the mod and
// the five poser apps use; plan 2026-12-06b, D1). Saved in Documents\Enhanced VR Presence\setups by default. Loading one
// first copies the files as they are now into setups\before-load\<time>\ (nothing is ever lost), then writes each file the
// setup holds back into the game's data folder; the mod reads them again by itself (tracks.json and zones.json within a
// third of a second). A file the setup does not hold is left as it is.
//
// The app knows the file: LOAD SETUP, a setup dropped on the window, or "EnhancedVRPresence.exe <file>.evpsetup" (which is
// what a double click in Explorer does once the app has told Windows the file type is its own; per user, no admin).
//
//   { "app": "Enhanced VR Presence", "kind": "setup", "version": 1, "saved": "2026-12-06 11:50", "game": "Village",
//     "files": { "tracks.json": "<the file's text>", "zones.json": "...", ... } }
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

static class Setup {
    public const string EXT = ".evpsetup";
    // every tuning file a tab works on (grows as the tabs come): the move's key frames, the grip zones (2c), the hand on the
    // gun (gripdata), the reload's numbers, the hand wall's shapes
    public static readonly string[] FILES = { "tracks.json", "zones.json", "gripdata.txt", "reload.txt", "wall.txt" };
    public static string Folder { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Enhanced VR Presence", "setups"); } }

    // the setup as it stands in the game's data folder, written to path; returns how many files went in
    public static int Save(string dataDir, string path) {
        var files = new Dictionary<string, object>();
        foreach (var name in FILES) {
            string f = Path.Combine(dataDir, name);
            if (File.Exists(f)) files[name] = File.ReadAllText(f);
        }
        var d = new Dictionary<string, object> {
            {"app", "Enhanced VR Presence"}, {"kind", "setup"}, {"version", 1.0}, {"saved", DateTime.Now.ToString("yyyy-MM-dd HH:mm")},
            {"game", "Village"}, {"files", files},
        };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, Json.Write(d));
        if (File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
        return files.Count;
    }

    // what a setup file holds (null = not a setup of this app)
    public static Dictionary<string, string> Read(string path) {
        try {
            var d = Json.Obj(Json.Parse(File.ReadAllText(path)));
            object app, files;
            if (d == null || !d.TryGetValue("app", out app) || Json.Str(app) != "Enhanced VR Presence" || !d.TryGetValue("files", out files)) return null;
            var f = Json.Obj(files);
            if (f == null) return null;
            var r = new Dictionary<string, string>();
            foreach (var kv in f) if (FILES.Contains(kv.Key) && Json.Str(kv.Value) != null) r[kv.Key] = Json.Str(kv.Value);
            return r;
        } catch (IOException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { }
        return null;
    }

    // a setup back into the game's data folder; the files as they were first go to setups\before-load\<time>\.
    // Returns how many files were written, -1 when the file is not a setup.
    public static int Load(string dataDir, string path, string keepRoot = null) {
        var files = Read(path);
        if (files == null) return -1;
        string keep = Path.Combine(keepRoot ?? Folder, "before-load", DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss"));
        Directory.CreateDirectory(keep);
        foreach (var name in FILES) {
            string f = Path.Combine(dataDir, name);
            if (File.Exists(f)) File.Copy(f, Path.Combine(keep, name), true);
        }
        int n = 0;
        foreach (var kv in files) {
            string f = Path.Combine(dataDir, kv.Key), tmp = f + ".evp-new";
            File.WriteAllText(tmp, kv.Value);
            if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f);
            n++;
        }
        return n;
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
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ROOT + KIND)) k.SetValue("", "Enhanced VR Presence setup");
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ROOT + KIND + @"\DefaultIcon")) k.SetValue("", "\"" + exe + "\",0");
            using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ROOT + KIND + @"\shell\open\command")) k.SetValue("", open);
        } catch (Exception) { }   // no harm: LOAD SETUP and dropping a file on the window still work
    }
}
