// Term.cs -- Enhanced VR Presence: the terminal look (Tefa, 2026-12-06: "if possible, please make it the whole app look like
// these sessions here, matrix and fallout 3 terminals themed"). Green on black, one monospace font, nothing that moves (the
// family rule for helper windows: no animations, no scan lines; they cost VR frames when shown through Window View).
//
// The kit (kit\Skin.cs) is a COPY of hand-poser-vr's and is not edited here: its slider keeps its own colours in static
// fields, so Kit() sets those few for this window's process only. Every other colour in the app comes from here.
using System;
using System.Drawing;
using System.Reflection;

static class Term {
    public static readonly Color Back = Color.FromArgb(3, 9, 4);
    public static readonly Color BoxTint = Color.FromArgb(255, 7, 20, 9);         // a band's box (solid: no picture behind it)
    public static readonly Color Ink = Color.FromArgb(96, 255, 128);
    public static readonly Color Dim = Color.FromArgb(46, 160, 74);
    public static readonly Color Off = Color.FromArgb(44, 150, 70);               // a greyed-out button's words: a slightly darker green (Tefa 2026-12-06)
    public static readonly Color OffEdge = Color.FromArgb(22, 72, 34);            // and its edge
    public static readonly Color Good = Color.FromArgb(96, 255, 128);
    public static readonly Color Warn = Color.FromArgb(240, 190, 60);              // amber, as the Fallout terminals
    public static readonly Color Bad = Color.FromArgb(255, 110, 80);
    public static readonly Color ButtonBack = Color.FromArgb(8, 32, 13);
    public static readonly Color Edge = Color.FromArgb(36, 130, 60);
    public static readonly Color Lit = Color.FromArgb(28, 96, 44);                 // the open tab, the move under way
    public static readonly Color Help = Color.FromArgb(200, 160, 0);              // HELP & INFO's text: dark yellow, bold
    public const string FONT = "Consolas";

    public static Font F(float size) { return new Font(FONT, size); }
    public static Font Bold(float size) { return new Font(FONT, size, FontStyle.Bold); }

    // the kit's slider in green: its static colours, for this process only
    public static void Kit() {
        Set(typeof(FancySlider), "TrackBack", Color.FromArgb(4, 14, 6));
        Set(typeof(FancySlider), "TrackEdge", Edge);
        Set(typeof(FancySlider), "FillA", Color.FromArgb(40, 200, 90));
        Set(typeof(FancySlider), "FillB", Ink);
        Set(typeof(FancySlider), "ThumbFace", Color.FromArgb(200, 255, 210));
        Set(typeof(FancySlider), "Off", Color.FromArgb(30, 70, 40));
    }
    static void Set(Type t, string name, Color c) {
        try { var f = t.GetField(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic); if (f != null) f.SetValue(null, c); } catch (Exception) { }
    }
}
