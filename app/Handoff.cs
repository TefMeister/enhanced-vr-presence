// Handoff.cs -- Enhanced VR Presence (2026-12-06): a second start of the app never runs beside the first (two copies both
// write evp.json; found 2026-12-06). It leaves one line in a small file, "show" or the setup file to load, and ends; the
// running window looks at that file twice a second (MainWindow.Tick), does what it says, comes to the front and deletes it.
using System;
using System.IO;

static class Handoff {
    public const string SHOW = "show";
    static string Path0 { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnhancedVRPresence", "handoff.txt"); } }

    public static void Send(string what) {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(Path0));
            File.WriteAllText(Path0, what ?? SHOW);
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // what a second start asked for, once (null = nothing)
    public static string Take() {
        try {
            if (!File.Exists(Path0)) return null;
            string s = File.ReadAllText(Path0).Trim();
            File.Delete(Path0);
            return s == "" ? SHOW : s;
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
        return null;
    }
}
