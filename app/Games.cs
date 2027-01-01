// Games.cs -- Enhanced VR Presence (2027-01-01, RE8-371): WHICH GAME, and STAY BEHIND THE GAME.
//
// Tefa, 2027-01-01: "one ting evp needs is to work on the background, without focus"; "so it's possible to choose the game
// from the list or it recognizes the game that is running, and works in the background with using hotkeys if needed".
//
// A GAME THAT ANNOUNCES ITSELF. Until now the window knew six games by their program's name, each written into this app.
// A game part built on the shared game half (gamehalf/evp_half.h, Half::Announce) writes one small file when it starts:
//   %LOCALAPPDATA%\EnhancedVRPresence\games\<id>.json    { "id", "name", "exe", "pid", "folder" }
// "folder" is the folder both sides write (evp.json, evp_state.json ...); "exe" the program's name without ".exe". The
// window reads that folder of files: such a game is GameKind.Shared, known with nothing written into the app for it. Its
// tabs are the ones its state file lists, its guns' names the ones its state file says.
//
// THE GAME BUTTON (top row): the game in use; a click lists every game known, the running ones marked, and "follow the
// running game" (the window's old habit: the running game, else Village where Steam keeps it).
//
// STAY BEHIND (top row, kept in Documents\Enhanced VR Presence\behind.txt): the window never takes the front from the
// game. Without it, while the camera flies the window takes the front twice a second, so that a flat game does not read
// the mouse itself and turn the player; with a headset on, and in any game that pauses or mutes when it loses the front,
// that is wrong. With STAY BEHIND on and the game in front: F still flies, 1..0 still open the zones, Q / E still step
// the ticked sliders, F1..F5 still press the top row (Input.cs: those keys are the app's whenever the game is in front),
// and W A S D, Z, X fly the camera through the key watch instead of this window's own keys; they are kept from the game.
// What it costs: a flat game in front reads the mouse itself while the camera flies.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

class AnnouncedGame {
    public string Id = "", Name = "", Exe = "", Folder = "";
    public bool Running { get { try { return Exe != "" && Process.GetProcessesByName(Exe).Length > 0; } catch (Exception) { return false; } } }
}

partial class Link {
    static readonly string[] BUILT_IN = { "re8", "darknessrecomp", "condemned2recomp", "SHProto-Win64-Shipping", "FalloutNV", "gzdoomvr" };
    static readonly string[] BUILT_IN_NAMES = { "Village", "The Darkness", "Condemned 2", "Silent Hill 2", "Fallout", "Ashes 2063" };
    public static string GamesDir {
        get {
            string named = Environment.GetEnvironmentVariable("EVP_GAMES_DIR");   // a test names its own
            return !string.IsNullOrEmpty(named) ? named : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnhancedVRPresence", "games");
        }
    }
    static List<AnnouncedGame> announced = new List<AnnouncedGame>();
    static DateTime announcedAt = DateTime.MinValue;
    // the games that announced themselves; read again every three seconds at most
    public static List<AnnouncedGame> Announced(bool now = false) {
        if (!now && (DateTime.UtcNow - announcedAt).TotalSeconds < 3) return announced;
        announcedAt = DateTime.UtcNow;
        var list = new List<AnnouncedGame>();
        try {
            if (Directory.Exists(GamesDir))
                foreach (string f in Directory.GetFiles(GamesDir, "*.json")) {
                    try {
                        var o = Json.Obj(Json.Parse(File.ReadAllText(f)));
                        if (o == null) continue;
                        Func<string, string> get = k => { object v; return o.TryGetValue(k, out v) ? (Json.Str(v) ?? "") : ""; };
                        var g = new AnnouncedGame { Id = get("id"), Name = get("name"), Exe = get("exe"), Folder = get("folder").TrimEnd('\\', '/') };
                        if (g.Id == "" || g.Folder == "" || g.Folder.IndexOfAny(Path.GetInvalidPathChars()) >= 0) continue;
                        if (g.Name == "") g.Name = g.Id;
                        list.Add(g);
                    } catch (IOException) { } catch (FormatException) { } catch (UnauthorizedAccessException) { }
                }
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
        announced = list;
        return list;
    }
    public static AnnouncedGame AnnouncedAt(string folder) {
        if (string.IsNullOrEmpty(folder)) return null;
        string want = folder.TrimEnd('\\', '/');
        return Announced().FirstOrDefault(g => string.Equals(g.Folder, want, StringComparison.OrdinalIgnoreCase));
    }
    public static bool LooksLikeShared(string folder) { return AnnouncedAt(folder) != null && Directory.Exists(folder); }
    public AnnouncedGame Shared;                          // the announced game in use (Kind == GameKind.Shared), else null

    // every game's program (window placing, the keys): the six written in, and the ones that announced themselves
    public static IEnumerable<string> PROCESSES { get { return BUILT_IN.Concat(Announced().Where(g => g.Exe != "").Select(g => g.Exe)).Distinct(StringComparer.OrdinalIgnoreCase); } }

    // a running game that announced itself: its shared folder, else null
    static string FindRunningShared() {
        foreach (var g in Announced(true)) if (g.Running && Directory.Exists(g.Folder)) return g.Folder;
        return null;
    }

    public class KnownGame { public string Name, Folder; public bool Running; }
    // every game the window could use now: the running ones (written in or announced), Village where Steam keeps it,
    // the announced ones that are not running. Each folder once.
    public static List<KnownGame> Known() {
        var list = new List<KnownGame>();
        Action<string, string, bool> add = (name, folder, running) => {
            if (folder == null || list.Exists(k => string.Equals(k.Folder, folder, StringComparison.OrdinalIgnoreCase))) return;
            list.Add(new KnownGame { Name = name, Folder = folder, Running = running });
        };
        for (int i = 0; i < BUILT_IN.Length; i++)
            foreach (var p in Process.GetProcessesByName(BUILT_IN[i])) {
                try { string d = Path.GetDirectoryName(p.MainModule.FileName); if (LooksLikeGame(d)) add(BUILT_IN_NAMES[i], d, true); } catch (Exception) { }
            }
        foreach (var g in Announced(true)) if (Directory.Exists(g.Folder)) add(g.Name, g.Folder, g.Running);
        string village = FindVillage();
        if (village != null) add("Village", village, false);
        return list;
    }
}

partial class MainWindow {
    SkinButton gameButton, behindButton;
    bool behind;                                          // STAY BEHIND: never take the front from the game
    static string BehindFile { get { return Path.Combine(Path.GetDirectoryName(Setup.Root), "behind.txt"); } }

    void LoadBehind() {
        try { behind = File.Exists(BehindFile) && File.ReadAllText(BehindFile).Trim() == "1"; } catch (Exception) { behind = false; }
        input.Behind = behind;
    }
    void ToggleBehind() {
        behind = !behind;
        input.Behind = behind;
        try { Directory.CreateDirectory(Path.GetDirectoryName(BehindFile)); File.WriteAllText(BehindFile, behind ? "1" : "0"); } catch (Exception) { }
        Notice(behind ? "STAY BEHIND on: this window never takes the front; with the game in front F flies, W A S D Z X move the camera, 1..0 open zones, Q / E step"
                      : "STAY BEHIND off: while the camera flies this window takes the front, so a flat game does not read the mouse");
        Refresh2();
    }
    // the front is taken only when the window may (not while STAY BEHIND is on)
    void TakeFrontIfMay() { if (!behind) TakeFront(); }

    void PickGame() {
        var menu = new ContextMenuStrip { Font = Term.F(9.5f), ShowImageMargin = false };
        var known = Link.Known();
        foreach (var k in known) {
            var game = k;
            var item = new ToolStripMenuItem((game.Running ? "● " : "○ ") + game.Name + (game.Running ? "   (running)" : "")) {
                Checked = string.Equals(game.Folder, link.GameFolder, StringComparison.OrdinalIgnoreCase) };
            item.Click += (s, e) => UseGame(game.Folder);
            menu.Items.Add(item);
        }
        if (known.Count == 0) menu.Items.Add(new ToolStripMenuItem("no game found: start one") { Enabled = false });
        menu.Items.Add(new ToolStripSeparator());
        var auto = new ToolStripMenuItem("Follow the running game") { Checked = !gameGiven };
        auto.Click += (s, e) => UseGame(null);
        menu.Items.Add(auto);
        menu.Show(gameButton, new System.Drawing.Point(0, gameButton.Height));
    }
    // a game chosen from the list (null = follow whichever runs, as the window did before the list)
    public void UseGame(string folder) {
        if (folder == null) { gameGiven = false; folder = Link.FindGame(); }
        else gameGiven = true;
        if (folder == null || string.Equals(folder, link.GameFolder, StringComparison.OrdinalIgnoreCase)) { Refresh2(); return; }
        if (cam.Flying) SetFly(false);
        link.Puppet = false; link.Lg = false; link.Move = ""; link.Cmd = ""; link.Zone = ""; link.Say();   // the old game gets its hand back
        link.Use(folder);
        state = link.Read();
        Notice("the game in use: " + link.GameName);
        Refresh2();
    }
    void RefreshGameButtons() {
        if (gameButton == null) return;
        string t = "GAME: " + (link.GameFolder == null ? "none" : link.GameName) + (gameGiven ? "" : " (auto)");
        if (gameButton.Text != t) gameButton.Text = t;
        Lit(behindButton, behind);
    }
}
