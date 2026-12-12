using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Microsoft.Win32;

// Tray icon: wallpaper on/off, lyric style, language, autostart, exit. The menu is rebuilt when the language changes.
static class Tray
{
    public static readonly string[] StyleIds = { "auto", "spotify", "poster", "duo", "stack", "book", "chat" };
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "Pepel-wallpaper", RunNameOld = "Пепел-обои";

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
    static void Nudge(double d)
    {
        var key = Program.CurrentArtist + "|" + Program.CurrentTitle; if (key == "|") return;
        try
        {
            var n = Cfg.Load(); var m = n["song_offsets"]?.AsObject() ?? new JsonObject(); double cur = m[key]?.GetValue<double>() ?? 0; m[key] = Math.Round(cur + d, 2); n["song_offsets"] = m; Cfg.Save(n);
            Program.Log($"lyrics offset for \"{key}\": {cur + d:+0.00;-0.00} s");
        }
        catch (Exception e) { Program.Log("offset: error " + e.Message); }
    }
    static bool AutoStartOn() { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue(RunName) != null || k?.GetValue(RunNameOld) != null; }
    static void SetAutoStart(bool on)
    {
        const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        using var k = Registry.CurrentUser.OpenSubKey(RunKey, true)!; using var a = Registry.CurrentUser.CreateSubKey(Approved);
        k.DeleteValue(RunNameOld, false);
        if (on && Program.RunArgs.Length == 3)
        {
            var cmd = $"\"{Environment.ProcessPath}\"";
            k.SetValue(RunName, cmd + (Program.RunArgs[1].EndsWith("Paperwall-Wallpaper.exe", StringComparison.OrdinalIgnoreCase) ? "" : $" --run \"{Program.RunArgs[1]}\" \"{Program.RunArgs[2]}\""));
            a.SetValue(RunName, new byte[] { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, RegistryValueKind.Binary);   // Windows 11 only runs entries it has an "enabled" record for
            RunSchtasks($"/Create /TN \"Paperwall\" /TR \"\\\"{Environment.ProcessPath}\\\"\" /SC ONLOGON /DELAY 0000:10 /F");   // second, more reliable trigger; a mutex keeps a single instance
            Program.Log("autostart on");
        }
        else { k.DeleteValue(RunName, false); a.DeleteValue(RunName, false); RunSchtasks("/Delete /TN \"Paperwall\" /F"); Program.Log("autostart off"); }
    }
    static void RunSchtasks(string args)
    {
        try { using var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false }); p?.WaitForExit(8000); } catch (Exception e) { Program.Log("schtasks: " + e.Message); }
    }    static Icon MakeIcon()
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
        on.CheckedChanged += (_, _) => { wallOn = on.Checked; Program.SetWall(on.Checked); };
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
        var lang = new ToolStripMenuItem(Loc.Tr("language"));
        string saved = Cfg.Load()["language"]?.GetValue<string>() ?? "auto";
        var la = new ToolStripMenuItem(Loc.Tr("language_auto")) { Checked = saved == "auto" }; la.Click += (_, _) => SetLanguage("auto"); lang.DropDownItems.Add(la);
        foreach (var (code, native) in Loc.Languages) { var li = new ToolStripMenuItem(native) { Checked = saved == code }; li.Click += (_, _) => SetLanguage(code); lang.DropDownItems.Add(li); }
        menu.Items.Add(lang);
        var auto = new ToolStripMenuItem(Loc.Tr("autostart")) { Checked = AutoStartOn(), CheckOnClick = true, Enabled = Program.RunArgs.Length == 3 };
        auto.CheckedChanged += (_, _) => SetAutoStart(auto.Checked);
        menu.Items.Add(auto);
        menu.Items.Add(Loc.Tr("open_log"), null, (_, _) => System.Diagnostics.Process.Start("explorer.exe", Cfg.Dir));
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
            ni.DoubleClick += (_, _) => { wallOn = !wallOn; Program.SetWall(wallOn); ni.ContextMenuStrip = Build(); };
            Application.Run();
        }) { IsBackground = true, Name = "tray" };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }
}


