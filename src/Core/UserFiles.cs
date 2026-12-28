using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Loucetios.Core
{
    /// <summary>
    /// Écriture dans Saved Games\DCS. Refuse l'installation du jeu, tout chemin hors du dossier du joueur et tout lien vers un autre dossier.
    /// </summary>
    public static class UserFiles
    {
        static readonly Encoding Raw = Encoding.GetEncoding("ISO-8859-1"); // aller-retour sans perte

        public static bool IsInside(string path, string dir)
        {
            if (string.IsNullOrEmpty(dir)) return false;
            string d = Path.GetFullPath(dir).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            return (Path.GetFullPath(path) + Path.DirectorySeparatorChar).StartsWith(d, StringComparison.OrdinalIgnoreCase);
        }

        public static bool SamePath(string a, string b) { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }

        public static void Check(DcsInstall dcs, string path)
        {
            if (IsInside(path, dcs.InstallDir)) throw new InvalidOperationException(T("Écriture refusée : ce chemin appartient à l'installation de DCS."));
            if (!IsInside(path, dcs.ConfigDir) || SamePath(path, dcs.ConfigDir)) throw new InvalidOperationException(T("Écriture refusée : fichier non autorisé."));
            for (var d = new DirectoryInfo(Path.GetFullPath(path)); d != null && IsInside(d.FullName, dcs.ConfigDir); d = d.Parent)
                if ((d.Exists || File.Exists(d.FullName)) && (File.GetAttributes(d.FullName) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException(T("Écriture refusée : « {0} » est un lien vers un autre dossier.", d.Name));
        }

        public static string ReadText(string path) { return File.Exists(path) ? Raw.GetString(File.ReadAllBytes(path)) : ""; }

        public static void WriteText(DcsInstall dcs, string path, string text)
        {
            Check(dcs, path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Replace(path, Raw.GetBytes(text));
        }

        public static void Delete(DcsInstall dcs, string path)
        {
            Check(dcs, path);
            if (File.Exists(path)) File.Delete(path);
        }

        /// <summary>Remplacement en une fois : une coupure ne laisse pas un fichier à moitié écrit.</summary>
        public static void Replace(string path, byte[] content)
        {
            string temp = path + ".loucetios-tmp";
            try
            {
                File.WriteAllBytes(temp, content);
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        /// <summary>Lecture d'un journal que DCS peut encore écrire.</summary>
        public static IEnumerable<string> SharedLines(string path)
        {
            using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(s))
            {
                string line;
                while ((line = r.ReadLine()) != null) yield return line;
            }
        }
    }
}
