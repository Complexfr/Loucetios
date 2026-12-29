using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Loucetios.Core
{
    public sealed class ExportScript
    {
        public string Key;      // chemin sous Scripts, en minuscules, avec des /
        public bool Enabled;
        public string Name { get { return Path.GetFileNameWithoutExtension(Key.Replace('/', Path.DirectorySeparatorChar)); } }
    }

    /// <summary>
    /// Ajoute ou retire les deux scripts de mesure de Loucetios dans Saved Games\DCS\Scripts.
    /// Export.lua ne reçoit qu'une ligne balisée, en tête ; les lignes des autres logiciels ne changent pas.
    /// </summary>
    public sealed class Probes
    {
        const string Begin = "-- >>> Loucetios (bloc automatique, ne pas modifier)", End = "-- <<< Loucetios";
        const string Load = "pcall(function() dofile(require('lfs').writedir() .. 'Scripts/Loucetios/loucetios_export.lua') end)";
        const string Block = Begin + "\r\n" + Load + "\r\n" + End + "\r\n";

        readonly DcsInstall _dcs;
        readonly string _hookSource, _exportSource;

        public Probes(DcsInstall dcs, string hookSource, string exportSource) { _dcs = dcs; _hookSource = hookSource; _exportSource = exportSource; }

        string Scripts { get { return Path.Combine(_dcs.ConfigDir, "Scripts"); } }
        string Hook { get { return Path.Combine(Scripts, "Hooks", "loucetios_mesure.lua"); } }
        string Export { get { return Path.Combine(Scripts, "Export.lua"); } }
        string Helper { get { return Path.Combine(Scripts, "Loucetios", "loucetios_export.lua"); } }

        public bool FpsOn { get { return File.Exists(Hook); } }
        bool Linked { get { return UserFiles.ReadText(Export).Contains(Load); } }
        public bool ScriptsOn { get { return Linked && UserFiles.ReadText(Helper).Contains("MEASURE = true"); } }

        public void SetFps(bool on)
        {
            if (on) UserFiles.WriteText(_dcs, Hook, _hookSource); else UserFiles.Delete(_dcs, Hook);
        }

        HashSet<string> Off()
        {
            var off = new HashSet<string>();
            if (!Linked) return off;
            foreach (Match m in Regex.Matches(UserFiles.ReadText(Helper), "^\\s*\\[\"([^\"]+)\"\\] = true,", RegexOptions.Multiline)) off.Add(m.Groups[1].Value);
            return off;
        }

        public List<ExportScript> List()
        {
            var off = Off();
            var list = new List<ExportScript>();
            foreach (string line in WithoutBlock(UserFiles.ReadText(Export)).Split('\n').Where(l => !l.TrimStart().StartsWith("--")))
                Add(line, off, list);
            // Certains logiciels chargent leur script par un autre fichier : le garder visible s'il est en pause.
            foreach (string k in off.Where(k => list.All(s => s.Key != k))) list.Add(new ExportScript { Key = k });
            return list;
        }

        static void Add(string line, HashSet<string> off, List<ExportScript> list)
        {
            foreach (Match m in Regex.Matches(line, @"Scripts[\\/]+([\w \-\\/.]+?\.lua)\b", RegexOptions.IgnoreCase))
            {
                string key = Regex.Replace(m.Groups[1].Value, @"[\\/]+", "/").ToLowerInvariant();
                if (list.All(s => s.Key != key)) list.Add(new ExportScript { Key = key, Enabled = !off.Contains(key) });
            }
        }

        public void SetScripts(bool measure) { Write(Off(), measure); }

        public void SetEnabled(string key, bool on)
        {
            if (!Regex.IsMatch(key, @"^[\w \-/.]+\.lua$")) throw new InvalidOperationException(T("Nom de script non reconnu."));
            var off = Off();
            if (on) off.Remove(key); else off.Add(key);
            Write(off, ScriptsOn);
        }

        static string WithoutBlock(string text)
        {
            int from = text.IndexOf(Begin, StringComparison.Ordinal);
            if (from < 0) return text;
            int to = text.IndexOf(End, from, StringComparison.Ordinal);
            if (to < 0) return text;
            to += End.Length;
            while (to < text.Length && (text[to] == '\r' || text[to] == '\n')) if (text[to++] == '\n') break;
            return text.Remove(from, to - from);
        }

        void Write(HashSet<string> off, bool measure)
        {
            string export = WithoutBlock(UserFiles.ReadText(Export));
            // Le bloc de Loucetios doit pouvoir être retiré même s'il est tout ce qui reste du fichier.
            if (!File.Exists(Export) || export.Trim().Length == 0 && !Linked) throw new InvalidOperationException(T("Aucun script d'export à gérer."));
            UserFiles.Check(_dcs, Export);
            UserFiles.Check(_dcs, Helper);
            if (off.Count == 0 && !measure)
            {
                UserFiles.WriteText(_dcs, Export, export);
                UserFiles.Delete(_dcs, Helper);
                string dir = Path.GetDirectoryName(Helper);
                if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
                return;
            }
            var lines = string.Concat(off.OrderBy(k => k, StringComparer.Ordinal).Select(k => "    [\"" + k + "\"] = true,\n"));
            UserFiles.WriteText(_dcs, Helper, _exportSource.Replace("--OFF--\n", lines).Replace("MEASURE = false --MEASURE--", "MEASURE = " + (measure ? "true" : "false")));
            // Une marque d'ordre des octets doit rester au tout début du fichier.
            int bom = export.StartsWith("\u00EF\u00BB\u00BF", StringComparison.Ordinal) ? 3 : 0;
            UserFiles.WriteText(_dcs, Export, export.Insert(bom, Block));
        }
    }
}
