// Tracks.cs -- Enhanced VR Presence, step 2b (2026-12-06): a move's track as KEY FRAMES (plan: visceral-re8-vr
// modding-notes/2026-12-06b, D5). Tefa, 2026-12-06: the magazine "going in through the handle at first"; "i really need to
// be able to tune all the moving parts ... so the mag will only slide straight in and out inside the chamber". One straight
// line between a first and a last frame cannot do both, so a track is any number of keys, straight between neighbours.
//
// tracks.json, per gun number, per move:
//   { "steps": 60, "keys": [ {"at": 0, "pos": [x, y, z]}, {"at": 20, "pos": [...]}, {"at": 60, "pos": [0, 0, 0]} ],
//     "start": [...], "end": [...] }
// "pos" = metres from the part's seat, in the gun's own axes. The mod (native/src/puppet.cpp, b208 on) goes by "keys".
// "start" / "end" are written as well, the same as the first and the last key, so a build before b208 still runs the
// move (straight). A file of step 1 (no "keys") is read as keys at 0 and at "steps": Tefa's tuned first frame carries over.
// The first and the last key always stay (frame 0 and frame 60); keys between can be made and removed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

class TrackKey {
    public int At;
    public double[] Pos;
    public TrackKey(int at, double[] pos) { At = at; Pos = pos; }
}

partial class Link {
    public const string GUN = "3046", MOVE = "mag-insert";

    Dictionary<string, object> ReadTracks(string path) {
        try { if (File.Exists(path)) return Json.Obj(Json.Parse(File.ReadAllText(path))); } catch (IOException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { }
        return null;
    }
    static Dictionary<string, object> MoveOf(Dictionary<string, object> all) {
        object g, m;
        var gun = all != null && all.TryGetValue(GUN, out g) ? Json.Obj(g) : null;
        return gun != null && gun.TryGetValue(MOVE, out m) ? Json.Obj(m) : null;
    }
    static double[] Three(object v) {
        var a = Json.Arr(v);
        if (a == null || a.Count < 3) return null;
        var r = new[] { Json.Num(a[0], double.NaN), Json.Num(a[1], double.NaN), Json.Num(a[2], double.NaN) };
        return r.Any(double.IsNaN) ? null : r;
    }

    // the keys as the file has them, sorted, the ends always there; null = no track
    public static List<TrackKey> KeysOf(Dictionary<string, object> move) {
        if (move == null) return null;
        var keys = new List<TrackKey>();
        object kv, sv, ev;
        var list = move.TryGetValue("keys", out kv) ? Json.Arr(kv) : null;
        if (list != null) {
            foreach (var o in list) {
                var k = Json.Obj(o);
                if (k == null) continue;
                object at, pos;
                int a = k.TryGetValue("at", out at) ? (int)Math.Round(Json.Num(at, -1)) : -1;
                var p = k.TryGetValue("pos", out pos) ? Three(pos) : null;
                if (a < 0 || a > STEPS || p == null || keys.Any(x => x.At == a)) continue;
                keys.Add(new TrackKey(a, p));
            }
        } else {
            var s = move.TryGetValue("start", out sv) ? Three(sv) : null;
            var e = move.TryGetValue("end", out ev) ? Three(ev) : null;
            if (s != null) keys.Add(new TrackKey(0, s));
            if (e != null) keys.Add(new TrackKey(STEPS, e));
        }
        keys.Sort((x, y) => x.At.CompareTo(y.At));
        if (keys.Count < 2 || keys[0].At != 0 || keys[keys.Count - 1].At != STEPS) return null;
        return keys;
    }

    // where the part is at a frame: straight between the two keys either side (the mod's own rule, puppet.cpp track_at)
    public static double[] At(List<TrackKey> keys, int step) {
        if (step <= keys[0].At) return (double[])keys[0].Pos.Clone();
        for (int i = 1; i < keys.Count; i++) {
            if (step > keys[i].At) continue;
            var a = keys[i - 1]; var b = keys[i];
            double k = (step - a.At) / (double)(b.At - a.At);
            return new[] { a.Pos[0] + (b.Pos[0] - a.Pos[0]) * k, a.Pos[1] + (b.Pos[1] - a.Pos[1]) * k, a.Pos[2] + (b.Pos[2] - a.Pos[2]) * k };
        }
        return (double[])keys[keys.Count - 1].Pos.Clone();
    }

    string TracksPath { get { return DataDir == null ? null : Path.Combine(DataDir, "tracks.json"); } }

    // the LEMI's magazine insert as keys now (null = no file, no track)
    public List<TrackKey> Keys() {
        string path = TracksPath;
        return path == null ? null : KeysOf(MoveOf(ReadTracks(path)));
    }

    // the keys written back: "keys", and "start" / "end" the same as the ends (for builds before b208); everything else in
    // the file (other guns, other moves, "steps") is kept as it was
    bool WriteKeys(List<TrackKey> keys) {
        string path = TracksPath;
        var all = path == null ? null : ReadTracks(path);
        var move = MoveOf(all);
        if (move == null) return false;
        keys.Sort((x, y) => x.At.CompareTo(y.At));
        Func<double[], List<object>> list = p => new List<object> { Math.Round(p[0], 4), Math.Round(p[1], 4), Math.Round(p[2], 4) };
        move["keys"] = keys.Select(k => (object)new Dictionary<string, object> { { "at", (double)k.At }, { "pos", list(k.Pos) } }).ToList();
        move["start"] = list(keys[0].Pos);
        move["end"] = list(keys[keys.Count - 1].Pos);
        return Swap(path, Json.Write(all));
    }

    // 2026-12-06 (Tefa: "a key i can put on the slider, where after that point in the animation, it gets finished
    // automatically, even if the player lets go of motion controllers"): the move's "finish" step, -1 = none. In play (mod
    // b211, reload.cpp) a magazine at the well then rides this path as far as the hand pushes it, and past the mark the game
    // takes it home. Inside the move only (not on its first or last frame).
    public int Finish() {
        string path = TracksPath;
        var move = path == null ? null : MoveOf(ReadTracks(path));
        object f;
        if (move == null || !move.TryGetValue("finish", out f)) return -1;
        int at = (int)Math.Round(Json.Num(f, -1));
        return at > 0 && at < STEPS ? at : -1;
    }
    public bool SetFinish(int step) {
        string path = TracksPath;
        var all = path == null ? null : ReadTracks(path);
        var move = MoveOf(all);
        if (move == null) return false;
        if (step > 0 && step < STEPS) move["finish"] = (double)step; else move.Remove("finish");
        return Swap(path, Json.Write(all));
    }

    // KEY HERE: the frame becomes a key at the place the part has there now, so nothing jumps
    public bool AddKey(int step) {
        var keys = Keys();
        if (keys == null || step <= 0 || step >= STEPS || keys.Any(k => k.At == step)) return false;
        keys.Add(new TrackKey(step, At(keys, step)));
        return WriteKeys(keys);
    }

    // REMOVE KEY: never the first or the last
    public bool RemoveKey(int step) {
        var keys = Keys();
        if (keys == null || step <= 0 || step >= STEPS) return false;
        int n = keys.RemoveAll(k => k.At == step);
        return n > 0 && WriteKeys(keys);
    }

    // the key the slider stands on, moved by metres along one of the gun's own axes (0 x, 1 y, 2 z); the mod reads
    // tracks.json again within a third of a second. Returns the key's three numbers (null = not a key, or no file).
    public double[] NudgeKey(int step, int axis, double metres) {
        var keys = Keys();
        var key = keys == null ? null : keys.FirstOrDefault(k => k.At == step);
        if (key == null) return null;
        if (metres != 0 && axis >= 0 && axis < 3) {
            key.Pos[axis] = Math.Round(key.Pos[axis] + metres, 4);
            if (!WriteKeys(keys)) return null;
        }
        return key.Pos;
    }
}
