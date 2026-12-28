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

/// <summary>Usage : Fenetre.exe dossier-des-images. Code de sortie 1 si un bouton ou un texte dépasse de la fenêtre.</summary>
static class Fenetre
{
    static string _root;

    [STAThread]
    static int Main(string[] args)
    {
        string images = Directory.CreateDirectory(args[0]).FullName;
        _root = Path.Combine(Path.GetTempPath(), "loucetios-" + Guid.NewGuid().ToString("N"));
        Invent();
        Application.EnableVisualStyles();
        int faults = 0;
        foreach (string code in Lang.Codes)
        {
            Languages.Use(code);
            using (var form = new MainForm(Scan) { StartPosition = FormStartPosition.Manual, Location = new Point(0, 0), TopMost = true })
            {
                form.Show();
                Wait(2500);
                var views = (RadioButton[])typeof(MainForm).GetField("_views", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form);
                for (int i = 0; i < views.Length; i++)
                {
                    views[i].Checked = true;
                    Wait(400);
                    using (var b = new Bitmap(form.Width, form.Height))
                    {
                        using (var g = Graphics.FromImage(b)) g.CopyFromScreen(form.Location, Point.Empty, b.Size);
                        b.Save(Path.Combine(images, code + "-" + i + ".png"), ImageFormat.Png);
                    }
                    foreach (string fault in Outside(form)) { Console.WriteLine(code + ", page " + i + " : " + fault); faults++; }
                }
            }
        }
        Directory.Delete(_root, true);
        Console.WriteLine(faults + " élément(s) hors de la fenêtre");
        return faults == 0 ? 0 : 1;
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
            "viewsCockpit('mirrors'):checkbox()\nviewsCockpit('avionicsMFDEveryFrame'):checkbox()\n");
        string saved = Path.Combine("Saved", "DCS");
        Write(Path.Combine(saved, "Config", "options.lua"),
            "options = {\n\t[\"graphics\"] = {\n" + string.Concat(steps.Select(s => "\t\t[\"" + s + "\"] = " + (s == "flatTerrainShadows" ? 0 : s == "textures" ? 2 : 3) + ",\n")) +
            "\t\t[\"visibRange\"] = \"Ultra\",\n\t\t[\"civTraffic\"] = \"high\",\n\t\t[\"sync\"] = true,\n\t\t[\"forestDistanceFactor\"] = 1,\n\t\t[\"clutterMaxDistance\"] = 1000,\n\t\t[\"preloadRadius\"] = 150000,\n\t\t[\"maxFPS\"] = 180,\n\t\t[\"width\"] = 2560,\n\t\t[\"height\"] = 1440,\n\t},\n" +
            "\t[\"views\"] = {\n\t\t[\"cockpit\"] = {\n\t\t\t[\"mirrors\"] = true,\n\t\t\t[\"avionicsMFDEveryFrame\"] = true,\n\t\t},\n\t},\n\t[\"VR\"] = {\n\t\t[\"enable\"] = false,\n\t},\n}\n");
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
