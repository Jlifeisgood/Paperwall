using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
using System.Windows.Forms;

// Tray icon: wallpaper on/off, lyric style, language, autostart, exit. The menu is rebuilt when the language changes.
static class Tray
{
    public static readonly string[] StyleIds = { "auto", "spotify", "poster", "duo", "stack", "book", "chat", "neon", "karaoke", "vinyl", "terminal", "pulse", "grains", "horizon", "clip" };

    static string GetStyle() => Cfg.Load()["style"]?.GetValue<string>() ?? "auto";
    static void SetStyle(string s) { Cfg.Set("style", s); Program.Log("lyric style: " + s); }
    static void SetArtistStyle(string? id)
    {
        var a = Program.CurrentArtist; if (a == "") return;
        try
        {
            var n = Cfg.Load(); var m = n["artist_styles"]?.AsObject() ?? new JsonObject(); if (id == null) m.Remove(a); else m[a] = id; n["artist_styles"] = m; Cfg.Save(n);
            Program.Log($"style for artist \"{a}\": {id ?? "auto"}");
        }
        catch (Exception e) { Program.Log("artist style: error " + e.Message); }
    }
    // manual per-song correction on top of the automatic one: song_offsets["artist|title"] (seconds, positive = lyrics later)
    public static void Nudge(double d)
    {
        var key = Program.CurrentArtist + "|" + Program.CurrentTitle; if (key == "|") return; if (WordTiming.Aligned) key += "|w";   // corrections of exact times are kept apart
        try
        {
            var n = Cfg.Load(); var m = n["song_offsets"]?.AsObject() ?? new JsonObject(); double cur = m[key]?.GetValue<double>() ?? 0; m[key] = Math.Round(cur + d, 2); n["song_offsets"] = m; Cfg.Save(n);
            Program.Log($"lyrics offset for \"{key}\": {cur + d:+0.00;-0.00} s");
        }
        catch (Exception e) { Program.Log("offset: error " + e.Message); }
    }
    static void SetAutoStart(bool on)
    {
        if (!on || Program.RunArgs.Length != 3) { Autostart.Disable(); return; }
        bool installed = Program.RunArgs[1].EndsWith("Paperwall-Wallpaper.exe", StringComparison.OrdinalIgnoreCase);
        Autostart.Enable(installed ? "" : $"--run \"{Program.RunArgs[1]}\" \"{Program.RunArgs[2]}\"");
    }
    static Icon MakeIcon()
    {
        using var bm = new Bitmap(32, 32); using var g = Graphics.FromImage(bm); g.SmoothingMode = SmoothingMode.AntiAlias;
        using var br = new LinearGradientBrush(new Rectangle(0, 0, 32, 32), Color.FromArgb(255, 200, 120), Color.FromArgb(150, 70, 200), 60f);
        g.FillEllipse(br, 2, 2, 28, 28); using var pen = new Pen(Color.FromArgb(230, 255, 255, 255), 2.5f); g.DrawArc(pen, 9, 9, 14, 14, 200, 280);
        return Icon.FromHandle(bm.GetHicon());
    }

    static NotifyIcon ni = null!; static bool wallOn = true;
    static ContextMenuStrip Build()
    {
        var menu = new ContextMenuStrip();
        var on = new ToolStripMenuItem(Loc.Tr("wall_on")) { Checked = wallOn, CheckOnClick = true };
        on.CheckedChanged += (_, _) => { wallOn = on.Checked; Sfx.Play(wallOn ? "on" : "off"); Program.SetWall(on.Checked); };
        menu.Items.Add(on);
        var st = new ToolStripMenuItem(Loc.Tr("style"));
        var cur = GetStyle();
        foreach (var id in StyleIds)
        {
            var it = new ToolStripMenuItem(Loc.Tr("s_" + id)) { Checked = cur == id, Tag = id };
            it.Click += (_, _) => { SetStyle(id); foreach (ToolStripMenuItem o in st.DropDownItems) o.Checked = (string)o.Tag! == id; };
            st.DropDownItems.Add(it);
        }
        menu.Items.Add(st);
        var art = new ToolStripMenuItem(Loc.Tr("artist_style"));
        art.DropDownOpening += (_, _) => art.Text = string.Format(Loc.Tr("artist_style_for"), Program.CurrentArtist == "" ? "—" : Program.CurrentArtist);
        foreach (var id in StyleIds) { if (id == "auto") continue; var ai = new ToolStripMenuItem(Loc.Tr("s_" + id)); ai.Click += (_, _) => SetArtistStyle(id); art.DropDownItems.Add(ai); }
        var reset = new ToolStripMenuItem(Loc.Tr("artist_reset")); reset.Click += (_, _) => SetArtistStyle(null); art.DropDownItems.Add(reset);
        menu.Items.Add(art);
        var ne = new ToolStripMenuItem(Loc.Tr("nudge_early")); ne.Click += (_, _) => Nudge(-0.25); menu.Items.Add(ne);
        var nl = new ToolStripMenuItem(Loc.Tr("nudge_late")); nl.Click += (_, _) => Nudge(+0.25); menu.Items.Add(nl);
        bool imm = Cfg.Load()["hide_ui_during_song"]?.GetValue<bool>() ?? true; Immersive.Enabled = imm;
        var immI = new ToolStripMenuItem(Loc.Tr("hide_ui")) { Checked = imm, CheckOnClick = true };
        immI.CheckedChanged += (_, _) => { Immersive.Enabled = immI.Checked; Cfg.Set("hide_ui_during_song", immI.Checked); };
        menu.Items.Add(immI);
        var snd = new ToolStripMenuItem(Loc.Tr("sounds")) { Checked = Sfx.Enabled, CheckOnClick = true };
        snd.CheckedChanged += (_, _) => { Sfx.Enabled = snd.Checked; Cfg.Set("sounds", snd.Checked); Sfx.Play("on"); }; menu.Items.Add(snd);
        if (WordTiming.Ready)
        {
            var wt = new ToolStripMenuItem(Loc.Tr("word_timing")) { Checked = WordTiming.Enabled, CheckOnClick = true };
            wt.CheckedChanged += (_, _) => { WordTiming.Switch(wt.Checked); Cfg.Set("word_timing", wt.Checked); Program.ReloadLyrics = true; Program.Log("words: " + (wt.Checked ? "on" : "off")); }; menu.Items.Add(wt);
        }
        var lang = new ToolStripMenuItem(Loc.Tr("language"));
        string saved = Cfg.Load()["language"]?.GetValue<string>() ?? "auto";
        var la = new ToolStripMenuItem(Loc.Tr("language_auto")) { Checked = saved == "auto" }; la.Click += (_, _) => SetLanguage("auto"); lang.DropDownItems.Add(la);
        foreach (var (code, native) in Loc.Languages) { var li = new ToolStripMenuItem(native) { Checked = saved == code }; li.Click += (_, _) => SetLanguage(code); lang.DropDownItems.Add(li); }
        menu.Items.Add(lang);
        var auto = new ToolStripMenuItem(Loc.Tr("autostart")) { Checked = Autostart.IsOn(), CheckOnClick = true, Enabled = Program.RunArgs.Length == 3 };
        auto.CheckedChanged += (_, _) => SetAutoStart(auto.Checked);
        menu.Items.Add(auto);
        menu.Items.Add(Loc.Tr("open_log"), null, (_, _) => System.Diagnostics.Process.Start(Path.Combine(Safe.Win, "explorer.exe"), Cfg.Dir));
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Loc.Tr("exit"), null, (_, _) => { Program.SetWall(false); ni.Visible = false; Program.Log("exit from tray"); Environment.Exit(0); });
        return menu;
    }
    static void SetLanguage(string code) { Cfg.Set("language", code); ni.Text = Loc.Tr("tip"); ni.ContextMenuStrip = Build(); Program.Log("language: " + code); }

    public static void Start()
    {
        var t = new Thread(() =>
        {
            Application.EnableVisualStyles();
            ni = new NotifyIcon { Icon = MakeIcon(), Text = Loc.Tr("tip"), Visible = true };
            ni.ContextMenuStrip = Build();
            ni.DoubleClick += (_, _) => { wallOn = !wallOn; Sfx.Play(wallOn ? "on" : "off"); Program.SetWall(wallOn); ni.ContextMenuStrip = Build(); };
            Application.Run();
        }) { IsBackground = true, Name = "tray" };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }
}


