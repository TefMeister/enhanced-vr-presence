// Hotkeys.cs -- Enhanced VR Presence (2026-12-06): F and the number keys. Tefa: "f - fly on/off. grip zones and other zones where
// hand reacts to an activation zone - to have number hotkeys from 1 to 0, so i can quickly move between them and set them
// myselt - for example put 1 on the Lemi to be slide left side and 1 on shotgun to be shell insert well - i really don't need
// any in game gameplay input other than WASD movement and mouse look".
//
// The numbers are PER GUN and set by Tefa: with a zone open, Ctrl + a number puts that number on it (taken off any other zone
// of that gun); the number alone opens its zone. They work with this window in front and with the game in front (Play.cs
// keeps them from the game). Kept in Documents\Enhanced VR Presence\hotkeys.json: { "3046": { "1": "slide-left", ... } }.
using System;
using System.Collections.Generic;
using System.IO;

static class Hotkeys {
    static string FilePath { get { return Path.Combine(Path.GetDirectoryName(Setup.Root), "hotkeys.json"); } }
    static Dictionary<string, object> all;
    static string pathUsed;

    static Dictionary<string, object> All(string path = null) {
        string p = path ?? FilePath;
        if (all != null && pathUsed == p) return all;
        pathUsed = p;
        try { all = File.Exists(p) ? Json.Obj(Json.Parse(File.ReadAllText(p))) : null; } catch (Exception) { all = null; }
        if (all == null) all = new Dictionary<string, object>();
        return all;
    }
    static Dictionary<string, object> Gun(int gun, bool make, string path = null) {
        var a = All(path); object g;
        var d = a.TryGetValue(gun.ToString(), out g) ? Json.Obj(g) : null;
        if (d == null && make) { d = new Dictionary<string, object>(); a[gun.ToString()] = d; }
        return d;
    }
    static void Save(string path = null) {
        string p = path ?? FilePath;
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            string tmp = p + ".evp-new";
            File.WriteAllText(tmp, Json.Write(All(path)));
            if (File.Exists(p)) File.Replace(tmp, p, null); else File.Move(tmp, p);
        } catch (Exception) { }
    }

    // the zone on a number key (1..10, 10 = the 0 key) for a gun; null = none
    public static string RowFor(int gun, int n, string path = null) {
        var d = Gun(gun, false, path); object v;
        return d != null && d.TryGetValue(n.ToString(), out v) ? Json.Str(v) : null;
    }
    // the number on a zone for a gun; 0 = none
    public static int NumberFor(int gun, string row, string path = null) {
        var d = Gun(gun, false, path);
        if (d == null) return 0;
        foreach (var kv in d) if (Json.Str(kv.Value) == row) { int n; if (int.TryParse(kv.Key, out n)) return n; }
        return 0;
    }
    // put number n on a zone of a gun: the zone's old number and the number's old zone both go
    public static void Assign(int gun, int n, string row, string path = null) {
        var d = Gun(gun, true, path);
        var drop = new List<string>();
        foreach (var kv in d) if (Json.Str(kv.Value) == row || kv.Key == n.ToString()) drop.Add(kv.Key);
        foreach (var k in drop) d.Remove(k);
        d[n.ToString()] = row;
        Save(path);
    }
    // the number a key stands for: 1..9, the 0 key = 10; 0 = not a number key (virtual-key codes 0x30..0x39)
    public static int NumberOfKey(int vk) { return vk >= 0x31 && vk <= 0x39 ? vk - 0x30 : vk == 0x30 ? 10 : 0; }
    public static string KeyName(int n) { return n == 10 ? "0" : n.ToString(); }
}
