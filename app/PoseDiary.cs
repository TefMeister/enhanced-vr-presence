// PoseDiary.cs -- Enhanced VR Presence (2026-12-20, Tefa: "when i'm doing the hand poses, can you ride along and see what
// i'm doing? so maybe you can learn that way, which poses get saved, and i'll always save the milestone ones by hand so you
// know to read these and know that this is good, and i'll save a complete one separately so you can learn what a complete
// thing looks like for each weapon type"; then "please build the recorder").
//
// THE RECORDER: twice a second it looks at the files hand tuning changes, whichever tab or key changed them:
//   <data>\hand_poser\guns\*.json            the finger poses (Hand poses tab)
//   <data>\visceral_re8\tracks.json          the moves' keys and the hand's place on a part (HAND ON's hold-<row> key)
//   <data>\visceral_re8\zones.json           the grip zones, the weapon in the hand
//   <data>\visceral_re8\gunshapes.json       the gun's collision shapes
//   <data>\visceral_re8\handzones.json       the zone spheres on the hands
//   <data>\visceral_re8\gripdata.txt         the kept holds
// and writes one line per change to <data>\hand_poser\pose_diary.jsonl: the time, the file, the gun and where each hand is,
// and each number that changed (its place in the file, from, to). Nothing is written while nothing changes; the first look
// at a file only remembers it. Claude reads the diary afterwards (no AI usage while it runs).
//
// SAVE MILESTONE (Hand poses tab): the pose on the sliders as it is now, kept in <data>\hand_poser\milestones\<gun>\ with
// the gun's moves and zones beside it: "this one is good".
// SAVE COMPLETE (Hand poses tab): every pose file of the gun in hand plus its moves, zones, shapes and holds, kept in
// <data>\hand_poser\complete\<gun> <time>\: "this is what a finished gun looks like".
// Both also write a line in the diary, so the order of events is in one place.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

static class PoseDiary {
    const long ROTATE_BYTES = 5L * 1024 * 1024;    // a diary bigger than this is put aside (kept) and a new one started
    const int MAX_CHANGES_PER_LINE = 80;            // a whole new file is listed up to this many numbers
    static readonly string[] DATA_FILES = { "tracks.json", "zones.json", "gunshapes.json", "handzones.json", "gripdata.txt" };
    static readonly Dictionary<string, Dictionary<string, string>> seen = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string, DateTime> stamps = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
    public static int Lines;                        // lines written this run (the self-test reads it)

    static string Root(string dataDir) { return Path.GetDirectoryName(dataDir); }   // <game>\reframework\data
    public static string DiaryPath(string dataDir) { return Path.Combine(Root(dataDir), "hand_poser", "pose_diary.jsonl"); }

    static IEnumerable<string> Watched(string dataDir) {
        foreach (var f in DATA_FILES) yield return Path.Combine(dataDir, f);
        string guns = Path.Combine(Root(dataDir), "hand_poser", "guns");
        if (Directory.Exists(guns)) foreach (var f in Directory.GetFiles(guns, "*.json")) yield return f;
    }

    // context: who / where, e.g. {"gun": "LEMI", "lspot": "slide", "rspot": ""}
    public static void Tick(string dataDir, Dictionary<string, object> context) {
        if (dataDir == null || !Directory.Exists(dataDir)) return;
        var now = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in Watched(dataDir)) {
            now.Add(path);
            DateTime t;
            try { if (!File.Exists(path)) continue; t = File.GetLastWriteTimeUtc(path); } catch (Exception) { continue; }
            DateTime was;
            if (stamps.TryGetValue(path, out was) && was == t) continue;
            Dictionary<string, string> flat = Read(path);
            if (flat == null) continue;                  // half written: next look
            stamps[path] = t;
            Dictionary<string, string> before;
            bool known = seen.TryGetValue(path, out before);
            seen[path] = flat;
            if (!known && !firstLookDone) continue;      // the first look at a run's start only remembers
            var changes = Diff(known ? before : new Dictionary<string, string>(), flat);
            if (changes.Count > 0) Write(dataDir, Rel(dataDir, path), known ? "changed" : "new file", changes, context);
        }
        foreach (var gone in new List<string>(seen.Keys))
            if (!now.Contains(gone)) { seen.Remove(gone); stamps.Remove(gone); Write(dataDir, Rel(dataDir, gone), "removed", new List<object>(), context); }
        firstLookDone = true;
    }
    static bool firstLookDone;
    public static void ResetForTest() { seen.Clear(); stamps.Clear(); firstLookDone = false; Lines = 0; }

    static string Rel(string dataDir, string path) {
        string root = Root(dataDir) + Path.DirectorySeparatorChar;
        return path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? path.Substring(root.Length).Replace('\\', '/') : path;
    }

    // a file as "place in the file" -> "value" (a JSON file by its keys, a text file by its lines)
    static Dictionary<string, string> Read(string path) {
        string text;
        try {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(fs)) text = r.ReadToEnd();
        } catch (Exception) { return null; }
        var flat = new Dictionary<string, string>();
        if (path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) {
            object v;
            try { v = Json.Parse(text); } catch (Exception) { return null; }
            if (v == null && text.Trim().Length > 0) return null;
            Flatten("", v, flat);
        } else {
            // a text file: keyed by the line's first three words ("hold <gun> <row>"), else by its line number
            var lines = text.Replace("\r", "").Split('\n');
            for (int i = 0; i < lines.Length; i++) {
                string l = lines[i].Trim();
                if (l == "" || l.StartsWith("#")) continue;
                var w = l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                string key = w.Length >= 3 ? w[0] + " " + w[1] + " " + w[2] : "line " + (i + 1);
                flat[key] = l;
            }
        }
        return flat;
    }
    static void Flatten(string at, object v, Dictionary<string, string> flat) {
        var o = Json.Obj(v);
        if (o != null) { foreach (var kv in o) Flatten(at == "" ? kv.Key : at + "/" + kv.Key, kv.Value, flat); return; }
        var a = Json.Arr(v);
        if (a != null) { for (int i = 0; i < a.Count; i++) Flatten(at + "/" + i, a[i], flat); return; }
        flat[at] = v is double ? ((double)v).ToString("0.#####", CultureInfo.InvariantCulture) : v == null ? "null" : v is bool ? ((bool)v ? "true" : "false") : v.ToString();
    }
    static List<object> Diff(Dictionary<string, string> a, Dictionary<string, string> b) {
        var outp = new List<object>();
        foreach (var kv in b) {
            string old;
            if (!a.TryGetValue(kv.Key, out old)) outp.Add(new List<object> { kv.Key, null, kv.Value });
            else if (old != kv.Value) outp.Add(new List<object> { kv.Key, old, kv.Value });
        }
        foreach (var kv in a) if (!b.ContainsKey(kv.Key)) outp.Add(new List<object> { kv.Key, kv.Value, null });
        return outp;
    }

    static void Write(string dataDir, string file, string what, List<object> changes, Dictionary<string, object> context) {
        var line = new Dictionary<string, object>();
        line["t"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.f", CultureInfo.InvariantCulture);
        line["what"] = what;
        line["file"] = file;
        if (context != null) foreach (var kv in context) line[kv.Key] = kv.Value;
        if (changes.Count > MAX_CHANGES_PER_LINE) { line["more"] = (double)(changes.Count - MAX_CHANGES_PER_LINE); changes = changes.GetRange(0, MAX_CHANGES_PER_LINE); }
        line["changes"] = changes;
        Append(dataDir, line);
    }
    static void Append(string dataDir, Dictionary<string, object> line) {
        string path = DiaryPath(dataDir);
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            if (File.Exists(path) && new FileInfo(path).Length > ROTATE_BYTES)
                File.Move(path, Path.Combine(Path.GetDirectoryName(path), "pose_diary-" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".jsonl"));
            File.AppendAllText(path, Json.Write(line).Replace("\r", "").Replace("\n", " ") + "\n", new UTF8Encoding(false));
            Lines++;
        } catch (Exception) { }
    }

    static string Safe(string s) { foreach (char c in "<>:\"/\\|?*") s = s.Replace(c, '_'); return s.Trim(); }
    static object Part(string dataDir, string file, string gunNum) {
        try {
            var d = Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(dataDir, file))));
            return d != null && gunNum != "" && d.ContainsKey(gunNum) ? d[gunNum] : null;
        } catch (Exception) { return null; }
    }
    static List<object> Holds(string dataDir, string gunId) {
        var outp = new List<object>();
        foreach (var f in new[] { "gripdata.txt", "gripdata-learned.txt" }) {
            string p = Path.Combine(dataDir, f);
            if (!File.Exists(p)) continue;
            try { foreach (var l in File.ReadAllLines(p)) if (gunId != "" && l.StartsWith("hold " + gunId + " ")) outp.Add(l.Trim()); } catch (Exception) { }
        }
        return outp;
    }

    // SAVE MILESTONE: the pose file `poseFile` (its full path) as it is now, with the gun's moves and zones; returns the kept file
    public static string Milestone(string dataDir, string poseFile, string gunName, string gunNum, string gunId, string hand, string spot) {
        if (dataDir == null || poseFile == null || !File.Exists(poseFile)) return null;
        try {
            string dir = Path.Combine(Root(dataDir), "hand_poser", "milestones", Safe(gunName == "" ? "no gun" : gunName));
            Directory.CreateDirectory(dir);
            string stamp = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss");
            var keep = new Dictionary<string, object>();
            keep["kind"] = "milestone";
            keep["time"] = stamp;
            keep["gun"] = gunName; keep["gun_number"] = gunNum; keep["hand"] = hand; keep["spot"] = spot;
            keep["pose_file"] = Path.GetFileName(poseFile);
            keep["pose"] = Json.Parse(File.ReadAllText(poseFile));
            keep["tracks"] = Part(dataDir, "tracks.json", gunNum);
            keep["zones"] = Part(dataDir, "zones.json", gunNum);
            keep["holds"] = Holds(dataDir, gunId);
            string outp = Path.Combine(dir, Path.GetFileNameWithoutExtension(poseFile) + " " + stamp + ".json");
            File.WriteAllText(outp, Json.Write(keep));
            Append(dataDir, new Dictionary<string, object> { { "t", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.f", CultureInfo.InvariantCulture) }, { "what", "MILESTONE" }, { "gun", gunName }, { "hand", hand }, { "spot", spot }, { "kept", Rel(dataDir, outp) } });
            return outp;
        } catch (Exception) { return null; }
    }

    // SAVE COMPLETE: every pose file of the gun ("<gun>.json", "<gun> @ ...json") and its moves, zones, shapes, holds; returns the folder
    public static string Complete(string dataDir, string gunName, string gunNum, string gunId) {
        if (dataDir == null || gunName == "") return null;
        try {
            string guns = Path.Combine(Root(dataDir), "hand_poser", "guns");
            string stamp = DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss");
            string dir = Path.Combine(Root(dataDir), "hand_poser", "complete", Safe(gunName) + " " + stamp);
            Directory.CreateDirectory(dir);
            int n = 0;
            string safeGun = Safe(gunName);
            if (Directory.Exists(guns))
                foreach (var f in Directory.GetFiles(guns, "*.json")) {
                    string name = Path.GetFileNameWithoutExtension(f);
                    if (name == safeGun || name.StartsWith(safeGun + " @ ")) { File.Copy(f, Path.Combine(dir, Path.GetFileName(f))); n++; }
                }
            var gun = new Dictionary<string, object>();
            gun["kind"] = "complete"; gun["time"] = stamp; gun["gun"] = gunName; gun["gun_number"] = gunNum; gun["gun_id"] = gunId;
            gun["pose_files"] = (double)n;
            gun["tracks"] = Part(dataDir, "tracks.json", gunNum);
            gun["zones"] = Part(dataDir, "zones.json", gunNum);
            gun["gunshapes"] = GunShapesOf(dataDir, gunId);
            gun["holds"] = Holds(dataDir, gunId);
            File.WriteAllText(Path.Combine(dir, "GUN.json"), Json.Write(gun));
            Append(dataDir, new Dictionary<string, object> { { "t", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.f", CultureInfo.InvariantCulture) }, { "what", "COMPLETE" }, { "gun", gunName }, { "pose_files", (double)n }, { "kept", Rel(dataDir, dir) } });
            return dir;
        } catch (Exception) { return null; }
    }
    static object GunShapesOf(string dataDir, string gunId) {
        try {
            var d = Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(dataDir, "gunshapes.json"))));
            var g = d == null ? null : Json.Obj(d.ContainsKey("guns") ? d["guns"] : null);
            return g != null && gunId != "" && g.ContainsKey(gunId) ? g[gunId] : null;
        } catch (Exception) { return null; }
    }
}
