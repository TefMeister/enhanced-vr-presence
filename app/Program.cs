// Program.cs -- Enhanced VR Presence (Tefa's name, 2026-12-05): ONE desktop app for the fine work that cannot be done
// well in the headset. Step 1, the proof: the fly camera, puppet mode and one move on a slider (MainWindow.cs).
// Design: visceral-re8-vr modding-notes/2026-12-05-enhanced-vr-presence-design.md. The five poser apps are not touched.
//
//   EnhancedVRPresence.exe                   the window
//   EnhancedVRPresence.exe --game <folder>   use this game folder instead of looking for Village
//   EnhancedVRPresence.exe --quiet           open without taking the keyboard from the window in front
//   EnhancedVRPresence.exe --selftest <folder>   no window: the file rules in a stand-in game folder, prints PASS / FAIL
//   EnhancedVRPresence.exe <file>.evpsetup  the window, with that setup loaded (Setup.cs); what a double click on one does
// ONE copy at a time (2026-12-06: two copies were found running, both writing evp.json): a second start hands its setup
// file (or just "show yourself") to the running copy through Handoff and ends.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

static class Program {
    [STAThread]
    static int Main(string[] args) {
        string gameArg = null, setupArg = null;
        bool quiet = false;
        for (int i = 0; i < args.Length; i++) {
            if (args[i] == "--game" && i + 1 < args.Length) gameArg = args[++i];
            else if (args[i] == "--quiet") quiet = true;
            else if (args[i] == "--setups" && i + 1 < args.Length) Setup.RootOverride = Path.Combine(args[++i], "setups");
            else if (args[i] == "--selftest" && i + 1 < args.Length) return SelfTest(args[++i]) ? 0 : 1;
            else if (args[i] == "--testhook" && i + 1 < args.Length) TestHook.Begin(args[++i]);   // 2026-12-26: a test script reads and presses the controls (TestHook.cs)
            else if (args[i].EndsWith(Setup.EXT, StringComparison.OrdinalIgnoreCase)) setupArg = Path.GetFullPath(args[i]);
        }
        bool first;
        using (var one = new System.Threading.Mutex(true, "EnhancedVRPresence.OneCopy", out first)) {
            if (!first) { Handoff.Send(setupArg ?? Handoff.SHOW); return 0; }
            StartLog.Begin(args);   // 2026-12-20 (F-483): the start-up diary, evp_start.log beside the exe
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainWindow(gameArg, quiet, setupArg));
        }
        return 0;
    }

    // the file rules the mod depends on, in a stand-in game folder (never the real one), and the fly camera's sums
    static bool SelfTest(string folder) {
        bool ok = true;
        Action<bool, string> check = (c, what) => { Console.WriteLine((c ? "PASS " : "FAIL ") + what); if (!c) ok = false; };
        string data = Path.Combine(folder, "reframework", "data", "visceral_re8");
        Directory.CreateDirectory(data);
        File.WriteAllText(Path.Combine(folder, "re8.exe"), "stand-in");
        foreach (string f in new[] { "evp.json", "tracks.json", "evp_state.json" }) File.Delete(Path.Combine(data, f));
        var link = new Link();
        link.Use(folder);
        check(Link.LooksLikeVillage(folder), "the stand-in folder counts as the game");

        link.EnsureTracks();
        var tracks = Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(data, "tracks.json"))));
        var move = Json.Obj(Json.Obj(tracks["3046"])["mag-insert"]);
        check(Json.Num(move["steps"], 0) == 60, "a missing tracks.json gets the LEMI's magazine insert, 60 steps");
        check(Json.Num(Json.Arr(move["end"])[1], 9) == 0.0 && Json.Num(Json.Arr(move["start"])[1], 0) < -0.05, "its first frame is below the seat, its last frame the seat");
        File.WriteAllText(Path.Combine(data, "tracks.json"), "{\"3046\":{\"mag-insert\":{\"steps\":60,\"start\":[0,-0.2,0],\"end\":[0,0,0]}},\"3040\":{\"x\":1}}");
        link.EnsureTracks();
        string kept = File.ReadAllText(Path.Combine(data, "tracks.json"));
        check(kept.Contains("-0.2") && kept.Contains("3040"), "a track that is there already is never written over");

        // step 2b: key frames (plan 2026-12-06b, D5)
        var keys = link.Keys();
        check(keys != null && keys.Count == 2 && keys[0].At == 0 && keys[1].At == 60 && keys[0].Pos[1] == -0.2, "a step-1 file (start / end) is read as keys at 0 and 60");
        check(!link.RemoveKey(0) && !link.RemoveKey(60), "the first and the last key cannot be removed");
        check(link.AddKey(20), "KEY HERE on frame 20");
        keys = link.Keys();
        check(keys.Count == 3 && keys[1].At == 20 && Math.Abs(keys[1].Pos[1] - (-0.2 * 40 / 60.0)) < 1e-4, "the new key sits where the magazine already was (nothing jumps)");
        check(!link.AddKey(20), "a frame that is a key already is not keyed twice");
        var moved = link.NudgeKey(20, 0, 0.012);
        check(moved != null && Math.Abs(moved[0] - 0.012) < 1e-9, "a key in the middle can be tuned");
        keys = link.Keys();
        var mid = Link.At(keys, 10);
        check(Math.Abs(mid[0] - 0.006) < 1e-6 && Math.Abs(mid[1] - (-0.2 + (-0.1333 + 0.2) * 0.5)) < 1e-3, "between keys the move runs straight (frame 10 half way from key 0 to key 20)");
        check(Math.Abs(Link.At(keys, 40)[0] - 0.006) < 1e-6, "and on from key 20 to the seat (frame 40 half way)");
        check(link.NudgeKey(30, 0, 0.001) == null, "a frame that is not a key cannot be tuned");
        var file = Json.Obj(Json.Obj(Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(data, "tracks.json"))))["3046"])["mag-insert"]);
        check(Json.Num(Json.Arr(file["start"])[1], 0) == -0.2 && Json.Num(Json.Arr(file["end"])[1], 9) == 0.0 && Json.Arr(file["keys"]).Count == 3,
              "the file has the keys AND start / end the same as the ends (a build before b208 still runs it)");
        check(File.ReadAllText(Path.Combine(data, "tracks.json")).Contains("3040"), "the other guns in tracks.json are kept");
        check(link.RemoveKey(20) && link.Keys().Count == 2, "REMOVE KEY on frame 20");

        // FINISH FROM HERE (2026-12-06): the move's finish mark
        check(link.Finish() == -1, "no finish mark at first");
        check(link.SetFinish(24) && link.Finish() == 24, "FINISH FROM HERE on frame 24");
        link.AddKey(30);
        check(link.Finish() == 24, "making a key keeps the finish mark");
        link.RemoveKey(30);
        check(link.SetFinish(0) && link.Finish() == -1 && link.SetFinish(60) && link.Finish() == -1, "never on the first or the last frame");
        link.SetFinish(24);
        check(link.SetFinish(-1) && link.Finish() == -1, "REMOVE FLAG takes it away");

        // RE8-140 (2026-12-14): a PART's move (the slide's "rack"): its own keys, the hand's place and turn on the part
        string magBefore = Json.Write(Json.Obj(Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(data, "tracks.json"))))["3046"])["mag-insert"]);
        link.TrackGun = "3046"; link.TrackMove = "rack";
        check(link.Keys() == null, "a part's move that is not in the file has no keys");
        check(link.EnsureMove("3046", "rack"), "HAND ON on the slide makes its move");
        var pk = link.Keys();
        check(pk != null && pk.Count == 2 && pk[0].At == 0 && pk[1].At == 60 && pk[1].Pos[0] == 0 && pk[1].Pos[2] == 0, "a new part move: a key at rest and one fully pulled, the hand riding the part rigidly");
        check(link.AddKey(30) && link.NudgeKey(30, 2, -0.004) != null, "KEY HERE half way, the hand moved 4 mm back on the part");
        var tk = link.TurnKey(30, 2, 10);
        check(tk != null && tk[2] == 10 && tk[0] == 0, "and rolled 10 degrees there");
        check(link.TurnKey(15, 2, 1) == null, "a frame that is not a key cannot be turned");
        pk = link.Keys();
        check(Math.Abs(Link.RotAt(pk, 15)[2] - 5) < 1e-9 && Math.Abs(Link.At(pk, 15)[2] + 0.002) < 1e-9, "between keys the hand's place and turn run evenly (frame 15: half of both)");
        check(link.AddKey(45) && Math.Abs(link.Keys()[2].RotOrZero[2] - 5) < 1e-9, "a new key takes the turn the hand already has there (nothing jumps)");
        var rackFile = Json.Obj(Json.Obj(Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(data, "tracks.json"))))["3046"])["rack"]);
        check(!rackFile.ContainsKey("start") && Json.Arr(rackFile["keys"]).Count == 4, "a part's move is written as keys only");
        check(link.EnsureMove("3046", "rack") && link.Keys().Count == 4, "a part's move that is there is never made anew");
        link.UseMagTrack();
        // 2026-12-16 (RE8-154, the hand band): one number of a frame set; a frame that is no key becomes one, nothing else moves
        var hb = link.SetKeyValue(10, 1, 0.007);
        check(hb != null && Math.Abs(hb[1] - 0.007) < 1e-9 && link.Keys().Exists(k => k.At == 10), "the hand band: a slider moved on a frame that is no key makes it a key with that number");
        check(link.SetKeyValue(10, 4, 3) == null, "the hand band: the magazine's move takes no turn");
        var hbBefore = link.KeyValues(40);
        link.SetKeyValue(40, 0, hbBefore[0]);
        var hbAfter = link.KeyValues(40);
        check(Math.Abs(hbAfter[1] - hbBefore[1]) < 1e-4 && Math.Abs(hbAfter[2] - hbBefore[2]) < 1e-4, "the hand band: a new key keeps the place drawn there on the other two lines");
        check(link.RemoveKey(10) && link.RemoveKey(40), "the hand band's test keys are out again");
        check(link.TurnKey(0, 0, 5) == null, "the magazine's move has no hand turn");
        check(Json.Write(Json.Obj(Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(data, "tracks.json"))))["3046"])["mag-insert"]) == magBefore, "the magazine's move is untouched by all of that");

        // 2026-12-17 (RE8-151 / RE8-152, the hand band's step C): magtune.json, per gun, whole, read back
        string mtPath = Path.Combine(data, "magtune.json");
        File.Delete(mtPath);
        string mtFrom;
        var mt0 = link.MagTuneValues("3046", Link.MAG_HOLD, out mtFrom);
        check(mt0 != null && mtFrom == "none" && mt0[1] == 0, "magtune: no file = nothing in use, all six 0");
        var mt1 = link.SetMagTune("3046", Link.MAG_HOLD, 1, 0.03);
        check(mt1 != null && Math.Abs(mt1[1] - 0.03) < 1e-9 && mt1[0] == 0 && mt1[5] == 0, "magtune: the LEMI's magazine in hand 30 mm up, read back from the file");
        var mtFile = Json.Obj(Json.Obj(Json.Obj(Json.Parse(File.ReadAllText(mtPath)))["3046"])["hold"]);
        check(Json.Arr(mtFile["pos"]).Count == 3 && Json.Arr(mtFile["rot"]).Count == 3 && Json.Num(Json.Arr(mtFile["pos"])[1], 0) == 0.03, "magtune: written as the mod reads it (\"3046\" -> \"hold\" -> \"pos\" / \"rot\")");
        check(link.SetMagTune("3046", Link.MAG_SPARE, 5, 12) != null && link.MagTuneValues("3046", Link.MAG_HOLD, out mtFrom)[1] == 0.03, "magtune: the spare rolled 12 degrees, the hold kept");
        File.WriteAllText(mtPath, "{\"default\":{\"hold\":{\"pos\":[0.01,0,0],\"rot\":[0,0,0]}},\"3040\":{\"hold\":{\"pos\":[0,0,0.02]}}}");
        var mtD = link.MagTuneValues("3046", Link.MAG_HOLD, out mtFrom);
        check(mtFrom == "default" && mtD[0] == 0.01, "magtune: a gun with no entry of its own shows \"default\"'s");
        var mt2 = link.SetMagTune("3046", Link.MAG_HOLD, 2, -0.005);
        check(mt2 != null && mt2[0] == 0.01 && mt2[2] == -0.005, "magtune: its first change makes its own entry from \"default\"'s numbers (nothing jumps)");
        string mtAll = File.ReadAllText(mtPath);
        check(mtAll.Contains("\"3040\"") && mtAll.Contains("\"default\"") && Json.Num(Json.Arr(Json.Obj(Json.Obj(Json.Obj(Json.Parse(mtAll))["default"])["hold"])["pos"])[2], 9) == 0,
              "magtune: the other guns and \"default\" are kept as they were (no copy to every gun)");
        check(link.SetMagTune("default", Link.MAG_HOLD, 0, 0.02) == null, "magtune: \"default\" is never written by the app");
        File.WriteAllText(mtPath, "{\"3046\":{\"hold\":");
        check(link.SetMagTune("3046", Link.MAG_HOLD, 0, 0.02) == null && File.ReadAllText(mtPath) == "{\"3046\":{\"hold\":", "magtune: a file it cannot read is never written over");
        File.Delete(mtPath);

        // 2026-12-17 (RE8-150, the spot list): SHOW in evp.json, the spots of each hand, their pose files and their numbers
        link.Show("l", "magazine in hand");
        link.SayAndWait();
        var showSaid = Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(data, "evp.json"))));
        var sh = showSaid != null && showSaid.ContainsKey("show_spot") ? Json.Obj(showSaid["show_spot"]) : null;
        check(sh != null && Json.Str(sh["hand"]) == "l" && Json.Str(sh["spot"]) == "magazine in hand", "SHOW: evp.json says show_spot {hand l, spot \"magazine in hand\"}");
        link.Show("", "");
        link.SayAndWait();
        check(!Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(data, "evp.json")))).ContainsKey("show_spot"), "FOLLOW THE HAND: show_spot is gone from evp.json");
        var spotsL = SpotList.For(0, true, new[] { "part", "mag", "mag-hc", "grip", "well" });
        check(spotsL.Contains("slide") && spotsL.Contains("ready at slide") && spotsL.Contains("magazine") && spotsL.Contains("magazine in hand") && spotsL.Contains("spare in hand")
              && spotsL.Contains("ready at front grip") && spotsL.Contains("ready at pouch") && spotsL.Contains("free"), "spots: the left hand's list has the docks, the ready spots, the magazine's, the pouch and free");
        check(spotsL.Count == spotsL.Distinct().Count() && !spotsL.Exists(x => x.Contains("well")) && spotsL.Count <= 14, "spots: no spot twice (mag and mag-hc are one magazine), no well, and it fits the column (" + spotsL.Count + ")");
        check(!SpotList.For(0, true, new[] { "part" }).Contains("magazine in hand"), "spots: a gun with no magazine zone has no magazine spots");
        // 2027-01-01: a game on the shared half: the list from its own rows
        var ownRows = new List<string[]> { new[] { "magazine", "l", "1" }, new[] { "slide", "", "1" }, new[] { "magazine", "l", "1" }, new[] { "bolt", "r", "" }, new[] { "", "l", "1" } };
        check(SpotList.ForShared(0, true, ownRows).SequenceEqual(new[] { "free", "ready at magazine", "magazine", "ready at slide", "slide" }), "spots, a game's own rows: the left hand has free, then each row's way in and its spot, a spot word once");
        check(SpotList.ForShared(1, true, ownRows).SequenceEqual(new[] { SpotList.GRIP, "trigger pulled", "bolt" }) && SpotList.ForShared(0, false, ownRows).SequenceEqual(new[] { "empty hand" }), "spots, a game's own rows: the gun hand has the grip, the trigger and its own rows; no gun: the empty hand");
        var spotsR = SpotList.For(1, true, null);
        check(spotsR.Count == 2 && spotsR[0] == SpotList.GRIP && spotsR[1] == "trigger pulled", "spots: the right hand's list is the grip and the trigger pulled");
        check(SpotList.For(0, false, null).SequenceEqual(new[] { "empty hand" }) && SpotList.For(1, false, null).SequenceEqual(new[] { "empty hand" }), "spots: with no gun out each hand has its one empty-hand spot");
        check(SpotList.PoseName("LEMI", true, 0, "magazine in hand") == "LEMI @ magazine in hand" && SpotList.PoseName("LEMI", true, 1, SpotList.GRIP) == "LEMI"
              && SpotList.PoseName("", false, 0, "empty hand") == "no gun @ empty hand" && SpotList.PoseName("", false, 0, "free") == "", "spots: each spot's pose file is the one the mod looks for first");
        string hp = Path.Combine(folder, "reframework", "data", "hand_poser");
        if (Directory.Exists(hp)) Directory.Delete(hp, true);
        Directory.CreateDirectory(Path.Combine(hp, "guns"));
        File.WriteAllText(Path.Combine(hp, "guns", "M1911 @ magazine.json"), "{\"joints\":{}}");
        check(SpotNumbers.Code("LEMI", "l", "ready at pouch", hp) == "A" && SpotNumbers.Code("LEMI", "l", "free", hp) == "", "numbers: the pouch is A on every gun, free has no number");
        check(SpotNumbers.Code("LEMI", "l", "ready at slide", hp) == "L1" && SpotNumbers.Code("LEMI", "l", "slide", hp) == "L2" && SpotNumbers.Code("LEMI", "l", "ready at slide", hp) == "L1",
              "numbers: a gun's spots are numbered as met, and keep their number");
        check(SpotNumbers.Code("LEMI", "r", "trigger pulled", hp) == "R1" && SpotNumbers.Code("LEMI", "r", SpotList.NumberName(1, SpotList.GRIP), hp) == "", "numbers: the right hand's own list; the grip has none");
        check(SpotNumbers.Code("M1911", "l", "slide", hp) == "L2" && SpotNumbers.Code("M1911", "l", "magazine", hp) == "L1", "numbers: a gun met for the first time numbers its posed spots first (spot_numbers.json, as Hand Poser)");
        Directory.Delete(hp, true);

        // 2026-12-17 (RE8-153, HAND APPROACH): the side the hand comes from, the locked edge key, near_dir in evp.json
        var nd = ApproachMath.Dir(new[] { 0.3, 0, 0 }, new[] { 0.0, 0, 0 }, 0.1, new[] { 0.0, 0, 0, 0, 0, 0, 1 });
        check(nd != null && nd[0] == 1 && nd[1] == 0 && nd[2] == 0, "approach: a hand 30 cm along the unturned gun's +x comes in from +x");
        double h45 = Math.Sqrt(0.5);
        nd = ApproachMath.Dir(new[] { 0.0, 0, 0.3 }, new[] { 0.0, 0, 0 }, 0.1, new[] { 0.0, 0, 0, 0, h45, 0, h45 });
        check(nd != null && Math.Abs(nd[0] + 1) < 1e-3 && Math.Abs(nd[2]) < 1e-3, "approach: the gun turned a quarter about up: the side is taken in the gun's own axes");
        nd = ApproachMath.Dir(new[] { 0.02, 0, 0 }, new[] { 0.0, 0, 0 }, 0.1, new[] { 0.0, 0, 0, 0, 0, 0, 1 });
        check(nd != null && nd.SequenceEqual(ApproachMath.GUN_LEFT), "approach: a hand already inside the zone comes from the gun's left");
        check(ApproachMath.Dir(null, new[] { 0.0, 0, 0 }, 0.1, new[] { 0.0, 0, 0, 0, 0, 0, 1 }) == null, "approach: no hand read: no side said (the mod's own default)");
        link.TrackGun = "3046"; link.TrackMove = "near-part";
        check(link.EnsureMove("3046", "near-part") && link.Keys() != null && link.Keys().Count == 2 && link.KeyValues(0).All(v => v == 0), "approach: near-part made, 60 steps, the edge key at zero");
        check(link.SetKeyValue(0, 1, 0.01) == null && link.NudgeKey(0, 1, 0.01) == null && link.TurnKey(0, 2, 5) == null && link.Frame0Locked(0), "approach: the key at the edge (frame 0) cannot be moved or turned");
        var nk = link.SetKeyValue(30, 1, 0.012);
        check(nk != null && Math.Abs(nk[1] - 0.012) < 1e-9 && link.KeyValues(0).All(v => v == 0) && !link.Frame0Locked(30), "approach: half way in (frame 30) the hand moved 12 mm up; the edge stays at zero");
        link.UseMagTrack();
        check(!link.Frame0Locked(0), "approach: only an approach's edge is locked (the magazine's first frame is not)");
        link.Move = "near-part"; link.Zone = "part"; link.NearDir = new[] { 1.0, 0, 0 };
        link.SayAndWait();
        var ndSaid = Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(data, "evp.json"))));
        var ndArr = ndSaid.ContainsKey("near_dir") ? Json.Arr(ndSaid["near_dir"]) : null;
        check(ndArr != null && ndArr.Count == 3 && Json.Num(ndArr[0], 0) == 1 && Json.Str(ndSaid["move"]) == "near-part" && Json.Str(ndSaid["zone"]) == "part", "approach: evp.json says zone, move near-part and near_dir");
        link.Move = ""; link.Zone = "";
        link.SayAndWait();
        check(!Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(data, "evp.json")))).ContainsKey("near_dir"), "approach: no near_dir when the move is no approach");
        link.NearDir = null;

        // SAVES PER GUN (Setup.cs), all inside the stand-in folder: a save holds one gun, a load changes only that gun
        string sroot = Path.Combine(folder, "setups");
        Func<string, string> rd = f => File.ReadAllText(Path.Combine(data, f));
        link.AddKey(30);
        File.WriteAllText(Path.Combine(data, "zones.json"), "{\"default\":{\"mag\":{\"r\":0.12}},\"3046\":{\"mag\":{\"x\":0.066,\"y\":-0.088,\"z\":-0.01}},\"3021\":{\"grip\":{\"r\":0.1}}}");
        File.WriteAllText(Path.Combine(data, "gripdata.txt"), "# holds\nhold ri3046_Inventory slide 1 2 3 0 0 0 1\nhold ri3021_Inventory grip 4 5 6 0 0 0 1\n");
        File.WriteAllText(Path.Combine(data, "magtune.json"), "{\"3046\":{\"hold\":{\"pos\":[0,0.031,0],\"rot\":[0,0,0]}},\"3021\":{\"spare\":{\"pos\":[0.0123,0,0],\"rot\":[0,0,0]}}}");
        string lemiFile = Path.Combine(Setup.GunFolder(3046, sroot), "two back" + Setup.EXT);
        string holds = Setup.Save(data, 3046, lemiFile);
        check(holds.Contains("moves") && holds.Contains("grip zones") && holds.Contains("1 hand holds"), "SAVE SETUP keeps the LEMI's moves, zones and its one hand hold (" + holds + ")");
        string saved = File.ReadAllText(lemiFile);
        check(saved.Contains("ri3046") && !saved.Contains("ri3021") && !saved.Contains("\"3040\"") && !saved.Contains("\"default\""), "the LEMI's save holds no other gun and not the all-guns numbers");
        check(holds.Contains("the magazine in the hand") && saved.Contains("0.031") && !saved.Contains("0.0123"), "the LEMI's save holds its magazine tuning and not the shotgun's");
        // later: both guns changed
        link.RemoveKey(30);
        File.WriteAllText(Path.Combine(data, "zones.json"), "{\"default\":{\"mag\":{\"r\":0.15}},\"3046\":{\"mag\":{\"x\":0.5}},\"3021\":{\"grip\":{\"r\":0.2}}}");
        File.WriteAllText(Path.Combine(data, "gripdata.txt"), "# holds\nhold ri3046_Inventory slide 9 9 9 0 0 0 1\nhold ri3021_Inventory grip 7 7 7 0 0 0 1\n");
        File.WriteAllText(Path.Combine(data, "magtune.json"), "{\"3046\":{\"hold\":{\"pos\":[0,0.099,0],\"rot\":[0,0,0]}},\"3021\":{\"spare\":{\"pos\":[0.007,0,0],\"rot\":[0,0,0]}}}");
        check(Setup.Load(data, lemiFile, sroot) == 3046, "LOAD SETUP says the save is the LEMI's");
        check(link.Keys().Exists(k => k.At == 30), "the LEMI's key at 30 is back");
        check(rd("zones.json").Contains("0.066") && rd("zones.json").Contains("0.2") && rd("zones.json").Contains("0.15"), "the LEMI's zones are back; the shotgun's and the all-guns numbers stay as they are now");
        check(rd("gripdata.txt").Contains("ri3046_Inventory slide 1 2 3") && rd("gripdata.txt").Contains("ri3021_Inventory grip 7 7 7") && rd("gripdata.txt").Contains("# holds"), "the LEMI's hold is back; the shotgun's stays as it is now");
        check(rd("tracks.json").Contains("\"3040\""), "another gun's moves in tracks.json are left alone");
        check(rd("magtune.json").Contains("0.031") && !rd("magtune.json").Contains("0.099") && rd("magtune.json").Contains("0.007"), "the LEMI's magazine tuning is back; the shotgun's stays as it is now");
        var before = Directory.GetFiles(Path.Combine(Setup.GunFolder(3046, sroot), "before-load"));
        check(before.Length == 1 && File.ReadAllText(before[0]).Contains("ri3046_Inventory slide 9 9 9"), "what the LEMI had is kept in the LEMI's before-load folder");
        Setup.Autosave(data, 3021, sroot);
        string auto21 = Path.Combine(Setup.GunFolder(3021, sroot), Setup.AUTOSAVE + Setup.EXT);
        check(File.Exists(auto21) && Setup.GunOf(auto21) == 3021 && !File.ReadAllText(auto21).Contains("ri3046"), "the shotgun's automatic save is its own file, with only the shotgun in it");
        File.WriteAllText(Path.Combine(sroot, "not-a-setup" + Setup.EXT), "{\"app\":\"something else\"}");
        check(Setup.Load(data, Path.Combine(sroot, "not-a-setup" + Setup.EXT), sroot) == -1, "a file that is not a setup is refused");
        File.WriteAllText(Path.Combine(sroot, "old" + Setup.EXT), "{\"app\":\"Enhanced VR Presence\",\"kind\":\"setup\",\"version\":1,\"files\":{\"wall.txt\":\"hand 6.0\n\"}}");
        check(Setup.Load(data, Path.Combine(sroot, "old" + Setup.EXT), sroot) == 0 && rd("wall.txt") == "hand 6.0\n", "a first-version save (everything in one) still loads, whole");
        Directory.Delete(sroot, true);
        foreach (string f in new[] { "zones.json", "gripdata.txt", "wall.txt", "magtune.json" }) File.Delete(Path.Combine(data, f));
        link.RemoveKey(30);

        // the number keys, per gun (Hotkeys.cs)
        string hk = Path.Combine(folder, "hotkeys-test.json");
        if (File.Exists(hk)) File.Delete(hk);
        Hotkeys.Assign(3046, 1, "slide-left", hk);
        Hotkeys.Assign(3021, 1, "well", hk);
        check(Hotkeys.RowFor(3046, 1, hk) == "slide-left" && Hotkeys.RowFor(3021, 1, hk) == "well", "1 is the LEMI's slide-left and the shotgun's well, each its own");
        Hotkeys.Assign(3046, 2, "slide-left", hk);
        check(Hotkeys.RowFor(3046, 1, hk) == null && Hotkeys.NumberFor(3046, "slide-left", hk) == 2, "a zone given another number loses its old one");
        Hotkeys.Assign(3046, 2, "mag", hk);
        check(Hotkeys.RowFor(3046, 2, hk) == "mag" && Hotkeys.NumberFor(3046, "slide-left", hk) == 0, "a number given to another zone leaves the first");
        check(Hotkeys.NumberOfKey(0x31) == 1 && Hotkeys.NumberOfKey(0x30) == 10 && Hotkeys.NumberOfKey(0x46) == 0 && Hotkeys.KeyName(10) == "0", "the keys 1..9 and 0 are the numbers 1..10");
        File.Delete(hk);

        // step 2c: the Grip zones tab writes zones.json the Grip Zones app's way (Zones.cs)
        var zall = new System.Collections.Generic.Dictionary<string, object>();
        zall["default"] = Json.Obj(Json.Parse("{\"mag\":{\"x\":0.01,\"y\":-0.02,\"z\":0.0,\"r\":0.12}}"));
        var zp = Zones.PlaceMm(zall, "3046", "mag");
        check(Math.Abs(zp[0] + 10) < 1e-9 && Math.Abs(zp[1] + 20) < 1e-9, "a gun with no own numbers shows the all-guns ones (right = -x, as Grip Zones shows it)");
        Zones.Step(zall, "3046", "mag", 0, 1, 0);
        var own = Json.Obj(Json.Obj(zall["3046"])["mag"]);
        check(Math.Abs(Json.Num(own["x"], 9) - 0.009) < 1e-9 && Math.Abs(Json.Num(own["y"], 9) + 0.02) < 1e-9 && own.ContainsKey("z"),
              "1 mm to the right writes all three of x y z for this gun (the gun's +x points left, so x goes down 1 mm)");
        check(Math.Abs(Zones.PlaceMm(zall, "3046", "mag")[0] + 9) < 1e-9, "and it reads back 1 mm further right");
        Zones.Step(zall, "3046", "part", 3, 5, 0);
        check(Math.Abs(Json.Num(Json.Obj(Json.Obj(zall["3046"])["slide"])["r"], 0) - 0.145) < 1e-9, "the slide's row is the file's \"slide\"; size 5 mm bigger from the mod's own 14 cm");
        Zones.Forget(zall, "3046", "mag");
        check(Math.Abs(Zones.PlaceMm(zall, "3046", "mag")[0] + 10) < 1e-9, "RESET drops this gun's numbers: the all-guns ones again");
        check(Zones.Save(data, zall) && Zones.Load(data).ContainsKey("default"), "zones.json written and read back");
        // one row back to all guns' (Tefa: "reset should be for every row"); the entry as text for UNDO / REDO
        Zones.Step(zall, "3046", "mag", 0, 5, 0); Zones.Step(zall, "3046", "mag", 1, 7, 0); Zones.Step(zall, "3046", "mag", 3, 4, 0);
        string zBefore = Zones.EntryText(zall, "3046", "mag");
        Zones.ForgetOne(zall, "3046", "mag", 0);
        var pr = Zones.PlaceMm(zall, "3046", "mag");
        check(Math.Abs(pr[0] + 10) < 1e-9 && Math.Abs(pr[1] - (-20 + 7)) < 1e-9, "reset on one row: right / left back to all guns' (-10), up / down kept (-13)");
        Zones.ForgetOne(zall, "3046", "mag", 3);
        check(Math.Abs(Zones.SizeMm(zall, "3046", "mag", 0) - 120) < 1e-9, "reset on the size row: all guns' 120 mm again");
        Zones.SetEntryText(zall, "3046", "mag", zBefore);
        check(Math.Abs(Zones.PlaceMm(zall, "3046", "mag")[0] + 5) < 1e-9 && Math.Abs(Zones.SizeMm(zall, "3046", "mag", 0) - 124) < 1e-9, "UNDO's text puts the zone back as it was");
        Zones.SetEntryText(zall, "3046", "mag", null);
        check(Zones.EntryText(zall, "3046", "mag") == null, "an entry that was not there goes again");
        Zones.WriteOpen(data, "well");
        check(File.ReadAllText(Path.Combine(data, "zones_open.json")).Contains("\"key\": \"well\""), "the open row goes into zones_open.json");
        foreach (string f in new[] { "zones.json", "zones_open.json" }) File.Delete(Path.Combine(data, f));

        // step 2d: a click on the window becomes a line, and the line picks the thing under it (Pick.cs)
        var pcam = new[] { 27.45, -32.72, 89.31, 0.211085, 0.751041, 0.284544, -0.55715 };   // a camera of 2026-12-06's run
        var pst = new GameState { GunW = new[] { 27.6, -33.0, 89.0, 0, 0, 0, 1.0 } };
        var pw = Pick.ToWindow(pcam, pst.GunW);
        check(pw != null && pw[0] > 0 && pw[0] < 1 && pw[1] > 0 && pw[1] < 1, "a thing in front lands inside the window");
        double[] po, pd;
        Pick.Ray(pcam, pw[0], pw[1], out po, out pd);
        double along = (pst.GunW[0] - po[0]) * pd[0] + (pst.GunW[1] - po[1]) * pd[1] + (pst.GunW[2] - po[2]) * pd[2];
        double miss = Math.Sqrt(Math.Pow(pst.GunW[0] - po[0] - along * pd[0], 2) + Math.Pow(pst.GunW[1] - po[1] - along * pd[1], 2) + Math.Pow(pst.GunW[2] - po[2] - along * pd[2], 2));
        check(miss < 1e-6, "the line through that point of the window passes through the thing");
        pst.Zones.Add(new ZoneSeen { Id = "mag", W = new[] { 27.6, -33.08, 89.0 }, R = 0.11, Fitted = true });
        var picked = Pick.Best(Pick.Things(pst), po, pd);
        check(picked != null && picked.Kind == "gun", "a click on the gun picks the gun, though a zone's big ball is near");
        Pick.Ray(pcam, 0.02, 0.02, out po, out pd);
        check(Pick.Best(Pick.Things(pst), po, pd) == null, "a click far from everything picks nothing");
        foreach (string f in new[] { "wall.txt", "zones.json" }) File.Delete(Path.Combine(data, f));
        link.RemoveKey(30);

        link.Puppet = true; link.Lg = true; link.Move = "mag-insert"; link.Step = 12;
        link.Command("take"); link.SayAndWait();
        var said = Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(data, "evp.json"))));
        check(Json.Bool(said["puppet"]) && Json.Str(said["move"]) == "mag-insert" && Json.Num(said["step"], -1) == 12, "evp.json says puppet, the move and the step");
        check(Json.Str(said["cmd"]) == "take" && Json.Num(said["cmd_seq"], 0) == 1, "a command goes out with a new number");
        link.Command("letgo"); link.SayAndWait();
        said = Json.Obj(Json.Parse(File.ReadAllText(Path.Combine(data, "evp.json"))));
        check(Json.Num(said["cmd_seq"], 0) == 2, "the next command has the next number");

        check(!link.Read().Alive, "no state file = the game is not in play");
        File.WriteAllText(Path.Combine(data, "evp_state.json"), "{\"gun\":3046,\"puppet\":true,\"fly\":false,\"hands\":true,\"step\":12.00,\"steps\":60,\"mag\":2,\"dock\":0,\"lg\":true," +
            "\"gun_w\":[1,2,3,0,0,0,1],\"lhand_w\":null,\"cam_w\":[10,1.7,20,0,0.7071068,0,0.7071068],\"hmd_room\":[0,1.7,0,0,0,0,1]}");
        var st = link.Read();
        check(st.Alive && st.Gun == 3046 && st.Puppet && st.Mag == 2 && st.Steps == 60, "the state file is read");
        check(st.GunW != null && st.GunW[2] == 3 && st.LHandW == null, "a place the mod could not read comes back as none");
        File.WriteAllText(Path.Combine(data, "evp_state.json"), "{\"gun\":30");
        check(!link.Read().Alive, "a half-written state file is skipped, not a crash");

        // the fly camera: the room is turned 90 degrees in that stand-in world; a thing 1 m "ahead in the room" is looked at
        var cam = new FlyCam();
        cam.Start(new[] { 0.0, 1.7, 0.0, 0.0, 0.0 });
        cam.Map(st.CamW, st.HmdRoom);
        var room = cam.ToRoom(new[] { 10.0 - 1.0, 1.7, 20.0 });      // a turn of +90 degrees takes the room's -Z to the world's -X
        check(Math.Abs(room[0]) < 1e-6 && Math.Abs(room[2] + 1.0) < 1e-6, "a world place is found in the room through the map");
        cam.Stop();                                                   // (no head file is written by a stopped camera)

        // 2026-12-17 (RE8-166, the camera row): the five sides are YOURS (the home turn), the distance kept, over and under
        // (View / ApplyUp only work out where the head is wanted: nothing is written, no Tick is run)
        var vc = new FlyCam();
        vc.Start(new[] { 0.0, 1.7, 0.0, 0.0, 0.0 });
        check(!vc.View(new[] { 0.0, 1.5, -1.0 }, FlyCam.SIDE_LEFT, 0.4), "camera row: nothing is placed before the room is mapped");
        vc.Map(new[] { 0.0, 1.7, 0, 0, 0, 0, 1 }, new[] { 0.0, 1.7, 0, 0, 0, 0, 1 });   // the room is the world
        Func<int, double[]> viewAt = side => { vc.View(new[] { 0.0, 1.5, -1.0 }, side, 0.4); return vc.Wanted; };
        Func<double, double, bool> near = (a, b) => Math.Abs(a - b) < 1e-6;
        var vw = viewAt(FlyCam.SIDE_LEFT);
        check(near(vw[0], -0.4) && near(vw[1], 1.5) && near(vw[2], -1.0) && near(vw[3], -90) && near(vw[4], 0), "camera row: your left of the thing, 40 cm, level, looking right at it");
        vw = viewAt(FlyCam.SIDE_RIGHT);
        check(near(vw[0], 0.4) && near(vw[3], 90), "camera row: your right, looking left at it");
        vw = viewAt(FlyCam.SIDE_FACING);
        check(near(vw[2], -1.4) && near(Math.Abs(vw[3]), 180), "camera row: facing you: beyond it, looking back");
        vw = viewAt(FlyCam.SIDE_BEHIND);
        check(near(vw[2], -0.6) && near(vw[3], 0), "camera row: behind you: between you and it, looking the way you look");
        vw = viewAt(FlyCam.SIDE_ABOVE);
        double above = Math.Sqrt(vw[0] * vw[0] + (vw[1] - 1.5) * (vw[1] - 1.5) + (vw[2] + 1.0) * (vw[2] + 1.0));
        check(vw[1] > 1.5 + 0.39 && vw[4] < -80 && near(above, 0.4) && near(vw[3], 0), "camera row: above, 40 cm, looking down with ahead up in the picture");
        viewAt(FlyCam.SIDE_LEFT);
        vc.ApplyUp(30);
        vw = vc.Wanted;
        check(near(vw[1], 1.5 + 0.4 * Math.Sin(Math.PI / 6)) && near(Math.Sqrt(vw[0] * vw[0] + (vw[1] - 1.5) * (vw[1] - 1.5) + (vw[2] + 1) * (vw[2] + 1)), 0.4) && near(vw[4], -30),
              "camera row: OVER it by 30 degrees, the distance kept, still looking at it");
        vc.ApplyUp(200);
        check(Math.Abs(Math.Atan2(vc.Wanted[1] - 1.5, Math.Abs(vc.Wanted[0])) * 180 / Math.PI - FlyCam.ELEVATION_MAX) < 1e-6, "camera row: over the top stops at " + FlyCam.ELEVATION_MAX + " degrees (no flip)");
        var vt = new FlyCam();
        vt.Start(new[] { 0.0, 1.7, 0.0, 90.0, 0.0 });                // you stood turned a quarter to the left (looking down -X)
        vt.Map(new[] { 0.0, 1.7, 0, 0, 0, 0, 1 }, new[] { 0.0, 1.7, 0, 0, 0, 0, 1 });
        vt.View(new[] { -1.0, 1.5, 0.0 }, FlyCam.SIDE_LEFT, 0.4);
        check(near(vt.Wanted[0], -1.0) && near(vt.Wanted[2], 0.4), "camera row: \"your left\" turns with the way you stood, not the world's");
        vc.Stop(); vt.Stop();
        check(MainWindow.CamWords(0, FlyCam.SIDE_LEFT, 40) == "40 cm to your left of the gun, looking at it", "camera row: the status line says where GO will go");
        check(MainWindow.CamRowWidth() <= MainWindow.CAM_ROOM, "camera row: its words fit the window's width (" + MainWindow.CamRowWidth() + " of " + MainWindow.CAM_ROOM + " px)");

        // 2026-12-06: The Darkness, a stand-in folder with its program
        string dark = Path.Combine(folder, "the-darkness");
        Directory.CreateDirectory(dark);
        File.WriteAllText(Path.Combine(dark, "darknessrecomp.exe"), "stand-in");
        var dlink = new Link();
        dlink.Use(dark);
        check(dlink.Kind == GameKind.Darkness && dlink.DataDir.EndsWith(Path.Combine("data", "grip_zones")), "The Darkness: its data folder is the Grip Zones one");
        check(Zones.FileKey("part") == "part" && Setup.GunName(124) == "The Darkness gun 124", "The Darkness: the slide's zone stays \"part\", its guns are its own");
        // 2026-12-17: Condemned 2, a stand-in folder with its program (C2-003)
        string c2 = Path.Combine(folder, "condemned-2");
        Directory.CreateDirectory(c2);
        File.WriteAllText(Path.Combine(c2, "condemned2recomp.exe"), "stand-in");
        var clink = new Link();
        clink.Use(c2);
        check(clink.Kind == GameKind.Condemned2 && clink.DataDir == Path.Combine(c2, "evp") && clink.GameName == "Condemned 2", "Condemned 2: known by its program, its data folder is evp beside it");
        // 2026-12-22: Silent Hill 2, a stand-in folder with its program (SH2-105)
        string sh2 = Path.Combine(folder, "silent-hill-2");
        Directory.CreateDirectory(sh2);
        File.WriteAllText(Path.Combine(sh2, "SHProto-Win64-Shipping.exe"), "stand-in");
        clink.Use(sh2);
        check(clink.Kind == GameKind.SilentHill2 && clink.DataDir == Path.Combine(sh2, "evp") && clink.GameName == "Silent Hill 2" && Setup.GunName(2) == "the shotgun", "Silent Hill 2: known by its program, its data folder is evp beside it, its guns by the mod's numbers");
        // 2026-12-22: Fallout (TTW VR), a stand-in folder with its program (FO-022)
        string fo = Path.Combine(folder, "fallout");
        Directory.CreateDirectory(fo);
        File.WriteAllText(Path.Combine(fo, "FalloutNV.exe"), "stand-in");
        clink.Use(fo);
        check(clink.Kind == GameKind.Fallout && clink.GameName == "Fallout" && clink.DataDir == Link.FalloutDataDir && clink.DataDir.EndsWith(Path.Combine("My Games", "FalloutNV", "EVP")) && Setup.GunName(0x4353) == "Fallout weapon 00004353",
              "Fallout: known by its program, its data folder is Documents / My Games / FalloutNV / EVP, its weapons by form id");
        // 2026-12-22: Ashes 2063 on our GZDoom VR engine, a stand-in folder with its program (ASH-066)
        string ash = Path.Combine(folder, "ashes");
        Directory.CreateDirectory(ash);
        File.WriteAllText(Path.Combine(ash, "gzdoomvr.exe"), "stand-in");
        // 2027-01-01 (RE8-371, Games.cs): a game that announces itself is known with nothing written in for it
        string gamesDir = Path.Combine(folder, "games"), sharedData = Path.Combine(folder, "shared game", "evp");
        Directory.CreateDirectory(gamesDir); Directory.CreateDirectory(sharedData);
        string oldGames = Environment.GetEnvironmentVariable("EVP_GAMES_DIR");
        Environment.SetEnvironmentVariable("EVP_GAMES_DIR", gamesDir);
        File.WriteAllText(Path.Combine(gamesDir, "my-game.json"), "{\"id\":\"my-game\",\"name\":\"My Game\",\"exe\":\"no-such-program-evp\",\"pid\":1,\"folder\":" + Json.Write(sharedData) + "}");
        File.WriteAllText(Path.Combine(gamesDir, "broken.json"), "{\"id\":\"half");
        check(Link.Announced(true).Count == 1 && Link.LooksLikeShared(sharedData) && Link.LooksLikeGame(sharedData) && !Link.LooksLikeShared(ash), "a game that announced itself is known by its shared folder; a broken announce file is stepped over");
        clink.Use(sharedData);
        check(clink.Kind == GameKind.Shared && clink.GameName == "My Game" && clink.DataDir == sharedData && Zones.FileKey("part") == "part" && Setup.GunName(7) == "weapon 7",
              "an announced game: its own name, its shared folder is the data folder, its rows keep their own names in zones.json");
        check(Link.Known().Exists(k => k.Name == "My Game" && !k.Running) && Link.PROCESSES.Contains("no-such-program-evp") && Link.PROCESSES.Contains("re8"), "the game list has it (not running), and its program is among the ones watched");
        {   // 2027-01-01 (ZoneNodes.cs): a zone's shape as nodes and links in zones.json
            var za = new Dictionary<string, object>();
            var two = new List<double[]> { new[] { 0.0, 0, -0.05, 0.02 }, new[] { 0.0, 0, 0.05, 0.03 }, new[] { 0.04, 0, 0, 0.01 } };
            var joins = new List<int[]> { new[] { 0, 1 }, new[] { 1, 2 } };
            ZoneShapes.Write(za, "default", "part", "nodes", "links", two, joins);
            var back = ZoneShapes.Nodes(za, "77", "part", "nodes");
            check(back.Count == 3 && Math.Abs(back[1][3] - 0.03) < 1e-9 && ZoneShapes.Links(za, "77", "part", "nodes", "links", 3).Count == 2 && ((Dictionary<string, object>)((Dictionary<string, object>)za["default"])["part"]).ContainsKey("nodes"),
                  "a shape's nodes and links go into zones.json under the row's own name and are read back; a gun without its own takes 'default'");
            ZoneShapes.RemoveAt(two, joins, 0);
            check(two.Count == 2 && joins.Count == 1 && joins[0][0] == 0 && joins[0][1] == 1, "a node taken out: its link goes, the link past it counts one down");
            check(!ZoneShapes.ToggleLink(joins, 1, 0) && joins.Count == 0 && ZoneShapes.ToggleLink(joins, 0, 1), "LINK parts two linked nodes and joins two parted ones, either way round");
            ZoneShapes.Write(za, "77", "part", "anim", "anim_links", new List<double[]> { new[] { 0.0, 0, 0, 0.2 } }, new List<int[]>());
            ZoneShapes.Write(za, "default", "part", "nodes", "links", new List<double[]>(), new List<int[]>());
            check(ZoneShapes.Nodes(za, "77", "part", "anim").Count == 1 && ZoneShapes.Nodes(za, "77", "part", "nodes").Count == 0 && !((Dictionary<string, object>)((Dictionary<string, object>)za["default"])["part"]).ContainsKey("links"),
                  "the animation zone is a list of its own; a shape with no nodes left is taken out of the file (the ball again)");
        }
        Environment.SetEnvironmentVariable("EVP_GAMES_DIR", oldGames);
        Link.Announced(true);
        clink.Use(ash);
        check(clink.Kind == GameKind.Ashes && clink.GameName == "Ashes 2063" && clink.DataDir == Path.Combine(ash, "evp") && Setup.GunName(0x1A2B) == "Ashes weapon 00001A2B",
              "Ashes 2063: known by its program, its data folder is evp beside it, its weapons by a number from their name");
        clink.Use(dark);
        Directory.CreateDirectory(dlink.DataDir);
        dlink.EnsureTracks();
        check(!File.Exists(Path.Combine(dlink.DataDir, "tracks.json")), "The Darkness: no moves are written for it");
        File.WriteAllText(Path.Combine(dlink.DataDir, "evp_state.json"), "{\"game\":\"the-darkness\",\"gun\":124,\"puppet\":false,\"fly\":true,\"hands\":true," +
            "\"zones\":[{\"id\":\"grip\",\"w\":[0,0,0],\"r\":0.2032,\"fitted\":true},{\"id\":\"part\",\"w\":[0,0,0],\"r\":0.0889,\"fitted\":true}]}");
        var ds = dlink.Read();
        check(ds.Alive && ds.Gun == 124 && ds.Fly && ds.Zones.Count == 2 && ds.Zones[1].Id == "part", "The Darkness: its state file is read, with its zones");
        // 2026-12-22 (DRK-039, the fingers per key of a move): a row's move may carry the hand's spot word
        File.WriteAllText(Path.Combine(dlink.DataDir, "evp_state.json"), "{\"game\":\"the-darkness\",\"gun\":124,\"puppet\":false,\"fly\":true,\"hands\":true," +
            "\"partmoves\":[{\"row\":\"well\",\"move\":\"mag-pull\",\"title\":\"Magazine pull\",\"spot\":\"magazine\"},{\"row\":\"part\",\"move\":\"rack\",\"title\":\"Slide rack\"}]}");
        ds = dlink.Read();
        check(ds.PartMoves.Count == 2 && ds.PartMoves[0].Spot == "magazine" && ds.PartMoves[1].Spot == null && ds.PartMoves[1].Title == "Slide rack",
              "The Darkness: a move's row says its spot (\"magazine\"); a row that says none has none");
        link.Use(folder);                                             // back to Village for anything after
        check(Zones.FileKey("part") == "slide", "Village again: the slide's zone is \"slide\" in its file");
        // 2026-12-11: a bridge value that describes itself (TabGame.cs GameVar: the Collision tab's rows)
        var gv = new GameVar { Name = "collide.hand", Type = "fn", Writable = true, Value = "0.045", Help = "the hand ball: its radius [m 0.01..0.12] [kept]" };
        check(gv.HasRange && gv.Lo == 0.01 && gv.Hi == 0.12 && gv.Kept && !gv.IsSwitch, "a bridge value's tags: a length with its ends, kept by the game");
        check(gv.Title == "hand ball" && gv.Plain == "the hand ball: its radius", "a bridge value's name and its sentence without the tags");
        var gs = new GameVar { Name = "collide.on", Type = "i32", Writable = true, Value = "1", Help = "the hands bump: 1 = on [switch]" };
        check(gs.IsSwitch && !gs.HasRange && !gs.Kept && gs.Title == "hands bump", "a bridge value's tags: a switch the app keeps");
        Console.WriteLine(ok ? "SELFTEST OK" : "SELFTEST FAILED");
        // 2026-12-18 (RE8-180): a stretched zone: its length and the way it lies
        {
            var za = new System.Collections.Generic.Dictionary<string, object>();
            Zones.Step(za, "3046", "part", 4, 40, 0);
            check(Math.Abs(Zones.LenMm(za, "3046", "part") - 40) < 1e-6 && Zones.Axis(za, "3046", "part") == "z", "a zone's LENGTH is written in metres; it lies along the barrel unless told");
            Zones.Step(za, "3046", "part", 4, -500, 0);
            check(Zones.LenMm(za, "3046", "part") == 0, "the length never goes below 0 (a ball)");
            Zones.Step(za, "3046", "part", 4, 25, 0); Zones.SetAxis(za, "3046", "part", "y");
            check(Zones.Axis(za, "3046", "part") == "y" && Json.Write(za).Contains("\"len\":0.025"), "ALONG: up / down; the file says len 0.025");
            Zones.ForgetOne(za, "3046", "part", 4);
            check(Zones.LenMm(za, "3046", "part") == 0, "the length's reset: back to a ball");
        }
        // 2026-12-18 (RE8-181): the group colours
        {
            var cols = Colours.Load(data);
            check(cols[Colours.MAG][2] == 1.0 && cols[Colours.FINGER][0] == 1.0, "no colours.txt: the mod's own colours");
            cols[Colours.MAG] = new[] { 0.5, 0.25, 0.0 };
            check(Colours.Save(data, cols) && Colours.Load(data)[Colours.MAG][1] == 0.25 && Colours.Load(data)[Colours.WELL][1] == 0.8, "colours.txt written and read back, the other groups kept");
            check(Colours.GroupOfRow("slide-left") == Colours.MOVING && Colours.GroupOfRow("mag-hc") == Colours.MAG && Colours.GroupOfRow("well") == Colours.WELL, "a zone row's group");
            File.Delete(Path.Combine(data, "colours.txt"));
        }
        // 2026-12-18 (RE8-179): zone spheres added on the hands
        {
            var hz = new System.Collections.Generic.Dictionary<string, object>();
            check(HandZones.Add(hz, "L", 1) == 0 && HandZones.Add(hz, "R", 15) == 1 && HandZones.CountOn(hz, "L") == 1, "two added: one a hand");
            HandZones.MoveBy(hz, 0, 0.01, -0.002, 0);
            var z0 = HandZones.At(hz, 0);
            check(Math.Abs(HandZones.Num(z0, "x", 0) - 0.01) < 1e-9 && Math.Abs(HandZones.Num(z0, "y", 0) + 0.002) < 1e-9, "moved in its bone's axes");
            check(HandZones.Save(data, hz) && HandZones.List(HandZones.Load(data)).Count == 2, "handzones.json written and read back");
            HandZones.Remove(hz, 1);
            check(HandZones.List(hz).Count == 1 && Json.Num(hz["sel"], -9) == 0, "REMOVE: the one before is picked");
            for (int i = 0; i < HandZones.PER_HAND + 5; i++) HandZones.Add(hz, "L", 0);
            check(HandZones.CountOn(hz, "L") == HandZones.PER_HAND && HandZones.Add(hz, "L", 0) == -1, "a hand holds " + HandZones.PER_HAND + " at most (the mod's room)");
            File.Delete(Path.Combine(data, "handzones.json"));
        }
        // 2026-12-19 (RE8-198): the gun's own collision shapes, one list a gun
        {
            var gsh = new System.Collections.Generic.Dictionary<string, object>();
            check(GunShapes.Add(gsh, "ri3046_Inventory", "Slide") == 0 && GunShapes.Add(gsh, "ri3036_Inventory", "") == 0, "one list a gun");
            GunShapes.MoveBy(gsh, "ri3046_Inventory", 0, 0.012, 0, -0.003);
            var g0 = GunShapes.At(gsh, "ri3046_Inventory", 0);
            g0["yaw"] = 30.0;
            check(Math.Abs(GunShapes.Num(g0, "x", 0) - 0.012) < 1e-9 && GunShapes.Str(g0, "on") == "Slide", "moved in its joint's axes, on the slide");
            check(GunShapes.Copy(gsh, "ri3046_Inventory", 0, true) == 1, "OTHER SIDE: a copy");
            var g1 = GunShapes.At(gsh, "ri3046_Inventory", 1);
            check(Math.Abs(GunShapes.Num(g1, "x", 0) + 0.012) < 1e-9 && Math.Abs(GunShapes.Num(g1, "yaw", 0) + 30) < 1e-9 && GunShapes.Str(g1, "on") == "Slide", "mirrored: x and turn turned over, same joint");
            check(GunShapes.Save(data, gsh) && GunShapes.List(GunShapes.Load(data), "ri3046_Inventory").Count == 2, "gunshapes.json written and read back");
            GunShapes.Remove(gsh, "ri3046_Inventory", 0);
            check(GunShapes.List(gsh, "ri3046_Inventory").Count == 1 && GunShapes.List(gsh, "ri3036_Inventory").Count == 1, "REMOVE takes one from that gun only");
            for (int i = 0; i < GunShapes.PER_GUN + 5; i++) GunShapes.Add(gsh, "x", "");
            check(GunShapes.List(gsh, "x").Count == GunShapes.PER_GUN && GunShapes.Add(gsh, "x", "") == -1, "a gun holds " + GunShapes.PER_GUN + " at most (the mod's room)");
            File.Delete(Path.Combine(data, "gunshapes.json"));
        }
        // 2026-12-18 (RE8-192): the six sliders on the weapon in the hand: mm to the Weapon tab's cm, turn and roll the other way
        check(Math.Abs(MainWindow.WeaponFile(0, 25) - 2.5) < 1e-9 && Math.Abs(MainWindow.WeaponFile(3, 10) - 10) < 1e-9 && Math.Abs(MainWindow.WeaponFile(4, 10) + 10) < 1e-9
              && Math.Abs(MainWindow.WeaponFile(5, -7) - 7) < 1e-9, "the knife (any weapon in hand): the band writes the Weapon tab's numbers");
        // 2026-12-18: the hand moved from the camera's view: the camera turned a quarter left of the body
        {
            var same = MainWindow.CameraDragToBody(0.1, 0.2, 0);
            var aheadQ = MainWindow.CameraDragToBody(0, 1, 90);
            var rightQ = MainWindow.CameraDragToBody(1, 0, 90);
            check(Math.Abs(same[0] - 0.1) < 1e-9 && Math.Abs(same[1] + 0.2) < 1e-9
                  && Math.Abs(aheadQ[0] + 1) < 1e-9 && Math.Abs(aheadQ[1]) < 1e-9
                  && Math.Abs(rightQ[0]) < 1e-9 && Math.Abs(rightQ[1] + 1) < 1e-9,
                  "the hand: the camera's ahead and right, whatever way the body faces");
        }
        // 2026-12-18 (RE8-182): the mouse's drag, from the camera's view into a thing's own axes
        {
            double[] right = { 1, 0, 0 }, ahead = { 0, 0, -1 };
            var across = MainWindow.DragToWorld(0, -100, false, right, ahead, 0.001);
            var up = MainWindow.DragToWorld(0, -100, true, right, ahead, 0.001);
            check(Math.Abs(across[2] + 0.1) < 1e-9 && across[1] == 0 && Math.Abs(up[1] - 0.1) < 1e-9 && up[2] == 0, "LEFT: the mouse up = ahead, level; RIGHT: the mouse up = up, never in depth");
            double h = Math.Sqrt(0.5);
            var l = MainWindow.ToLocal(new[] { 0, h, 0, h }, new double[] { 0, 0, -1 });   // turned a quarter about up: its +x points to world -z
            check(Math.Abs(l[0] - 1) < 1e-9 && Math.Abs(l[1]) < 1e-9 && Math.Abs(l[2]) < 1e-9, "a world move into a turned thing's own axes");
        }
        {   // 2026-12-20 (PoseDiary.cs): the recorder and SAVE MILESTONE / SAVE COMPLETE
            PoseDiary.ResetForTest();
            string guns = Path.Combine(folder, "reframework", "data", "hand_poser", "guns");
            Directory.CreateDirectory(guns);
            string diary = PoseDiary.DiaryPath(data);
            if (File.Exists(diary)) File.Delete(diary);
            string pose = Path.Combine(guns, "LEMI @ slide.json"), other = Path.Combine(guns, "M1897 @ pump.json");
            File.WriteAllText(pose, "{\"joints\":{\"L_IndexF1\":[0,0,-30],\"L_IndexF2\":[0,0,-70]}}");
            File.WriteAllText(other, "{\"joints\":{\"L_IndexF1\":[0,0,-10]}}");
            File.WriteAllText(Path.Combine(data, "gripdata.txt"), "# kept holds\nhold ri3046_Inventory slide 0.1 0.2 0.3 0 0 0 1\n");
            var ctx = new System.Collections.Generic.Dictionary<string, object> { { "gun", "LEMI" }, { "lspot", "slide" } };
            PoseDiary.Tick(data, ctx);
            check(PoseDiary.Lines == 0 && !File.Exists(diary), "the recorder's first look only remembers (no line)");
            File.WriteAllText(pose, "{\"joints\":{\"L_IndexF1\":[0,0,-35],\"L_IndexF2\":[0,0,-70]}}");
            File.SetLastWriteTimeUtc(pose, DateTime.UtcNow.AddSeconds(5));
            PoseDiary.Tick(data, ctx);
            string d1 = File.Exists(diary) ? File.ReadAllText(diary) : "";
            check(PoseDiary.Lines == 1 && d1.Contains("L_IndexF1/2") && d1.Contains("\"-30\"") && d1.Contains("\"-35\"") && !d1.Contains("L_IndexF2"),
                  "a slider moved: one line with only that number, from -30 to -35");
            check(d1.Contains("\"gun\":\"LEMI\"") && d1.Contains("hand_poser/guns/LEMI @ slide.json"), "the line says the gun and the file");
            PoseDiary.Tick(data, ctx);
            check(PoseDiary.Lines == 1, "nothing changed: nothing written");
            File.WriteAllText(Path.Combine(data, "gripdata.txt"), "# kept holds\nhold ri3046_Inventory slide 0.1 0.25 0.3 0 0 0 1\n");
            File.SetLastWriteTimeUtc(Path.Combine(data, "gripdata.txt"), DateTime.UtcNow.AddSeconds(6));
            PoseDiary.Tick(data, ctx);
            check(PoseDiary.Lines == 2 && File.ReadAllText(diary).Contains("hold ri3046_Inventory slide"), "a hold line changed in gripdata.txt: logged by its gun and row");
            string keptMs = PoseDiary.Milestone(data, pose, "LEMI", "3046", "ri3046_Inventory", "left", "slide");
            var km = keptMs == null ? null : Json.Obj(Json.Parse(File.ReadAllText(keptMs)));
            check(km != null && Json.Str(km["kind"]) == "milestone" && Json.Str(km["pose_file"]) == "LEMI @ slide.json" && Json.Arr(km["holds"]).Count == 1,
                  "SAVE MILESTONE keeps the pose with the gun's holds beside it");
            check(File.ReadAllText(diary).Contains("\"what\":\"MILESTONE\""), "the milestone is in the diary too");
            string dir = PoseDiary.Complete(data, "LEMI", "3046", "ri3046_Inventory");
            check(dir != null && File.Exists(Path.Combine(dir, "LEMI @ slide.json")) && !File.Exists(Path.Combine(dir, "M1897 @ pump.json")) && File.Exists(Path.Combine(dir, "GUN.json")),
                  "SAVE COMPLETE keeps every pose of THIS gun (not another gun's) and GUN.json");
            File.Delete(other);
            PoseDiary.Tick(data, ctx);
            check(File.ReadAllText(diary).Contains("\"what\":\"removed\""), "a pose file taken away is logged");
        }
        return ok;
    }
}
