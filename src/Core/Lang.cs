using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Loucetios.Core
{
    /// <summary>
    /// Textes affichés. Le texte français sert de clé ; les autres langues viennent des fichiers du dossier « langues ».
    /// Un texte sans traduction reste en français.
    /// </summary>
    public static class Lang
    {
        public static readonly string[] Codes = { "fr", "en", "zh", "hi", "es", "ar" };
        public static readonly string[] Names = { "Français", "English", "中文（简体）", "हिन्दी", "Español", "العربية" };

        static volatile Dictionary<string, string> _texts = new Dictionary<string, string>();

        public static string Code { get; private set; } = "fr";
        public static bool RightToLeft { get { return Code == "ar"; } }

        /// <summary>Traductions chargées, pour les tests.</summary>
        public static IEnumerable<string> All { get { return _texts.Keys; } }

        public static string T(string text)
        {
            string t;
            return _texts.TryGetValue(text, out t) ? t : text;
        }

        public static string T(string text, params object[] values) { return string.Format(T(text), values); }

        /// <summary>Garde l'ordre d'un nombre et de son unité dans un texte arabe.</summary>
        public static string Ltr(string text) { return RightToLeft ? "\u200E" + text + "\u200E" : text; }

        /// <summary>La langue choisie par le joueur, sinon celle de Windows, sinon l'anglais.</summary>
        public static string Pick(string saved, string system)
        {
            if (Codes.Contains(saved)) return saved;
            return Codes.Contains(system) ? system : "en";
        }

        public static void Use(string code, Stream file)
        {
            _texts = file == null ? new Dictionary<string, string>() : Read(file);
            Code = code;
        }

        /// <summary>Une ligne de français, sa traduction à la ligne suivante, puis une ligne vide. « \n » marque un retour à la ligne.</summary>
        public static Dictionary<string, string> Read(Stream file)
        {
            var d = new Dictionary<string, string>();
            using (var r = new StreamReader(file, Encoding.UTF8))
            {
                string key = null, line;
                while ((line = r.ReadLine()) != null)
                {
                    if (line.Length == 0) { key = null; continue; }
                    line = line.Replace("\\n", "\n");
                    if (key == null) key = line; else { d.Add(key, line); key = null; }
                }
            }
            return d;
        }
    }
}
