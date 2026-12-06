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
using System.Windows.Forms;

static class Program {
    [STAThread]
    static int Main(string[] args) {
        string gameArg = null, setupArg = null;
        bool quiet = false;
        for (int i = 0; i < args.Length; i++) {
            if (args[i] == "--game" && i + 1 < args.Length) gameArg = args[++i];
            else if (args[i] == "--quiet") quiet = true;
            else if (args[i] == "--selftest" && i + 1 < args.Length) return SelfTest(args[++i]) ? 0 : 1;
            else if (args[i].EndsWith(Setup.EXT, StringComparison.OrdinalIgnoreCase)) setupArg = Path.GetFullPath(args[i]);
        }
        bool first;
        using (var one = new System.Threading.Mutex(true, "EnhancedVRPresence.OneCopy", out first)) {
            if (!first) { Handoff.Send(setupArg ?? Handoff.SHOW); return 0; }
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
        check(link.SetFinish(-1) && link.Finish() == -1, "NO FINISH takes it away");

        // SAVE SETUP / LOAD SETUP (Setup.cs), all inside the stand-in folder
        link.AddKey(30);
        File.WriteAllText(Path.Combine(data, "wall.txt"), "hand 6.0\n");
        string setupFile = Path.Combine(folder, "setups", "test" + Setup.EXT);
        check(Setup.Save(data, setupFile) == 2, "SAVE SETUP takes the tuning files that are there (tracks.json, wall.txt)");
        string withKey = File.ReadAllText(Path.Combine(data, "tracks.json"));
        link.RemoveKey(30);
        File.WriteAllText(Path.Combine(data, "wall.txt"), "hand 9.9\n");
        File.WriteAllText(Path.Combine(data, "zones.json"), "{\"x\":1}");
        check(Setup.Load(data, setupFile, Path.Combine(folder, "setups")) == 2, "LOAD SETUP writes back the two files it holds");
        check(File.ReadAllText(Path.Combine(data, "tracks.json")) == withKey && link.Keys().Exists(k => k.At == 30), "the key at 30 is back");
        check(File.ReadAllText(Path.Combine(data, "wall.txt")) == "hand 6.0\n", "the hand wall's numbers are back");
        check(File.ReadAllText(Path.Combine(data, "zones.json")) == "{\"x\":1}", "a file the setup does not hold is left as it is");
        var kept2 = Directory.GetDirectories(Path.Combine(folder, "setups", "before-load"));
        check(kept2.Length >= 1 && File.ReadAllText(Path.Combine(kept2[kept2.Length - 1], "wall.txt")) == "hand 9.9\n", "what was there before the load is kept aside");
        File.WriteAllText(Path.Combine(folder, "setups", "not-a-setup" + Setup.EXT), "{\"app\":\"something else\"}");
        check(Setup.Load(data, Path.Combine(folder, "setups", "not-a-setup" + Setup.EXT), Path.Combine(folder, "setups")) == -1, "a file that is not a setup is refused");
        Directory.Delete(Path.Combine(folder, "setups"), true);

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
        Console.WriteLine(ok ? "SELFTEST OK" : "SELFTEST FAILED");
        return ok;
    }
}
