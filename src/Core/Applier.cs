using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Loucetios.Core
{
    /// <summary>
    /// Seule classe qui modifie les réglages de DCS. Elle n'accepte que options.lua, autoexec.cfg et les deux
    /// caches de shaders du dossier Saved Games, et refuse tout chemin situé dans l'installation du jeu.
    /// </summary>
    public sealed class Applier
    {
        public static readonly string[] CacheFolders = { "fxo", "metashaders2" };

        readonly DcsInstall _dcs;
        readonly string _backupRoot;

        public Applier(DcsInstall dcs, string backupRoot)
        {
            _dcs = dcs;
            _backupRoot = Path.Combine(backupRoot, Safe(Path.GetFileName(dcs.ConfigDir)));
        }

        static string Safe(string s) { foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_'); return s; }

        void Guard(string path)
        {
            UserFiles.Check(_dcs, path);
            bool allowed = UserFiles.SamePath(path, _dcs.OptionsPath) || UserFiles.SamePath(path, _dcs.AutoexecPath)
                || CacheFolders.Any(f => UserFiles.SamePath(path, Path.Combine(_dcs.ConfigDir, f)));
            if (!allowed) throw new InvalidOperationException(T("Écriture refusée : fichier non autorisé."));
        }

        static bool IsAutoexec(string key) { return key.StartsWith(Autoexec.Prefix, StringComparison.Ordinal); }

        /// <summary>Applique les réglages et renvoie le dossier de sauvegarde.</summary>
        public string Apply(IEnumerable<Recommendation> selected)
        {
            var list = selected.ToList();
            if (list.Count == 0) throw new InvalidOperationException(T("Aucun réglage sélectionné."));
            var options = LuaOptions.Load(_dcs.OptionsPath);
            var auto = Autoexec.Load(_dcs.AutoexecPath);
            foreach (var r in list)
                if (!LuaValue.Same(IsAutoexec(r.Key) ? auto.Get(r.Key) : options.Get(r.Key), r.Current))
                    throw new InvalidOperationException(T("« {0} » a changé depuis l'analyse. Relancez l'analyse.", r.Label));

            string dir = Path.Combine(_backupRoot, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"));
            Directory.CreateDirectory(dir);
            File.Copy(_dcs.OptionsPath, Path.Combine(dir, "options.lua"));
            if (File.Exists(_dcs.AutoexecPath)) File.Copy(_dcs.AutoexecPath, Path.Combine(dir, "autoexec.cfg"));
            var journal = new StringBuilder();
            foreach (var r in list)
                journal.Append(r.Key).Append('\t').Append(IsAutoexec(r.Key) ? auto.Get(r.Key) : options.Get(r.Key)).Append('\t').Append(r.Proposed).Append('\n');

            Write(options, auto, list.ToDictionary(r => r.Key, r => r.Proposed));
            // Écrit en dernier : une application qui échoue n'est pas proposée à l'annulation.
            File.WriteAllText(Path.Combine(dir, "journal.tsv"), journal.ToString(), new UTF8Encoding(false));
            return dir;
        }

        public string LastBackup()
        {
            if (!Directory.Exists(_backupRoot)) return null;
            return Directory.GetDirectories(_backupRoot).Where(d => File.Exists(Path.Combine(d, "journal.tsv"))).OrderBy(d => d, StringComparer.Ordinal).LastOrDefault();
        }

        /// <summary>
        /// Remet les anciennes valeurs de la dernière application. Une option modifiée depuis par le joueur est laissée telle quelle.
        /// </summary>
        public int Undo(out int skipped)
        {
            skipped = 0;
            string dir = LastBackup();
            if (dir == null) throw new InvalidOperationException(T("Aucune modification à annuler."));
            var options = LuaOptions.Load(_dcs.OptionsPath);
            var auto = Autoexec.Load(_dcs.AutoexecPath);
            var changes = new Dictionary<string, string>();
            string journal = Path.Combine(dir, "journal.tsv");
            foreach (string line in File.ReadAllLines(journal))
            {
                string[] f = line.Split('\t');
                if (f.Length != 3) continue;
                string now = IsAutoexec(f[0]) ? auto.Get(f[0]) : options.Get(f[0]);
                if (now != null && LuaValue.Same(now, f[2])) changes[f[0]] = f[1];
                else skipped++;
            }
            if (changes.Count > 0) Write(options, auto, changes);
            File.Move(journal, Path.Combine(dir, "journal-annule.tsv"));
            return changes.Count;
        }

        void Write(LuaOptions options, Autoexec auto, Dictionary<string, string> all)
        {
            var hidden = all.Where(c => IsAutoexec(c.Key)).ToList();
            var menu = all.Where(c => !IsAutoexec(c.Key)).ToDictionary(c => c.Key, c => c.Value);
            foreach (var c in hidden) auto.Set(c.Key, c.Value);
            if (hidden.Count > 0) Guard(_dcs.AutoexecPath);
            byte[] before = File.ReadAllBytes(_dcs.OptionsPath);
            if (menu.Count > 0) WriteOptions(options, menu);
            if (hidden.Count == 0) return;
            try
            {
                byte[] content = auto.ToBytes();
                if (content.Length > 0) UserFiles.Replace(_dcs.AutoexecPath, content);
                else if (File.Exists(_dcs.AutoexecPath)) File.Delete(_dcs.AutoexecPath); // il ne contenait que le bloc Loucetios
            }
            catch
            {
                if (menu.Count > 0) UserFiles.Replace(_dcs.OptionsPath, before);
                throw;
            }
        }

        /// <summary>Écrit des valeurs sans créer de sauvegarde : l'auto-test garde lui-même les valeurs d'origine.</summary>
        public void Overwrite(Dictionary<string, string> values)
        {
            var options = LuaOptions.Load(_dcs.OptionsPath);
            var known = values.Where(v => options.Get(v.Key) != null && !LuaValue.Same(options.Get(v.Key), v.Value)).ToDictionary(v => v.Key, v => v.Value);
            if (known.Count > 0) WriteOptions(options, known);
        }

        void WriteOptions(LuaOptions options, Dictionary<string, string> changes)
        {
            string path = _dcs.OptionsPath;
            Guard(path);
            var before = options.Keys.ToDictionary(k => k, k => options.Get(k));
            foreach (var c in changes) options.Set(c.Key, c.Value);

            // Contrôle avant écriture : seules les options demandées ont changé.
            var check = LuaOptions.FromText(options.Text);
            if (check.Keys.Count() != before.Count) throw new InvalidOperationException(T("Contrôle du fichier échoué. Rien n'a été modifié."));
            foreach (var b in before)
            {
                string wanted;
                if (!changes.TryGetValue(b.Key, out wanted)) wanted = b.Value;
                if (check.Get(b.Key) != wanted) throw new InvalidOperationException(T("Contrôle du fichier échoué. Rien n'a été modifié."));
            }

            UserFiles.Replace(path, options.ToBytes());
        }

        /// <summary>Vide les caches de shaders. DCS les recrée au lancement suivant.</summary>
        public int ClearShaderCache()
        {
            int deleted = 0;
            foreach (string name in CacheFolders)
            {
                string dir = Path.Combine(_dcs.ConfigDir, name);
                if (!Directory.Exists(dir)) continue;
                Guard(dir);
                deleted += DeleteContent(new DirectoryInfo(dir));
            }
            return deleted;
        }

        static int DeleteContent(DirectoryInfo dir)
        {
            int n = 0;
            foreach (var f in dir.GetFiles())
            {
                try { f.Delete(); n++; } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            foreach (var d in dir.GetDirectories())
            {
                if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue; // ne jamais suivre un lien
                n += DeleteContent(d);
                try { d.Delete(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            return n;
        }
    }
}
