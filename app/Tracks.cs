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
    public double[] Rot;           // 2026-12-14 (RE8-140): degrees about the gun's x y z (a part move's hand); null = none
    public TrackKey(int at, double[] pos, double[] rot = null) { At = at; Pos = pos; Rot = rot; }
    public double[] RotOrZero { get { return Rot ?? new double[3]; } }
}

partial class Link {
    public const string GUN = "3046", MOVE = "mag-insert";
    // 2026-12-14 (RE8-140): THE MOVE IN USE. Every key call below works on this gun's this move: the LEMI's magazine insert
    // until a part's move is started (MainWindow.StartPartMove), and again after it.
    public string TrackGun = GUN, TrackMove = MOVE;
    public bool MagTrack { get { return TrackMove == MOVE; } }
    public void UseMagTrack() { TrackGun = GUN; TrackMove = MOVE; }
    // a part's move for a gun, made when the file has none: 60 steps, a key at each end, the hand riding the part rigidly
    public bool EnsureMove(string gun, string move) {
        string path = TracksPath;
        if (path == null || !Directory.Exists(DataDir)) return false;
        var all = ReadTracks(path) ?? new Dictionary<string, object>();
        object g;
        var entry = all.TryGetValue(gun, out g) ? Json.Obj(g) : null;
        if (entry == null) { entry = new Dictionary<string, object>(); all[gun] = entry; }
        if (entry.ContainsKey(move)) return true;
        Func<double, object> key = at => new Dictionary<string, object> { { "at", at }, { "pos", new List<object> { 0.0, 0.0, 0.0 } } };
        entry[move] = new Dictionary<string, object> { { "steps", (double)STEPS }, { "keys", new List<object> { key(0), key(STEPS) } } };
        return Swap(path, Json.Write(all));
    }

    Dictionary<string, object> ReadTracks(string path) {
        try { if (File.Exists(path)) return Json.Obj(Json.Parse(File.ReadAllText(path))); } catch (IOException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { }
        return null;
    }
    Dictionary<string, object> MoveOf(Dictionary<string, object> all) {
        object g, m;
        var gun = all != null && all.TryGetValue(TrackGun, out g) ? Json.Obj(g) : null;
        return gun != null && gun.TryGetValue(TrackMove, out m) ? Json.Obj(m) : null;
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
                object at, pos, rot;
                int a = k.TryGetValue("at", out at) ? (int)Math.Round(Json.Num(at, -1)) : -1;
                var p = k.TryGetValue("pos", out pos) ? Three(pos) : null;
                if (a < 0 || a > STEPS || p == null || keys.Any(x => x.At == a)) continue;
                keys.Add(new TrackKey(a, p, k.TryGetValue("rot", out rot) ? Three(rot) : null));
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

    // the hand's turn at a frame, degrees: straight between the two keys either side (small turns: the mod's own blend
    // goes the shortest way, the same within a hundredth of a degree for the few degrees a hand is turned)
    public static double[] RotAt(List<TrackKey> keys, int step) {
        if (step <= keys[0].At) return (double[])keys[0].RotOrZero.Clone();
        for (int i = 1; i < keys.Count; i++) {
            if (step > keys[i].At) continue;
            var a = keys[i - 1].RotOrZero; var b = keys[i].RotOrZero;
            double k = (step - keys[i - 1].At) / (double)(keys[i].At - keys[i - 1].At);
            return new[] { a[0] + (b[0] - a[0]) * k, a[1] + (b[1] - a[1]) * k, a[2] + (b[2] - a[2]) * k };
        }
        return (double[])keys[keys.Count - 1].RotOrZero.Clone();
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
        move["keys"] = keys.Select(k => {
            var d = new Dictionary<string, object> { { "at", (double)k.At }, { "pos", list(k.Pos) } };
            if (k.Rot != null && k.Rot.Any(v => Math.Abs(v) > 1e-9)) d["rot"] = new List<object> { Math.Round(k.Rot[0], 2), Math.Round(k.Rot[1], 2), Math.Round(k.Rot[2], 2) };
            return (object)d;
        }).ToList();
        if (MagTrack) {   // (a part's move never had the step-1 form)
            move["start"] = list(keys[0].Pos);
            move["end"] = list(keys[keys.Count - 1].Pos);
        }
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
        keys.Add(new TrackKey(step, At(keys, step), MagTrack ? null : RotAt(keys, step)));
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
    // 2026-12-17 (RE8-153): an approach's key at frame 0 (the zone's edge) is LOCKED at zero: a hand crossing the edge never jumps
    public bool Frame0Locked(int step) { return step == 0 && ApproachMath.IsApproach(TrackMove); }
    public double[] NudgeKey(int step, int axis, double metres) {
        if (Frame0Locked(step)) return null;
        var keys = Keys();
        var key = keys == null ? null : keys.FirstOrDefault(k => k.At == step);
        if (key == null) return null;
        if (metres != 0 && axis >= 0 && axis < 3) {
            key.Pos[axis] = Math.Round(key.Pos[axis] + metres, 4);
            if (!WriteKeys(keys)) return null;
        }
        return key.Pos;
    }

    // 2026-12-16 (RE8-154, the hand band): ONE number of a frame SET: which 0-2 the place (metres, the gun's own x y z),
    // 3-5 the turn (degrees; a part's move only). A frame that is no key becomes one first, at the place and turn drawn
    // there, so only the number asked for changes. Returns the frame's six numbers as the FILE has them afterwards
    // (null = not written).
    public double[] SetKeyValue(int step, int which, double value) {
        if (Frame0Locked(step)) return null;
        var keys = Keys();
        if (keys == null || which < 0 || which > 5 || step < 0 || step > STEPS || (which >= 3 && MagTrack)) return null;
        var key = keys.FirstOrDefault(k => k.At == step);
        if (key == null) { key = new TrackKey(step, At(keys, step), MagTrack ? null : RotAt(keys, step)); keys.Add(key); }
        if (which < 3) key.Pos[which] = Math.Round(value, 4);
        else {
            if (key.Rot == null) key.Rot = new double[3];
            key.Rot[which - 3] = Math.Round(Math.Max(-180, Math.Min(180, value)), 2);
        }
        return WriteKeys(keys) ? KeyValues(step) : null;
    }
    // a frame's six numbers as the file has them now (between keys: what is drawn there); null = no move
    public double[] KeyValues(int step) {
        var keys = Keys();
        if (keys == null) return null;
        double[] p = At(keys, step), r = RotAt(keys, step);
        return new[] { p[0], p[1], p[2], r[0], r[1], r[2] };
    }

    // 2026-12-14 (RE8-140): the key the slider stands on, TURNED by degrees about one of the gun's own axes (0 x: tilt,
    // 1 y: turn, 2 z: roll). A part's move only. Returns the key's three turns (null = not a key, or no file).
    public double[] TurnKey(int step, int axis, double degrees) {
        if (Frame0Locked(step)) return null;
        var keys = Keys();
        var key = keys == null ? null : keys.FirstOrDefault(k => k.At == step);
        if (key == null || MagTrack) return null;
        if (key.Rot == null) key.Rot = new double[3];
        if (degrees != 0 && axis >= 0 && axis < 3) {
            key.Rot[axis] = Math.Round(Math.Max(-180, Math.Min(180, key.Rot[axis] + degrees)), 2);
            if (!WriteKeys(keys)) return null;
        }
        return key.Rot;
    }
}
