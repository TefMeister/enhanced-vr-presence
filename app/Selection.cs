// Selection.cs -- Enhanced VR Presence, step 2 (plan 2026-12-06b, D3): ONE picked thing at a time, shared by every tab.
// Picking anything, anywhere (a zone's button, a key's mark, later a click in the game's picture, 2d) comes here: the
// selection is set and the tab that owns that kind comes to the front. The tab itself lights its row and the game its sphere.
partial class MainWindow {
    string selKind = "", selId = "";       // "zone" / "key" (later "pose", "shape", "holster"), and which one

    void Select(string kind, string id) {
        selKind = kind; selId = id;
        int tab = kind == "zone" ? 1 : kind == "key" ? 0 : -1;
        if (tab >= 0 && tab != tabNow) ShowTab(tab);
    }
}
