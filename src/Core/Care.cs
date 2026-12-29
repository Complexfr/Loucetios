using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;

namespace Loucetios.Core
{
    /// <summary>Lecture de dcs.log : plantages, erreurs de scripts et modules les plus bavards.</summary>
    public static class DcsLog
    {
        public static List<Finding> Analyse(IEnumerable<string> lines)
        {
            var modules = new Dictionary<string, int>();
            var scripts = new Dictionary<string, int>();
            string crash = null;
            bool device = false, memory = false, closed = false;
            foreach (string l in lines)
            {
                Match m = Regex.Match(l, @"^[\d\-]+ [\d:.]+ ERROR\s+([^\s(]+)");
                if (m.Success)
                {
                    Count(modules, m.Groups[1].Value);
                    Match s = Regex.Match(l, @"[\\/]Scripts[\\/]((?:[\w \-]+[\\/])*[\w \-]+\.lua)", RegexOptions.IgnoreCase);
                    if (s.Success && l.IndexOf("Saved Games", StringComparison.OrdinalIgnoreCase) >= 0) Count(scripts, s.Groups[1].Value);
                }
                m = Regex.Match(l, @"#\s+(C0000\w{3}\s+\w+|E06D7363)");
                if (m.Success && crash == null) crash = m.Groups[1].Value;
                device |= l.Contains("DXGI_ERROR_DEVICE_");
                memory |= l.IndexOf("not enough memory", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("out of memory", StringComparison.OrdinalIgnoreCase) >= 0;
                closed |= l.StartsWith("=== Log closed", StringComparison.Ordinal);
            }
            var list = new List<Finding>();
            Action<Severity, string, string> add = (s, t, d) => list.Add(new Finding { Severity = s, Title = t, Detail = d });
            if (device) add(Severity.Important, T("Le pilote graphique a cessé de répondre"), T("Retirez l'overclocking de la carte graphique et réinstallez son pilote."));
            if (memory) add(Severity.Important, T("Mémoire insuffisante signalée par DCS"), T("Laissez le fichier d'échange en gestion automatique et baissez les textures."));
            if (crash != null) add(Severity.Important, T("Plantage lors de la dernière session ({0})", crash), T("Lancez la réparation de DCS. Si le plantage revient, essayez sans mods."));
            else if (!closed) add(Severity.Info, T("La dernière session ne s'est pas fermée normalement"), T("DCS est encore ouvert, ou il s'est arrêté sans écrire la fin de son journal."));
            foreach (var s in scripts.OrderByDescending(s => s.Value).Take(5)) add(Severity.Advice, T("Erreurs du script {0} : {1}", s.Key, s.Value), T("Mettez à jour le logiciel qui l'a installé, ou désinstallez-le si vous ne l'utilisez plus."));
            if (modules.Count > 0) add(Severity.Info, T("Erreurs dans le journal : {0}", modules.Values.Sum()), T("Origines principales : {0}. DCS en écrit aussi sans conséquence visible.", string.Join(", ", modules.OrderByDescending(m => m.Value).Take(5).Select(m => m.Key + " (" + m.Value + ")").ToArray())));
            return list;
        }

        static void Count(Dictionary<string, int> d, string k) { int n; d.TryGetValue(k, out n); d[k] = n + 1; }
    }

    /// <summary>Mods du joueur et fichiers ajoutés à l'installation. Lecture seule.</summary>
    public static class Mods
    {
        public static List<Finding> Check(DcsInstall dcs)
        {
            var list = new List<Finding>();
            var added = new List<string>();
            if (dcs.InstallDir != null)
            {
                foreach (string bin in new[] { "bin", "bin-mt" })
                    foreach (string f in new[] { "dxgi.dll", "d3d11.dll", "opengl32.dll", "dinput8.dll", "ReShade.ini" })
                        if (File.Exists(Path.Combine(dcs.InstallDir, bin, f))) added.Add(bin + "\\" + f);
                foreach (string f in new[] { "JSGME.exe", "JSGME.ini", "OvGME.exe" })
                    if (File.Exists(Path.Combine(dcs.InstallDir, f))) added.Add(f);
            }
            if (added.Count > 0)
                list.Add(new Finding { Severity = Severity.Important, Title = T("Fichiers ajoutés dans l'installation de DCS"), Detail = T("{0}. Ils peuvent faire échouer la vérification d'intégrité ou coûter des images par seconde. La réparation de DCS les signale.", string.Join(", ", added.ToArray())) });
            foreach (var kind in new[] { new[] { "aircraft", T("Appareils ajoutés") }, new[] { "tech", T("Mods techniques") }, new[] { "services", T("Services") } })
            {
                string dir = Path.Combine(dcs.ConfigDir, "Mods", kind[0]);
                if (!Directory.Exists(dir)) continue;
                var names = Directory.GetDirectories(dir).Select(Path.GetFileName).OrderBy(n => n).ToArray();
                if (names.Length > 0) list.Add(new Finding { Severity = Severity.Info, Title = kind[1] + " : " + names.Length, Detail = T("{0}. Installés dans Saved Games. Un serveur peut refuser un joueur qui a des mods.", string.Join(", ", names)) });
            }
            return list;
        }
    }

    public sealed class CleanGroup
    {
        public string Name, Detail;
        public List<FileInfo> Files = new List<FileInfo>();
        public double Mb { get { return Files.Sum(f => (double)f.Length) / 1048576; } }
    }

    /// <summary>Anciens fichiers à envoyer à la Corbeille. Rien n'est effacé définitivement.</summary>
    public static class Cleaner
    {
        public static List<CleanGroup> Find(DcsInstall dcs, DateTime now)
        {
            return new List<CleanGroup>
            {
                Group(dcs, T("Anciens journaux et rapports de plantage"), T("Plus de 7 jours, dans Logs"), "Logs", new[] { "*.zip", "*.dmp", "*.crash", "*.old" }, now.AddDays(-7)),
                Group(dcs, T("Replays multijoueur automatiques"), T("Plus de 30 jours, dans Tracks\\Multiplayer"), Path.Combine("Tracks", "Multiplayer"), new[] { "*.trk" }, now.AddDays(-30)),
                Group(dcs, T("Anciennes mesures de Loucetios"), T("Plus de 90 jours, dans Logs"), "Logs", new[] { "loucetios-*.tsv" }, now.AddDays(-90)),
            };
        }

        static CleanGroup Group(DcsInstall dcs, string name, string detail, string folder, string[] patterns, DateTime before)
        {
            var g = new CleanGroup { Name = name, Detail = detail };
            var dir = new DirectoryInfo(Path.Combine(dcs.ConfigDir, folder));
            if (!dir.Exists) return g;
            UserFiles.Check(dcs, dir.FullName);
            foreach (string p in patterns) g.Files.AddRange(dir.GetFiles(p).Where(f => f.LastWriteTime < before && (f.Attributes & FileAttributes.ReparsePoint) == 0));
            return g;
        }
    }

    /// <summary>Sauvegarde des commandes et des réglages. Les identifiants de connexion de DCS n'en font jamais partie.</summary>
    public static class ConfigBackup
    {
        static readonly string[] Files = { "Config/options.lua", "Config/autoexec.cfg", "Scripts/Export.lua" };
        static readonly string[] Folders = { "Config/Input", "Config/View" };

        static bool Allowed(string name)
        {
            if (name.Contains("..") || name.Contains(":") || name.Contains("\\")) return false;
            return Files.Contains(name) || Folders.Any(f => name.StartsWith(f + "/", StringComparison.Ordinal));
        }

        public static int Create(DcsInstall dcs, string zip)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(zip));
            var found = Files.Select(f => new FileInfo(Path.Combine(dcs.ConfigDir, f))).Where(f => f.Exists).ToList();
            foreach (string folder in Folders)
            {
                var d = new DirectoryInfo(Path.Combine(dcs.ConfigDir, folder));
                if (d.Exists) found.AddRange(d.GetFiles("*", SearchOption.AllDirectories));
            }
            string root = Path.GetFullPath(dcs.ConfigDir).TrimEnd('\\', '/');
            using (var a = new ZipArchive(File.Create(zip), ZipArchiveMode.Create))
                foreach (var f in found)
                    using (var from = f.OpenRead())
                    using (var to = a.CreateEntry(f.FullName.Substring(root.Length + 1).Replace('\\', '/')).Open())
                        from.CopyTo(to);
            return found.Count;
        }

        /// <summary>Remet les fichiers de la sauvegarde. Les fichiers créés depuis ne sont pas effacés.</summary>
        public static int Restore(DcsInstall dcs, string zip)
        {
            int n = 0;
            // Tout lire avant d'écrire : une archive abîmée au milieu ne remplace pas une partie des fichiers seulement.
            var files = new List<KeyValuePair<string, byte[]>>();
            try
            {
                using (var from = File.OpenRead(zip))
                using (var a = new ZipArchive(from, ZipArchiveMode.Read))
                {
                    var entries = a.Entries.Where(e => e.Name.Length > 0).ToList();
                    if (entries.Count == 0 || entries.Any(e => !Allowed(e.FullName))) throw new InvalidDataException();
                    foreach (var e in entries)
                        using (var s = e.Open())
                        using (var m = new MemoryStream()) { s.CopyTo(m); files.Add(new KeyValuePair<string, byte[]>(Path.Combine(dcs.ConfigDir, e.FullName), m.ToArray())); }
                }
            }
            catch (InvalidDataException) { throw new InvalidOperationException(T("Ce fichier n'est pas une sauvegarde de Loucetios.")); }
            foreach (var f in files)
            {
                UserFiles.Check(dcs, f.Key);
                if (UserFiles.SamePath(f.Key, dcs.OptionsPath)) LuaOptions.FromBytes(f.Value); // refuse un options.lua illisible
            }
            foreach (var f in files)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(f.Key));
                UserFiles.Replace(f.Key, f.Value);
                n++;
            }
            return n;
        }
    }

    /// <summary>Repère une mise à jour de DCS et les options qu'elle a changées.</summary>
    public static class UpdateWatch
    {
        public static Finding Check(DcsInstall dcs, string dir)
        {
            if (string.IsNullOrEmpty(dcs.Version)) return null;
            string folder = Path.Combine(dir, Path.GetFileName(dcs.ConfigDir)), version = Path.Combine(folder, "version.txt"), copy = Path.Combine(folder, "options.lua");
            Finding result = null;
            string old = File.Exists(version) ? File.ReadAllText(version).Trim() : "";
            if (old != "" && old != dcs.Version && File.Exists(copy))
            {
                LuaOptions before = null, now = LuaOptions.Load(dcs.OptionsPath);
                try { before = LuaOptions.Load(copy); } catch (FormatException) { /* copie abîmée : la mise à jour est signalée sans comparaison */ }
                var changed = (before == null ? new string[0] : before.Keys).Where(k => k.StartsWith("graphics.", StringComparison.Ordinal) || k.StartsWith("views.", StringComparison.Ordinal) || k.StartsWith("VR.", StringComparison.Ordinal))
                    .Where(k => now.Get(k) != null && !LuaValue.Same(now.Get(k), before.Get(k))).Select(Labels.Name).ToList();
                result = new Finding
                {
                    Severity = changed.Count > 0 ? Severity.Advice : Severity.Info,
                    Title = T("DCS est passé de la version {0} à {1}", old, dcs.Version),
                    Detail = before == null ? "" : changed.Count == 0 ? T("Vos options graphiques n'ont pas changé.") : T("Options différentes depuis la dernière analyse : {0}{1}.", string.Join(", ", changed.Take(8).ToArray()), changed.Count > 8 ? T(" et {0} autres", changed.Count - 8) : "")
                };
            }
            Directory.CreateDirectory(folder);
            // Pas de File.Copy : la copie d'un fichier en lecture seule ne pourrait plus être remplacée.
            if (File.Exists(copy)) File.SetAttributes(copy, FileAttributes.Normal);
            File.WriteAllBytes(copy, File.ReadAllBytes(dcs.OptionsPath));
            File.WriteAllText(version, dcs.Version);
            return result;
        }
    }
}
