// Link.cs -- Enhanced VR Presence: the files this window shares with the game (Visceral RE8, native/src/puppet.h) and with
// the OpenXR Simulator. No other connection: the same route as the five poser apps.
//
//   <game>\reframework\data\visceral_re8\     (Village; for The Darkness, 2026-12-06: <game>\reframework\data\grip_zones\,
//                                              the folder its port already shares with the Grip Zones window: vr_evp_link.cpp)
//     evp.json          WRITTEN HERE, whole, twice a second and at every change: puppet, fly, lg, move, step, cmd, cmd_seq,
//                       and (2026-12-17, RE8-150) "show_spot": {"hand": "l" | "r", "spot": "<name>"} only while a spot is SHOWN.
//                       The mod lets go of everything 2 s after the last rewrite, so a closed or crashed window never
//                       leaves a puppet hand or a flying camera behind.
//     evp_state.json    READ HERE: written by the mod four times a second: the gun, the magazine, the hands, the camera.
//     tracks.json       WRITTEN HERE: the moves' key frames, per gun number (Tracks.cs); a move already there is never replaced.
//     magtune.json      WRITTEN HERE: the magazine in the hand and the spare, per gun number (MagTune.cs), whole, by a swap.
//   %LOCALAPPDATA%\OpenXR-Simulator\
//     head_pose_command.json   WRITTEN HERE: where the simulator's head is (the fly camera); the simulator takes the file away
//     runtime_status.json      READ HERE once: where the head is before the first flight
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;

class ZoneSeen {                       // a zone of the gun in hand as the mod measured it (evp_state.json "zones", b209)
    public string Id;                  // the Grip Zones window's row name: part (the slide), slide-left, mag, mag-hc, grip, well
    public double[] W;                 // its middle in the world
    public double R;                   // its size (metres)
    public bool Fitted;
    // 2027-01-01 (ZoneNodes.cs, a game part on the shared half): the nodes of its grip shape the game took (1 = a ball),
    // whether it has a grip animation zone, and the game's own word for the row ("" = none: the window's)
    public int Nodes = 1;
    public bool Anim;
    public string Label = "";
    // 2027-01-01 (ZonePicture.cs): where the row stands in the gun's axes, or on its part when it rides one (null = not told)
    public double[] At;
    public bool OnPart;
    // the hand's spot word on the row (the pose files' name for it) and whose hand goes there ("l" / "r"); "" = not told
    public string Spot = "", Side = "";
}

class PartMoveSeen {                   // a Grip zones row whose part has a move (evp_state.json "partmoves", RE8-140)
    public string Row, Move, Title;
    public string Spot;                // the hand's spot word on that row, when the game says it (The Darkness, 2026-12-22): the move's key pose files are named by it; null = not said
}

class GameState {
    public bool Alive;                 // the state file is fresh: the game is in play with the mod in
    public int Gun;
    public bool Puppet, Fly, Hands, Lg;
    public double Step;
    public int Steps, Mag, Dock;
    public double[] GunW, LHandW, CamW, HmdRoom;   // 7 numbers each (x y z, then the turn x y z w), or null
    public double[] RHandW, MagW;
    // 2026-12-18 (RE8-179 / RE8-182, the mod's fingerwall.cpp "handzones"): the zone spheres added on the hands: how many, the
    // picked one, whether the game placed it, its middle in the world and its bone's turn (x y z w) for the mouse's drag
    public int HzN, HzSel = -1;
    public bool HzSelOk;
    public double[] HzSelAt, HzSelQ;
    // 2026-12-19 (RE8-198, the mod's gunshapes.cpp "gunshapes"): the gun in hand's own collision shapes: its id (the file's key),
    // how many placed, the picked one and its joint's turn for the mouse's drag, the joints a shape may ride, every finger's gap
    public string GsGun = "", GsJoints = "";
    public int GsN, GsSel = -1;
    public bool GsSelOk;
    public double[] GsSelAt, GsSelQ, GsLmm, GsRmm;
    public int[] GsLwith, GsRwith;
    public string Zone = "";           // the zone the held hand is on (b209), "" = none
    // 2026-12-09 (Visceral RE8 b216): where each hand is and the pose file it took (handpose.h), and FIRE (fireclip.h)
    public string LSpot = "", RSpot = "", LPose = "", RPose = "";
    // 2026-12-17 (RE8-150): where each hand REALLY is while the app shows another spot on it ("lspot_at" / "rspot_at"; null =
    // the mod does not say, and then LSpot / RSpot are the shown spot while showing)
    public string LSpotAt, RSpotAt;
    // 2026-12-11 (the Hand poses tab): the gun's plain name (pose files are named by it); each hand's 15 finger joints as
    // drawn, x y z in degrees each (HandPoses.JOINTS order); null when the game could not read them
    public string GunName = "";
    // 2026-12-11 (docs/PORTING.md step 2): the tabs the game's part says it answers ("zones", "poses", "weapon", "holsters",
    // "timings", "freeze", "body", "collision", "game"); null = it does not say (Village's mod: every tab)
    public List<string> Tabs;
    public double[] LJoints, RJoints;
    // 2026-12-14 (RE8-140, the mod's partmove.h): the gun's moving part: its joint, how far it is pulled (0..1), who pulls
    // it ("app", "hand", "home", "none"), and the rows that have a move with the band's title for it
    public string PartJoint = "", PartBy = "";
    public bool PartOk;
    public double PartP;
    public List<PartMoveSeen> PartMoves = new List<PartMoveSeen>();
    public string FireState = "";      // "idle", "armed", "held", "slow" (b222: PLAY SLOW) ("" = a mod without FIRE)
    public int FireClip;
    public double FireFrames, FireFrame;
    public string FireBody = "";
    // 2026-12-17 (RE8-151 / RE8-152, the mod's magtune.h): the magazine-in-hand and spare shifts the game USED last: for which
    // gun (its number, "" = none used yet), whether it has magtune.json, how much of the hold counts (0 at the seat .. 1 out),
    // the two places in metres (the turns are not in the state file). MagTune false = a mod without the entry.
    public bool MagTune, MagTuneFile;
    public string MagTuneGun = "";
    public double MagTuneFade;
    public double[] MagTuneHold, MagTuneSpare;
    public System.Collections.Generic.List<ZoneSeen> Zones = new System.Collections.Generic.List<ZoneSeen>();
}

// 2026-12-06 (Tefa: "try to get the very basic functions to work with The Darkness with EVP app"): two games. Village is the
// whole app; The Darkness (our own port, darknessrecomp.exe) has the fly camera, the Grip zones tab on its three zones
// (front grip, slide, the well), saves per gun, the hotkeys and playing with FLY off; no puppet hand and no moves yet.
// 2026-12-17 (Tefa: "next up is Condemned 2, can you bring EVP to it", C2-003): a third game, our Condemned 2 port
// (condemned2recomp.exe): the fly camera and the Game tab first; its data folder is "evp" beside the program.
// 2026-12-22 (Tefa: "get EVP working in SH2", SH2-105): a fourth game, Silent Hill 2 with our VR mod (sh2vr.dll in the
// UEVR profile; program SHProto-Win64-Shipping.exe): the Game tab and Freeze first; its data folder is "evp" beside the program.
// 2026-12-22 (FO-022): Fallout (TTW VR, FalloutNV.exe). Its game part is our own xNVSE add-on (it-never-gets-old-vr evp/); the shared
// folder is Documents\My Games\FalloutNV\EVP, because Mod Organizer shows the game a pretend Data folder the app cannot see.
// 2026-12-22 (ASH-066, Tefa: "is it possible to port EVP over to Ashes as well?"): Ashes 2063 on our own GZDoom VR engine
// (gzdoomvr.exe; the game part is in the engine itself, evp_link.h): the fly camera and Freeze first; its data folder is
// "evp" beside the program, made by the engine at its start.
// 2027-01-01 (RE8-371, Games.cs): Shared = a game whose part is built on the shared game half and announced itself; nothing
// about it is written into this app: its folder, name and tabs come from its own files.
enum GameKind { Village, Darkness, Condemned2, SilentHill2, Fallout, Ashes, Shared }

partial class Link {
    public const double STALE_SEC = 3.0;
    public string GameFolder { get; private set; }
    public GameKind Kind { get; private set; }
    public static GameKind Current = GameKind.Village;   // the game in use, for the static helpers (Zones, Setup)
    public static string CurrentFolder;                 // its folder (the robot's stick file for The Darkness, Input.cs)
    public string GameName { get { return Kind == GameKind.Shared && Shared != null ? Shared.Name : Kind == GameKind.Darkness ? "The Darkness" : Kind == GameKind.Condemned2 ? "Condemned 2" : Kind == GameKind.SilentHill2 ? "Silent Hill 2" : Kind == GameKind.Fallout ? "Fallout" : Kind == GameKind.Ashes ? "Ashes 2063" : "Village"; } }
    public static string FalloutDataDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "FalloutNV", "EVP"); } }
    public string DataDir { get { return GameFolder == null ? null : Kind == GameKind.Shared ? GameFolder : Kind == GameKind.Fallout ? FalloutDataDir : (Kind == GameKind.Condemned2 || Kind == GameKind.SilentHill2 || Kind == GameKind.Ashes) ? Path.Combine(GameFolder, "evp")
                                                                : Kind == GameKind.Darkness ? Path.Combine(GameFolder, "reframework", "data", "grip_zones")
                                                                                                : Path.Combine(GameFolder, "reframework", "data", "visceral_re8"); } }
    public static string SimDir { get { string named = Environment.GetEnvironmentVariable("EVP_SIM_DIR"); /* 2026-12-26: a test on a stand-in folder names its own */ return !string.IsNullOrEmpty(named) ? named : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OpenXR-Simulator"); } }

    // what the window says to the mod
    public bool Puppet, Fly, Lg;
    public string Move = "", Cmd = "", Zone = "";   // Zone: step 2c, the held hand on that grip zone (puppet.h "zone")
    public int Step, CmdSeq;
    // 2026-12-09 (RE8-110, the mod's fireclip.h): FIRE arms the next shot (a new FireSeq arms again), FireFrame is held
    public bool Fire;
    public int FireSeq;
    public double FireFrame;
    public double FireSlow;              // 2026-12-11: PLAY SLOW in percent; 0 = the next shot is held, not slowed
    // 2026-12-17 (RE8-150, the mod's puppet.h show_spot): the Hand poses tab SHOWS a spot: that hand ("l" / "r") takes that
    // spot's pose wherever it is, while this window keeps saying so. "" = none (the hand follows where it is: FOLLOW THE HAND).
    public string ShowHand = "", ShowSpot = "";
    // 2026-12-17 (RE8-153, HAND APPROACH): the side the app's hand comes into the zone from, in the gun's own axes (puppet.cpp
    // "near_dir"); written only while the move is an approach ("near-<row>"); null = the mod's own: from the gun's left
    public double[] NearDir;
    public void Show(string hand, string spot) {
        lock (sayLock) { if (string.IsNullOrEmpty(hand) || string.IsNullOrEmpty(spot)) { ShowHand = ""; ShowSpot = ""; } else { ShowHand = hand; ShowSpot = spot; } }
        Say();
    }

    public void Use(string folder) {
        GameFolder = folder;
        Shared = LooksLikeShared(folder) ? AnnouncedAt(folder) : null;
        Kind = Shared != null ? GameKind.Shared : LooksLikeDarkness(folder) ? GameKind.Darkness : LooksLikeCondemned2(folder) ? GameKind.Condemned2 : LooksLikeSilentHill2(folder) ? GameKind.SilentHill2 : LooksLikeFallout(folder) ? GameKind.Fallout : LooksLikeAshes(folder) ? GameKind.Ashes : GameKind.Village;
        Current = Kind;
        CurrentFolder = folder;
    }

    public static bool LooksLikeVillage(string folder) {
        return folder != null && File.Exists(Path.Combine(folder, "re8.exe")) && Directory.Exists(Path.Combine(folder, "reframework"));
    }
    public static bool LooksLikeDarkness(string folder) { return folder != null && File.Exists(Path.Combine(folder, "darknessrecomp.exe")); }
    public static bool LooksLikeCondemned2(string folder) { return folder != null && File.Exists(Path.Combine(folder, "condemned2recomp.exe")); }
    public static bool LooksLikeSilentHill2(string folder) { return folder != null && File.Exists(Path.Combine(folder, "SHProto-Win64-Shipping.exe")); }
    public static bool LooksLikeFallout(string folder) { return folder != null && File.Exists(Path.Combine(folder, "FalloutNV.exe")); }
    public static bool LooksLikeAshes(string folder) { return folder != null && File.Exists(Path.Combine(folder, "gzdoomvr.exe")); }
    public static bool LooksLikeGame(string folder) { return LooksLikeShared(folder) || LooksLikeVillage(folder) || LooksLikeDarkness(folder) || LooksLikeCondemned2(folder) || LooksLikeSilentHill2(folder) || LooksLikeFallout(folder) || LooksLikeAshes(folder); }

    // a game running now (Village or The Darkness), else null
    public static string FindRunning() {
        foreach (string name in BUILT_IN)
            foreach (var p in Process.GetProcessesByName(name)) {
                try { string d = Path.GetDirectoryName(p.MainModule.FileName); if (LooksLikeGame(d)) return d; } catch (Exception) { }
            }
        return FindRunningShared();   // 2027-01-01: then a running game that announced itself (Games.cs)
    }
    // the running game first, then Village where Steam keeps it
    public static string FindGame() { return FindRunning() ?? FindVillage(); }

    // the running game first, then Steam's usual places on every drive
    public static string FindVillage() {
        foreach (var p in Process.GetProcessesByName("re8")) {
            try { string d = Path.GetDirectoryName(p.MainModule.FileName); if (LooksLikeVillage(d)) return d; } catch (Exception) { }
        }
        const string TAIL = @"steamapps\common\Resident Evil Village BIOHAZARD VILLAGE";
        foreach (var drive in DriveInfo.GetDrives()) {
            if (drive.DriveType != DriveType.Fixed) continue;
            foreach (string head in new[] { "Steam", "SteamLibrary", @"Program Files (x86)\Steam", @"Games\Steam" }) {
                string d = Path.Combine(drive.Name, head, TAIL);
                if (LooksLikeVillage(d)) return d;
            }
        }
        return null;
    }

    // a file written whole to a side file and swapped in, so the reader never sees half of it
    static bool Swap(string path, string text) {
        string side = path + ".evp-new";
        try {
            File.WriteAllText(side, text);
            for (int i = 0; i < 40; i++) {
                try {
                    if (File.Exists(path)) File.Replace(side, path, null); else File.Move(side, path);
                    return true;
                } catch (IOException) { Thread.Sleep(3); } catch (UnauthorizedAccessException) { Thread.Sleep(3); }
            }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return false;
    }

    // evp.json is written IN PLACE by THE BEAT (its own thread), never by the window's thread: every 30 ms when something
    // changed, and every 400 ms regardless ("still here"). 2026-12-05 late, Tefa's first two tries: the file was swapped in
    // whole from the window's thread at every slider step; the swaps failed or stalled under the drag, the mod took the app
    // for gone (over 2 s without a rewrite) and seated the magazine, and the slider stuttered. The mod reads a half-written
    // file as "not yet" and looks again 50 ms later, so no swap is needed.
    readonly object sayLock = new object();
    DateTime lastSay = DateTime.MinValue;
    volatile bool dirty;
    public double WorstGapSec;          // the longest wait between two rewrites since the start
    public int Fails;                   // rewrites that could not be done (the file was held by someone)
    public void Say() { dirty = true; }
    void SayNow() {
        lock (sayLock) {
            if (DataDir == null || !Directory.Exists(DataDir)) return;
            dirty = false;
            var d = new Dictionary<string, object> {
                {"puppet", Puppet}, {"fly", Fly}, {"lg", Lg}, {"move", Move}, {"zone", Zone}, {"step", (double)Step}, {"cmd", Cmd}, {"cmd_seq", (double)CmdSeq},
                {"fire", Fire}, {"fire_seq", (double)FireSeq}, {"fire_frame", FireFrame}, {"fire_slow", FireSlow},
            };
            if (ApproachMath.IsApproach(Move) && NearDir != null && NearDir.Length >= 3) d["near_dir"] = new List<object> { NearDir[0], NearDir[1], NearDir[2] };
            if (ShowHand != "" && ShowSpot != "") d["show_spot"] = new Dictionary<string, object> { {"hand", ShowHand}, {"spot", ShowSpot} };
            byte[] bytes = new System.Text.UTF8Encoding(false).GetBytes(Json.Write(d));
            bool ok = false;
            for (int i = 0; i < 5 && !ok; i++) {
                try {
                    using (var f = new FileStream(Path.Combine(DataDir, "evp.json"), FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
                        f.Write(bytes, 0, bytes.Length);
                    ok = true;
                } catch (IOException) { Thread.Sleep(2); } catch (UnauthorizedAccessException) { Thread.Sleep(2); }
            }
            if (!ok) { Fails++; dirty = true; return; }
            var now = DateTime.UtcNow;
            if (lastSay != DateTime.MinValue) WorstGapSec = Math.Max(WorstGapSec, (now - lastSay).TotalSeconds);
            lastSay = now;
        }
    }
    public void SayAndWait() { SayNow(); }          // closing down: the last word must be out before the window goes
    public const int BEAT_MS = 30, STILL_HERE_MS = 400;
    Timer beat;
    public void StartBeat() {
        if (beat != null) return;
        beat = new Timer(o => { try { if (dirty || (DateTime.UtcNow - lastSay).TotalMilliseconds >= STILL_HERE_MS) SayNow(); } catch (Exception) { } }, null, 0, BEAT_MS);
    }
    public void StopBeat() { if (beat != null) { var done = new ManualResetEvent(false); beat.Dispose(done); done.WaitOne(1000); beat = null; } }

    public void Command(string cmd) { lock (sayLock) { Cmd = cmd; CmdSeq++; } Say(); }

    static double[] Many(object v, int n) {
        var a = Json.Arr(v);
        if (a == null || a.Count < n) return null;
        var r = new double[n];
        for (int i = 0; i < n; i++) r[i] = Json.Num(a[i], 0);
        return r;
    }
    static double[] Seven(object v) {
        var a = Json.Arr(v);
        if (a == null || a.Count < 7) return null;
        var r = new double[7];
        for (int i = 0; i < 7; i++) r[i] = Json.Num(a[i], double.NaN);
        return r;
    }

    public GameState Read() {
        var s = new GameState();
        if (DataDir == null) return s;
        string path = Path.Combine(DataDir, "evp_state.json");
        try {
            if (!File.Exists(path) || (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalSeconds > STALE_SEC) return s;
            var d = Json.Obj(Json.Parse(File.ReadAllText(path)));
            if (d == null) return s;
            Func<string, object> get = k => { object v; return d.TryGetValue(k, out v) ? v : null; };
            s.Alive = true;
            s.Gun = (int)Json.Num(get("gun"), 0);
            s.Puppet = Json.Bool(get("puppet")); s.Fly = Json.Bool(get("fly")); s.Hands = Json.Bool(get("hands")); s.Lg = Json.Bool(get("lg"));
            s.Step = Json.Num(get("step"), 0); s.Steps = (int)Json.Num(get("steps"), 0);
            s.Mag = (int)Json.Num(get("mag"), 0); s.Dock = (int)Json.Num(get("dock"), 0);
            s.GunW = Seven(get("gun_w")); s.LHandW = Seven(get("lhand_w")); s.CamW = Seven(get("cam_w")); s.HmdRoom = Seven(get("hmd_room"));
            s.RHandW = Seven(get("rhand_w")); s.MagW = Seven(get("mag_w"));
            s.Zone = Json.Str(get("zone")) ?? "";
            s.LSpot = Json.Str(get("lspot")) ?? ""; s.RSpot = Json.Str(get("rspot")) ?? "";
            s.LPose = Json.Str(get("lpose")) ?? ""; s.RPose = Json.Str(get("rpose")) ?? "";
            s.LSpotAt = get("lspot_at") as string; s.RSpotAt = get("rspot_at") as string;
            s.GunName = Json.Str(get("gunname")) ?? "";
            var tl = Json.Arr(get("tabs"));
            if (tl != null) { s.Tabs = new List<string>(); foreach (var t in tl) if (t is string) s.Tabs.Add((string)t); }
            s.LJoints = Many(get("lj"), 45); s.RJoints = Many(get("rj"), 45);
            var fire = Json.Obj(get("fire"));
            if (fire != null) {
                object fv;
                s.FireState = fire.TryGetValue("state", out fv) ? (Json.Str(fv) ?? "") : "";
                s.FireClip = fire.TryGetValue("clip", out fv) ? (int)Json.Num(fv, 0) : 0;
                s.FireFrames = fire.TryGetValue("frames", out fv) ? Json.Num(fv, 0) : 0;
                s.FireFrame = fire.TryGetValue("frame", out fv) ? Json.Num(fv, 0) : 0;
                s.FireBody = fire.TryGetValue("body", out fv) ? (Json.Str(fv) ?? "") : "";
            }
            var mt = Json.Obj(get("magtune"));
            if (mt != null) {
                object mv;
                s.MagTune = true;
                s.MagTuneGun = mt.TryGetValue("gun", out mv) ? (Json.Str(mv) ?? "") : "";
                s.MagTuneFile = mt.TryGetValue("file", out mv) && Json.Bool(mv);
                s.MagTuneFade = mt.TryGetValue("fade", out mv) ? Json.Num(mv, 0) : 0;
                s.MagTuneHold = mt.TryGetValue("hold", out mv) ? Many(mv, 3) : null;
                s.MagTuneSpare = mt.TryGetValue("spare", out mv) ? Many(mv, 3) : null;
            }
            var hz = Json.Obj(get("handzones"));
            if (hz != null) {
                object hv;
                s.HzN = hz.TryGetValue("n", out hv) ? (int)Json.Num(hv, 0) : 0;
                s.HzSel = hz.TryGetValue("sel", out hv) ? (int)Json.Num(hv, -1) : -1;
                s.HzSelOk = hz.TryGetValue("sel_ok", out hv) && Json.Bool(hv);
                s.HzSelAt = hz.TryGetValue("sel_at", out hv) ? Many(hv, 3) : null;
                s.HzSelQ = hz.TryGetValue("sel_q", out hv) ? Many(hv, 4) : null;
            }
            var gs = Json.Obj(get("gunshapes"));
            if (gs != null) {
                object gv;
                s.GsGun = gs.TryGetValue("gun", out gv) ? (Json.Str(gv) ?? "") : "";
                s.GsJoints = gs.TryGetValue("joints", out gv) ? (Json.Str(gv) ?? "") : "";
                s.GsN = gs.TryGetValue("n", out gv) ? (int)Json.Num(gv, 0) : 0;
                s.GsSel = gs.TryGetValue("sel", out gv) ? (int)Json.Num(gv, -1) : -1;
                s.GsSelOk = gs.TryGetValue("sel_ok", out gv) && Json.Bool(gv);
                s.GsSelAt = gs.TryGetValue("sel_at", out gv) ? Many(gv, 3) : null;
                s.GsSelQ = gs.TryGetValue("sel_q", out gv) ? Many(gv, 4) : null;
                s.GsLmm = gs.TryGetValue("l_mm", out gv) ? Many(gv, 5) : null;
                s.GsRmm = gs.TryGetValue("r_mm", out gv) ? Many(gv, 5) : null;
                var lw = gs.TryGetValue("l_with", out gv) ? Many(gv, 5) : null;
                var rw = gs.TryGetValue("r_with", out gv) ? Many(gv, 5) : null;
                s.GsLwith = lw == null ? null : Array.ConvertAll(lw, x => (int)x);
                s.GsRwith = rw == null ? null : Array.ConvertAll(rw, x => (int)x);
            }
            var part = Json.Obj(get("part"));
            if (part != null) {
                object pv;
                s.PartJoint = part.TryGetValue("joint", out pv) ? (Json.Str(pv) ?? "") : "";
                s.PartOk = part.TryGetValue("ok", out pv) && Json.Bool(pv);
                s.PartP = part.TryGetValue("p", out pv) ? Json.Num(pv, 0) : 0;
                s.PartBy = part.TryGetValue("by", out pv) ? (Json.Str(pv) ?? "") : "";
            }
            var pml = Json.Arr(get("partmoves"));
            if (pml != null) foreach (var o in pml) {
                var m = Json.Obj(o);
                object row, mv, ti, sp;
                if (m == null || !m.TryGetValue("row", out row) || !m.TryGetValue("move", out mv) || Json.Str(row) == null || Json.Str(mv) == null) continue;
                s.PartMoves.Add(new PartMoveSeen { Row = Json.Str(row), Move = Json.Str(mv), Title = m.TryGetValue("title", out ti) ? (Json.Str(ti) ?? "Part move") : "Part move",
                                                   Spot = m.TryGetValue("spot", out sp) ? Json.Str(sp) : null });
            }
            var zl = Json.Arr(get("zones"));
            if (zl != null) foreach (var o in zl) {
                var z = Json.Obj(o);
                if (z == null) continue;
                object id, w, r, f, nn, an, lb, atv, op, spv, sdv;
                var atl = z.TryGetValue("at", out atv) ? Json.Arr(atv) : null;
                var ww = z.TryGetValue("w", out w) ? Json.Arr(w) : null;
                if (!z.TryGetValue("id", out id) || Json.Str(id) == null || ww == null || ww.Count < 3) continue;
                s.Zones.Add(new ZoneSeen { Id = Json.Str(id), W = new[] { Json.Num(ww[0], 0), Json.Num(ww[1], 0), Json.Num(ww[2], 0) },
                                           R = z.TryGetValue("r", out r) ? Json.Num(r, 0.1) : 0.1, Fitted = !z.TryGetValue("fitted", out f) || Json.Bool(f),
                                           Nodes = z.TryGetValue("nodes", out nn) ? (int)Json.Num(nn, 1) : 1, Anim = z.TryGetValue("anim", out an) && Json.Bool(an),
                                           Label = z.TryGetValue("label", out lb) ? (Json.Str(lb) ?? "") : "",
                                           At = atl != null && atl.Count >= 3 ? new[] { Json.Num(atl[0], 0), Json.Num(atl[1], 0), Json.Num(atl[2], 0) } : null, OnPart = z.TryGetValue("onpart", out op) && Json.Bool(op),
                                           Spot = z.TryGetValue("spot", out spv) ? (Json.Str(spv) ?? "") : "", Side = z.TryGetValue("side", out sdv) ? (Json.Str(sdv) ?? "") : "" });
            }
        } catch (IOException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { }
        return s;
    }

    // tracks.json: add the LEMI's magazine insert when the file has none (Tefa tunes it later; nothing there is overwritten)
    public const int STEPS = 60;
    public void EnsureTracks() {
        if (Kind != GameKind.Village || DataDir == null || !Directory.Exists(DataDir)) return;   // The Darkness has no moves yet
        string path = Path.Combine(DataDir, "tracks.json");
        Dictionary<string, object> all = null;
        try { if (File.Exists(path)) all = Json.Obj(Json.Parse(File.ReadAllText(path))); } catch (IOException) { } catch (FormatException) { }
        if (all == null) all = new Dictionary<string, object>();
        object g;
        var gun = all.TryGetValue("3046", out g) ? Json.Obj(g) : null;
        if (gun == null) { gun = new Dictionary<string, object>(); all["3046"] = gun; }
        if (gun.ContainsKey("mag-insert")) return;
        // the magazine's place from its seat, metres, in the gun's own axes: first frame = at the mouth of the well (straight
        // down the grip: the direction of the LEMI's "well" zone in zones.json, one magazine length), last frame = seated
        gun["mag-insert"] = new Dictionary<string, object> {
            {"steps", (double)STEPS},
            {"start", new List<object> { -0.001, -0.115, -0.023 }},
            {"end", new List<object> { 0.0, 0.0, 0.0 }},
        };
        Swap(path, Json.Write(all));
    }

    // the keys of a track (KEY HERE, REMOVE KEY, tuning any key): Tracks.cs

    // ---- the simulator's head -------------------------------------------------------------------------------------------
    public static void Head(double x, double y, double z, double yawDeg, double pitchDeg) {
        var inv = CultureInfo.InvariantCulture;
        string text = string.Format(inv, "{{\"x\": {0:0.#####}, \"y\": {1:0.#####}, \"z\": {2:0.#####}, \"yaw\": {3:0.######}, \"pitch\": {4:0.######}, \"roll\": 0.0}}",
                                    x, y, z, yawDeg * Math.PI / 180.0, pitchDeg * Math.PI / 180.0);
        try { Directory.CreateDirectory(SimDir); } catch (IOException) { }
        Swap(Path.Combine(SimDir, "head_pose_command.json"), text);
    }

    // where the simulator's head is now: x y z, yaw and pitch in degrees; null when it does not say
    public static double[] HeadNow() {
        try {
            var d = Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(SimDir, "runtime_status.json"))));
            var h = Json.Obj(d["head_tracking"]);
            var p = Json.Obj(h["position"]);
            return new[] { Json.Num(p["x"], 0), Json.Num(p["y"], 1.7), Json.Num(p["z"], 0), Json.Num(h["yaw"], 0) * 180.0 / Math.PI, Json.Num(h["pitch"], 0) * 180.0 / Math.PI };
        } catch (Exception) { return null; }
    }
}
