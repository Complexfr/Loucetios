using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using Loucetios.Core;
using Loucetios.Windows;

namespace Loucetios.UI
{
    public sealed class ScanResult
    {
        public PcInfo Pc = new PcInfo();
        public List<DcsInstall> Dcs = new List<DcsInstall>();
        public List<string> Errors = new List<string>();
        public Dictionary<string, Finding> Updates = new Dictionary<string, Finding>();

        public static ScanResult Run()
        {
            var s = new Scanner();
            var r = new ScanResult { Errors = s.Errors };
            r.Dcs = s.FindDcs();
            r.Pc = s.ScanPc(r.Dcs.Count > 0 ? r.Dcs[0] : null);
            foreach (var d in r.Dcs)
            {
                if (d.InstallDir == null) continue;
                try
                {
                    var update = UpdateWatch.Check(d, Data("etat"));
                    if (update != null) r.Updates[d.ConfigDir] = update;
                }
                catch (Exception e) { s.Errors.Add(T("Mise à jour de DCS ({0})", e.GetType().Name)); }
            }
            return r;
        }

        public static string BackupRoot
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Loucetios", "sauvegardes"); }
        }

        /// <summary>Dossier de travail de Loucetios, hors de ceux de DCS.</summary>
        public static string Data(string name)
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Loucetios", name);
        }

        public static string Script(string name)
        {
            using (var r = new StreamReader(typeof(ScanResult).Assembly.GetManifestResourceStream(name), Encoding.UTF8)) return r.ReadToEnd().Replace("\r\n", "\n");
        }

        public static Probes ProbesOf(DcsInstall dcs) { return new Probes(dcs, Script("mesure.lua"), Script("export.lua")); }

        public static string PresetRoot
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Loucetios", "presets"); }
        }

        public static OptionsSchema SchemaOf(DcsInstall dcs)
        {
            var schema = OptionsSchema.Load(OptionsSchema.PathIn(dcs.InstallDir));
            schema.AddTacview(dcs.ConfigDir);
            return schema;
        }

        public Analysis Analyse(DcsInstall dcs, Profile profile, Usage usage, int target = 0)
        {
            return Engine.Analyse(Pc, LuaOptions.Load(dcs.OptionsPath), SchemaOf(dcs), profile, usage, Autoexec.Load(dcs.AutoexecPath), target);
        }

        public string ReportText(DcsInstall dcs, Usage usage)
        {
            var all = new List<KeyValuePair<Profile, Analysis>>();
            if (dcs != null && dcs.InstallDir != null)
                foreach (Profile p in Enum.GetValues(typeof(Profile)))
                    all.Add(new KeyValuePair<Profile, Analysis>(p, Analyse(dcs, p, usage)));
            return Report.Build(Pc, dcs, usage, all, Advisor.Check(Pc, dcs), Errors);
        }
    }

    /// <summary>Choix de la langue, gardé dans le dossier de travail de Loucetios.</summary>
    static class Languages
    {
        static string FilePath { get { return ScanResult.Data("langue.txt"); } }

        public static void Load()
        {
            string saved = null;
            try { if (File.Exists(FilePath)) saved = File.ReadAllText(FilePath).Trim(); } catch (IOException) { }
            Use(Lang.Pick(saved, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName));
        }

        public static void Use(string code)
        {
            using (var s = typeof(Languages).Assembly.GetManifestResourceStream(code + ".txt")) Lang.Use(code, s);
            Theme.UseFonts();
        }

        public static void Save(string code)
        {
            Directory.CreateDirectory(ScanResult.Data(""));
            File.WriteAllText(FilePath, code);
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            Languages.Load();
            // Loucetios.exe --rapport fichier.txt : scan sans fenêtre et sans modification.
            if (args.Length == 2 && args[0] == "--rapport")
            {
                try
                {
                    var r = ScanResult.Run();
                    var dcs = r.Dcs.Count > 0 ? r.Dcs[0] : null;
                    var usage = dcs != null && LuaOptions.Load(dcs.OptionsPath).Get("VR.enable") == "true" ? Usage.VR : Usage.Screen;
                    File.WriteAllText(args[1], r.ReportText(dcs, usage), new UTF8Encoding(true));
                    return 0;
                }
                catch (Exception e)
                {
                    File.WriteAllText(args[1], T("Échec du scan : {0}", e), new UTF8Encoding(true));
                    return 1;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Rectangle? place = null;
            for (bool again = true; again;)
            {
                Languages.Load();
                using (var form = new MainForm(ScanResult.Run))
                {
                    if (place != null) { form.StartPosition = FormStartPosition.Manual; form.Bounds = place.Value; }
                    Application.Run(form);
                    again = form.Reopen;
                    place = form.WindowState == FormWindowState.Normal ? form.Bounds : form.RestoreBounds;
                }
            }
            return 0;
        }
    }
}
