using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Microsoft.Win32;

// Значок в трее: вкл/выкл обои, стиль текста, автозапуск, выход
static class Tray
{
    static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pepel");
    static string SettingsPath => Path.Combine(Dir, "настройки.json");
    public static readonly (string id, string name)[] Styles = { ("auto", "Авто (по темпу песни)"), ("spotify", "Как в Spotify (прокрутка строк)"), ("poster", "Постер (слово + эмодзи)"), ("duo", "Дуотон (слово на цветном фоне)"), ("stack", "Стопка слов"), ("book", "Книга (маркер по словам)"), ("chat", "Чат (пузыри)") };
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "Пепел-обои";

    static string GetStyle()
    {
        try { return JsonNode.Parse(File.ReadAllText(SettingsPath))?["стиль"]?.GetValue<string>() ?? "poster"; } catch { return "poster"; }
    }
    static void SetStyle(string s)
    {
        try
        {
            var n = File.Exists(SettingsPath) ? JsonNode.Parse(File.ReadAllText(SettingsPath))!.AsObject() : new JsonObject();
            n["стиль"] = s; File.WriteAllText(SettingsPath, n.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            Program.Log("стиль текста: " + s);
        }
        catch (Exception e) { Program.Log("стиль: ошибка " + e.Message); }
    }
    static void SetBool(string key, bool v)
    {
        try { var n = File.Exists(SettingsPath) ? JsonNode.Parse(File.ReadAllText(SettingsPath))!.AsObject() : new JsonObject(); n[key] = v; File.WriteAllText(SettingsPath, n.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })); }
        catch (Exception e) { Program.Log("настройка: ошибка " + e.Message); }
    }
    static void SetArtistStyle(string? id)
    {
        var a = Program.CurrentArtist; if (a == "") return;
        try
        {
            var n = File.Exists(SettingsPath) ? JsonNode.Parse(File.ReadAllText(SettingsPath))!.AsObject() : new JsonObject();
            var m = n["стили_исполнителей"]?.AsObject() ?? new JsonObject(); if (id == null) m.Remove(a); else m[a] = id; n["стили_исполнителей"] = m;
            File.WriteAllText(SettingsPath, n.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
            Program.Log($"стиль для исполнителя «{a}»: {id ?? "авто"}");
        }
        catch (Exception e) { Program.Log("стиль исполнителя: ошибка " + e.Message); }
    }
    static bool AutoStartOn() { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue(RunName) != null; }
    static void SetAutoStart(bool on)
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey, true)!;
        if (on && Program.RunArgs.Length == 3)
        {
            var exe = Environment.ProcessPath!;
            k.SetValue(RunName, $"\"{exe}\" --run \"{Program.RunArgs[1]}\" \"{Program.RunArgs[2]}\"");
            Program.Log("автозапуск включён");
        }
        else { k.DeleteValue(RunName, false); Program.Log("автозапуск выключен"); }
    }
    static Icon MakeIcon()
    {
        using var bm = new Bitmap(32, 32); using var g = Graphics.FromImage(bm); g.SmoothingMode = SmoothingMode.AntiAlias;
        using var br = new LinearGradientBrush(new Rectangle(0, 0, 32, 32), Color.FromArgb(255, 200, 120), Color.FromArgb(150, 70, 200), 60f);
        g.FillEllipse(br, 2, 2, 28, 28); using var pen = new Pen(Color.FromArgb(230, 255, 255, 255), 2.5f); g.DrawArc(pen, 9, 9, 14, 14, 200, 280);
        return Icon.FromHandle(bm.GetHicon());
    }

    public static void Start()
    {
        var t = new Thread(() =>
        {
            Application.EnableVisualStyles();
            var ni = new NotifyIcon { Icon = MakeIcon(), Text = "Paperwall — живые обои", Visible = true };
            var menu = new ContextMenuStrip();
            var on = new ToolStripMenuItem("Обои включены") { Checked = true, CheckOnClick = true };
            on.CheckedChanged += (_, _) => Program.SetWall(on.Checked);
            menu.Items.Add(on);
            var st = new ToolStripMenuItem("Стиль текста");
            foreach (var (id, name) in Styles)
            {
                var it = new ToolStripMenuItem(name) { Checked = GetStyle() == id, Tag = id };
                it.Click += (_, _) => { SetStyle(id); foreach (ToolStripMenuItem o in st.DropDownItems) o.Checked = (string)o.Tag! == id; };
                st.DropDownItems.Add(it);
            }
            menu.Items.Add(st);
            var art = new ToolStripMenuItem("Стиль для этого исполнителя");
            art.DropDownOpening += (_, _) => art.Text = "Стиль для исполнителя: " + (Program.CurrentArtist == "" ? "—" : Program.CurrentArtist);
            foreach (var (id, name) in Styles) { if (id == "auto") continue; var ai = new ToolStripMenuItem(name); ai.Click += (_, _) => SetArtistStyle(id); art.DropDownItems.Add(ai); }
            var reset = new ToolStripMenuItem("Сбросить (выбирать автоматически)"); reset.Click += (_, _) => SetArtistStyle(null); art.DropDownItems.Add(reset);
            menu.Items.Add(art);
            bool imm = true; try { imm = JsonNode.Parse(File.ReadAllText(SettingsPath))?["скрывать_интерфейс"]?.GetValue<bool>() ?? true; } catch { }
            Immersive.Enabled = imm;
            var immI = new ToolStripMenuItem("Прятать значки и панель во время песни") { Checked = imm, CheckOnClick = true };
            immI.CheckedChanged += (_, _) => { Immersive.Enabled = immI.Checked; SetBool("скрывать_интерфейс", immI.Checked); };
            menu.Items.Add(immI);
            var auto = new ToolStripMenuItem("Запускать при входе в Windows") { Checked = AutoStartOn(), CheckOnClick = true, Enabled = Program.RunArgs.Length == 3 };
            auto.CheckedChanged += (_, _) => SetAutoStart(auto.Checked);
            menu.Items.Add(auto);
            menu.Items.Add("Открыть папку с журналом", null, (_, _) => System.Diagnostics.Process.Start("explorer.exe", Dir));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Выход", null, (_, _) => { Program.SetWall(false); ni.Visible = false; Program.Log("выход из трея"); Environment.Exit(0); });
            ni.ContextMenuStrip = menu;
            ni.DoubleClick += (_, _) => on.Checked = !on.Checked;
            Application.Run();
        }) { IsBackground = true, Name = "tray" };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }
}





