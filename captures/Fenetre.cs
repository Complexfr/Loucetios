using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Loucetios.Core;
using Loucetios.UI;

/// <summary>
/// Usage : Fenetre.exe dossier-des-images. Code de sortie 1 si un bouton ou un texte dépasse de la fenêtre, ou si l'auto-test échoue.
/// Copié sous le nom DCS.exe, le même programme joue le rôle de DCS pour l'auto-test.
/// </summary>
static class Fenetre
{
    static string _root;

    [STAThread]
    static int Main(string[] args)
    {
        if (System.Diagnostics.Process.GetCurrentProcess().ProcessName == "DCS") return FakeDcs(args);
        string images = Directory.CreateDirectory(args[0]).FullName;
        _root = Path.Combine(Path.GetTempPath(), "loucetios-" + Guid.NewGuid().ToString("N"));
        Invent();
        Application.EnableVisualStyles();
        // Sans Application.Run, DoEvents retire le contexte qui ramène les événements sur le fil de la fenêtre.
        WindowsFormsSynchronizationContext.AutoInstall = false;
        System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        int faults = 0;
        foreach (string code in Lang.Codes)
        {
            Languages.Use(code);
            using (var form = new MainForm(Scan) { StartPosition = FormStartPosition.Manual, Location = new Point(0, 0), TopMost = true })
            {
                form.Show();
                Wait(2500);
                var views = Field<RadioButton[]>(form, "_views");
                for (int i = 0; i < views.Length; i++)
                {
                    views[i].Checked = true;
                    Wait(400);
                    Shoot(form, Path.Combine(images, code + "-" + i + ".png"));
                    foreach (string fault in Outside(form)) { Console.WriteLine(code + ", page " + i + " : " + fault); faults++; }
                }
            }
        }
        faults += AutoTests(images);
        faults += Actions();
        Directory.Delete(_root, true);
        Console.WriteLine(faults + " élément(s) hors de la fenêtre");
        return faults == 0 ? 0 : 1;
    }

    static T Field<T>(MainForm form, string name) { return (T)typeof(MainForm).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form); }

    /// <summary>Lance l'auto-test depuis la fenêtre : arrêté en route, puis batterie complète, puis auto-test rapide.</summary>
    static int AutoTests(string images)
    {
        int faults = 0;
        Action<bool, string> ok = (good, what) => { Console.WriteLine((good ? "OK     " : "ÉCHEC  ") + what); if (!good) faults++; };
        string dcs = Path.Combine(_root, "DCS World"), saved = Path.Combine(_root, "Saved", "DCS"), options = Path.Combine(saved, "Config", "options.lua");
        Directory.CreateDirectory(Path.Combine(dcs, "bin"));
        Directory.CreateDirectory(Path.Combine(dcs, "Mods", "terrains", "Caucasus"));
        File.Copy(typeof(Fenetre).Assembly.Location, Path.Combine(dcs, "bin", "DCS.exe"));
        Func<string> game = () => string.Join("|", Directory.GetFiles(dcs, "*", SearchOption.AllDirectories).Select(f => f + File.GetLastWriteTimeUtc(f).Ticks));
        string before = File.ReadAllText(options), install = game();
        foreach (string run in new[] { "fr arrêt", "fr batterie", "en batterie", "es batterie", "fr rapide" })
        {
            File.WriteAllText(options, before);
            Languages.Use(run.Substring(0, 2));
            bool stop = run.EndsWith("arrêt"), battery = run.EndsWith("batterie");
            string image = Path.Combine(images, run.Replace(' ', '-'));
            Console.WriteLine("--- " + run);
            using (var form = new MainForm(Scan) { StartPosition = FormStartPosition.Manual, Location = new Point(0, 0), TopMost = true })
            {
                form.Show();
                Wait(2500);
                Field<RadioButton[]>(form, "_views")[2].Checked = true;
                Wait(300);
                Field<Button>(form, battery ? "_battery" : "_auto").PerformClick();
                Wait(stop ? 6000 : 15000);
                if (stop) Field<Button>(form, "_stopAuto").PerformClick(); else Shoot(form, image + "-1.png");
                for (int i = 0; i < 240 && Field<object>(form, "_testing") != null; i++) Wait(500);
                ok(Field<object>(form, "_testing") == null, "auto-test terminé");
                string text = Field<Label>(form, "_autoResult").Text, after = File.ReadAllText(options);
                Console.WriteLine(text);
                if (stop) ok(after == before && text.StartsWith("Auto-test arrêté"), "arrêt : options d'origine remises");
                else
                {
                    ok(after.Contains("[\"visibRange\"] = \"Medium\"") && after.Contains("[\"shadows\"] = 2") && after.Contains("[\"clouds\"] = 1"), "réglages qui comptent appliqués");
                    ok(after.Contains("[\"water\"] = 2") && after.Contains("[\"sync\"] = true") && after.Contains("[\"maxFPS\"] = 180"), "le reste est inchangé");
                    if (battery) ok(Field<Label>(form, "_autoLoads").Text.Split('\n').Count(line => line.Contains(" > ")) == 4, "quatre charges mesurées avant et après");
                    Console.WriteLine(Field<Label>(form, "_autoLoads").Text);
                    Shoot(form, image + "-2.png");
                    foreach (string fault in Outside(form)) ok(false, fault);
                }
                ok(!Directory.GetFiles(saved, "*autotest*", SearchOption.AllDirectories).Any(), "aucun fichier de l'auto-test ne reste");
                ok(game() == install, "installation du jeu intacte");
            }
        }
        return faults;
    }

    /// <summary>Boutons qui n'ouvrent aucune boîte de dialogue quand tout va bien, et reprise du mode vol après une coupure.</summary>
    static int Actions()
    {
        int faults = 0;
        Action<bool, string> ok = (good, what) => { Console.WriteLine((good ? "OK     " : "ÉCHEC  ") + what); if (!good) faults++; };
        string saved = Path.Combine(_root, "Saved", "DCS"), options = Path.Combine(saved, "Config", "options.lua"), before = File.ReadAllText(options), trial = ScanResult.Data("essais.tsv");
        Console.WriteLine("--- actions");
        Languages.Use("fr");
        // Une boîte de dialogue bloquerait la fenêtre : arrêter au lieu d'attendre.
        using (new System.Threading.Timer(_ => { Console.WriteLine("ÉCHEC  une boîte de dialogue ou un blocage arrête les actions"); Environment.Exit(1); }, null, 90000, -1))
        using (var form = new MainForm(Scan) { StartPosition = FormStartPosition.Manual, Location = new Point(0, 0), TopMost = true })
        {
            form.Show();
            Wait(2500);
            Field<RadioButton[]>(form, "_usages")[1].Checked = true;
            Wait(300);
            Field<Button>(form, "_apply").PerformClick();
            Wait(500);
            string headline = Field<Label>(form, "_headline").Text;
            ok(headline == "Vos réglages correspondent déjà à ce profil", "VR, tout appliqué : " + headline);
            Field<Button>(form, "_undo").PerformClick();
            Wait(500);
            ok(File.ReadAllText(options) == before, "annulation depuis la fenêtre");

            // Le joueur a changé dans DCS le réglage en cours d'essai
            File.WriteAllText(options, before.Replace("[\"water\"] = 2", "[\"water\"] = 1"));
            Directory.CreateDirectory(Path.GetDirectoryName(trial));
            File.WriteAllText(trial, "LOUCETIOS-ESSAIS 1\n40\t" + Clock.ToUnix(DateTime.Now.AddDays(-1)) + "\ngraphics.water\t2\t0\t0\tencours\ngraphics.clouds\t9\t0\t0\tattente\n");
            Field<RadioButton[]>(form, "_views")[3].Checked = true;
            Field<Button>(form, "_refreshFlights").PerformClick();
            Wait(300);
            Field<Button>(form, "_trial").PerformClick();
            Wait(300);
            ok(File.ReadAllText(trial).Contains("graphics.water\t2\t0\t0\tpasse"), "recherche guidée : réglage changé par le joueur passé");
            File.WriteAllText(trial, File.ReadAllText(trial).Replace("\tpasse\r\ngraphics.clouds", "\tencours\r\ngraphics.clouds"));
            Field<Button>(form, "_stopTrial").PerformClick();
            Wait(300);
            ok(!File.Exists(trial) && File.ReadAllText(options).Contains("[\"water\"] = 1"), "recherche guidée : s'arrête, valeur du joueur gardée");
            File.WriteAllText(options, before);
        }

        string state = Path.Combine(_root, "mode-vol.txt"), power = Loucetios.Windows.Tweaks.Power();
        try { Loucetios.Windows.Tweaks.BestPower(); }
        catch (Exception e) { Console.WriteLine("Mode d'alimentation non testé ici : " + e.Message); return faults; }
        Console.WriteLine("Alimentation : " + power + ", puis " + Loucetios.Windows.Tweaks.Power());
        File.WriteAllText(state, power + "\n"); // session coupée : le mode d'origine est dans ce fichier
        var mode = new Loucetios.Windows.FlightMode(state);
        mode.Run(Scan().Dcs[0], new List<string>(), true, true, text => { });
        ok(Loucetios.Windows.Tweaks.Power() == power && !mode.Pending, "mode vol après une coupure : mode d'alimentation d'origine remis");
        return faults;
    }

    /// <summary>Faux DCS : répond aux ordres comme le script de l'auto-test, avec un temps par image qui dépend des options.</summary>
    static int FakeDcs(string[] args)
    {
        string saved = args.Length == 0 ? "" : Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "Saved", args[args.Length - 1]));
        string order = Path.Combine(saved, "Logs", "loucetios-autotest-ordre.txt"), result = Path.Combine(saved, "Logs", "loucetios-autotest-resultat.tsv"), hook = Path.Combine(saved, "Scripts", "Hooks", "loucetios_autotest.lua");
        if (args.Length == 0) { System.Threading.Thread.Sleep(8000); return 0; } // lancé par le mode vol
        if (!args.Contains("--no-launcher") || !File.Exists(hook)) return 1;
        File.Delete(hook);
        var c = System.Globalization.CultureInfo.InvariantCulture;
        int last = 0;
        for (DateTime end = DateTime.UtcNow.AddMinutes(4); DateTime.UtcNow < end; System.Threading.Thread.Sleep(100))
        {
            string[] l;
            try { l = File.ReadAllLines(order); } catch (IOException) { continue; }
            if (l.Length < 5 || int.Parse(l[2]) <= last) continue;
            last = int.Parse(l[2]);
            if (l[3] == "fin") { File.AppendAllText(result, "E\t" + last + "\tfin\n"); return 0; }
            int level = int.Parse(l[3].Split(' ')[1]);
            if (!File.Exists(Path.Combine(saved, "Missions", "loucetios_autotest" + (level == 0 ? "" : "_" + level) + ".miz"))) return 3;
            var set = l.Skip(4).Where(x => x.Contains("\t")).Select(x => x.Split('\t')).ToDictionary(x => x[0], x => x[1]);
            double ms = 14 + 6 * level + 2 * Array.IndexOf(new[] { "\"Low\"", "\"Medium\"", "\"High\"", "\"Ultra\"" }, set["graphics.visibRange"]) + double.Parse(set["graphics.shadows"], c) + 0.8 * double.Parse(set["graphics.clouds"], c);
            foreach (string scene in level == 0 ? new[] { "ville", "aerodrome", "nuages" } : new[] { "bataille", "flotte", "patrouilles" })
            {
                File.AppendAllText(result, "E\t" + last + "\t" + scene + "\n");
                System.Threading.Thread.Sleep(250);
                File.AppendAllText(result, "S\t" + last + "\t" + scene + "\t1\t2\t" + string.Join(",", Enumerable.Repeat(ms.ToString("0.00", c), 200)) + "\n");
            }
            File.AppendAllText(result, "F\t" + last + "\n");
        }
        return 2;
    }

    static void Shoot(MainForm form, string file)
    {
        using (var b = new Bitmap(form.Width, form.Height))
        {
            using (var g = Graphics.FromImage(b)) g.CopyFromScreen(form.Location, Point.Empty, b.Size);
            b.Save(file, ImageFormat.Png);
        }
    }

    static void Wait(int ms)
    {
        for (DateTime end = DateTime.UtcNow.AddMilliseconds(ms); DateTime.UtcNow < end; System.Threading.Thread.Sleep(10)) Application.DoEvents();
    }

    static IEnumerable<string> Outside(Control parent)
    {
        foreach (Control c in parent.Controls)
        {
            if (!c.Visible) continue;
            if ((c is Label || c is ButtonBase || c is ComboBox) && c.Text != "" && !parent.ClientRectangle.Contains(c.Bounds)) yield return c.Text + " " + c.Bounds + " dans " + parent.ClientRectangle;
            var grid = c as DataGridView;
            if (grid != null)
                foreach (DataGridViewRow row in grid.Rows)
                    foreach (DataGridViewCell cell in row.Cells)
                    {
                        string text = cell.Value as string;
                        if (string.IsNullOrEmpty(text) || Lang.Code == "zh") continue; // le chinois se coupe entre deux caractères
                        string word = text.Split(' ', '\n').OrderByDescending(w => w.Length).First();
                        if (TextRenderer.MeasureText(word, cell.InheritedStyle.Font, Size.Empty, TextFormatFlags.NoPadding).Width + cell.InheritedStyle.Padding.Horizontal > cell.Size.Width) yield return "colonne « " + cell.OwningColumn.HeaderText + " » trop étroite pour " + word;
                    }
            foreach (string s in Outside(c)) yield return s;
        }
    }

    static ScanResult Scan()
    {
        var r = new ScanResult
        {
            Pc = new PcInfo
            {
                CpuName = "AMD Ryzen 5 7600 6-Core Processor", Cores = 6, Threads = 12, GpuName = "NVIDIA GeForce RTX 4070", VramGb = 12, RamGb = 32, RamType = "DDR5", RamMhz = 4800, RamSticks = 1,
                ScreenWidth = 2560, ScreenHeight = 1440, RefreshHz = 60, MaxRefreshHz = 144, Windows = "Windows 11", MemoryIntegrity = true, PowerModeIsBest = false, PowerMode = "Balanced", ResizableBar = false
            }
        };
        r.Dcs.Add(new DcsInstall { InstallDir = Path.Combine(_root, "DCS World"), ConfigDir = Path.Combine(_root, "Saved", "DCS"), Version = "2.9.0.0", ShaderCacheMb = 812, ExportScripts = new List<string> { "TacviewGameExport", "DcsSrsExport", "exemple" }, DriveKind = "SSD", FreeGb = 200 });
        return r;
    }

    static void Write(string path, string text)
    {
        path = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, text);
    }

    static void Invent()
    {
        string[] steps = { "clouds", "water", "SSAO", "SSLR", "SSS", "shadows", "secondaryShadows", "volumetricLights", "cockpitGI", "heatBlr", "motionBlur", "DOF", "LensEffects", "rainDroplets", "flatTerrainShadows", "textures" };
        string combo = ":combo({" + string.Join(",", Enumerable.Range(0, 5).Select(i => "x:Value(" + i + ")")) + "})\n";
        Write(Path.Combine("DCS World", "MissionEditor", "modules", "Options", "optionsDb.lua"),
            string.Concat(steps.Select(s => "graphics('" + s + "')" + combo)) +
            "graphics('visibRange'):combo({x:Value('Low'),x:Value('Medium'),x:Value('High'),x:Value('Ultra')})\n" +
            "graphics('civTraffic'):combo({x:Value(''),x:Value('low'),x:Value('high')})\ngraphics('sync'):checkbox()\n" +
            "graphics('forestDistanceFactor'):slider(Range(0.5, 1))\ngraphics('clutterMaxDistance'):slider(Range(0, 1500))\ngraphics('preloadRadius'):slider(Range(100, 150000))\n" +
            "VR('openxr_quadView'):checkbox()\nviewsCockpit('mirrors'):checkbox()\nviewsCockpit('avionicsMFDEveryFrame'):checkbox()\n");
        string saved = Path.Combine("Saved", "DCS");
        Write(Path.Combine(saved, "Config", "options.lua"),
            "options = {\n\t[\"graphics\"] = {\n" + string.Concat(steps.Select(s => "\t\t[\"" + s + "\"] = " + (s == "flatTerrainShadows" ? 0 : s == "shadows" ? 4 : s == "clouds" || s == "LensEffects" ? 3 : s == "water" || s == "SSAO" || s == "heatBlr" || s == "textures" ? 2 : 1) + ",\n")) +
            "\t\t[\"visibRange\"] = \"Ultra\",\n\t\t[\"civTraffic\"] = \"high\",\n\t\t[\"sync\"] = true,\n\t\t[\"forestDistanceFactor\"] = 1,\n\t\t[\"clutterMaxDistance\"] = 1000,\n\t\t[\"preloadRadius\"] = 150000,\n\t\t[\"maxFPS\"] = 180,\n\t\t[\"width\"] = 2560,\n\t\t[\"height\"] = 1440,\n\t},\n" +
            "\t[\"views\"] = {\n\t\t[\"cockpit\"] = {\n\t\t\t[\"mirrors\"] = true,\n\t\t\t[\"avionicsMFDEveryFrame\"] = true,\n\t\t},\n\t},\n\t[\"VR\"] = {\n\t\t[\"enable\"] = false,\n\t\t[\"openxr_quadView\"] = false,\n\t},\n}\n");
        Write(Path.Combine(saved, "Scripts", "Export.lua"), "dofile(lfs.writedir()..[[Scripts\\exemple_export.lua]])\ndofile(lfs.writedir()..[[Scripts\\TacviewGameExport.lua]])\n");
        Write(Path.Combine(saved, "Logs", "dcs.log"), "2026-01-01 10:00:00.000 ERROR   EXEMPLE (Main): erreur inventée\n");
        double start = Clock.ToUnix(DateTime.Now.AddHours(-2));
        for (int f = 0; f < 2; f++)
        {
            var random = new Random(f);
            var c = System.Globalization.CultureInfo.InvariantCulture;
            var rows = Enumerable.Range(0, 300).Select(s => "F\t" + (start + f * 1800 + s).ToString("0", c) + "\t" + string.Join(",", Enumerable.Range(0, 40).Select(i => random.Next(20, 30 - f * 3).ToString(c))) + "\n");
            Write(Path.Combine(saved, "Logs", "loucetios-fps-" + f + ".tsv"), "LOUCETIOS-FPS 1\nmission\tExemple\nmulti\ttrue\n" + string.Concat(rows));
        }
    }
}
