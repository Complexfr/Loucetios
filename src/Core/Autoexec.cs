using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Loucetios.Core
{
    /// <summary>
    /// Réglages absents du menu de DCS, écrits dans Saved Games\DCS\Config\autoexec.cfg.
    /// C'est la méthode prévue par Eagle Dynamics (Config\graphics_readme.txt).
    /// Loucetios n'écrit que dans son propre bloc ; les lignes du joueur sont conservées.
    /// </summary>
    public sealed class Autoexec
    {
        public const string Prefix = "autoexec.";
        const string Begin = "-- >>> Loucetios", End = "-- <<< Loucetios";
        static readonly Encoding Raw = Encoding.GetEncoding("ISO-8859-1");

        sealed class Tweak { public string Code, Conflict; }

        static readonly Dictionary<string, Tweak> Tweaks = new Dictionary<string, Tweak>
        {
            { Prefix + "disable_write_track", new Tweak { Code = "disable_write_track = true", Conflict = @"\bdisable_write_track\b" } },
            { Prefix + "objects", new Tweak {
                Code = "if options and options.graphics and options.graphics.Camera then for _, c in pairs(options.graphics.Camera) do if type(c) == \"table\" and c.objects then c.objects[2] = 60000 end end end",
                Conflict = @"\bCamera\b|\bobjects\b" } },
        };

        readonly HashSet<string> _on = new HashSet<string>();
        readonly string _own; // contenu du joueur, sans le bloc Loucetios

        Autoexec(string text)
        {
            Match m = Regex.Match(text, @"(\r?\n)?" + Regex.Escape(Begin) + @"[^\n]*\n(.*?)" + Regex.Escape(End) + @"[^\n]*\n?", RegexOptions.Singleline);
            // Des lignes ajoutées par le joueur après le bloc ne doivent pas se coller à celles d'avant.
            bool between = m.Success && m.Index > 0 && m.Index + m.Length < text.Length;
            _own = m.Success ? text.Substring(0, m.Index) + (between ? "\r\n" : "") + text.Substring(m.Index + m.Length) : text;
            if (m.Success)
                foreach (var t in Tweaks)
                    if (m.Groups[2].Value.Contains(t.Value.Code)) _on.Add(t.Key);
        }

        public static string PathIn(string configDir) { return Path.Combine(configDir, "Config", "autoexec.cfg"); }
        public static Autoexec Load(string path) { return new Autoexec(File.Exists(path) ? Raw.GetString(File.ReadAllBytes(path)) : ""); }
        public static Autoexec FromText(string text) { return new Autoexec(text); }

        /// <summary>« true », « false », ou null si le joueur gère déjà ce réglage lui-même.</summary>
        public string Get(string key)
        {
            Tweak t;
            if (!Tweaks.TryGetValue(key, out t)) return null;
            string code = Regex.Replace(_own, @"--[^\n]*", "");
            return Regex.IsMatch(code, t.Conflict) ? null : _on.Contains(key) ? "true" : "false";
        }

        public void Set(string key, string value)
        {
            if (!Tweaks.ContainsKey(key)) throw new KeyNotFoundException(T("Réglage inconnu : {0}", key));
            if (value == "true") _on.Add(key); else _on.Remove(key);
        }

        public byte[] ToBytes()
        {
            if (_on.Count == 0) return Raw.GetBytes(_own);
            var b = new StringBuilder(_own);
            b.Append("\r\n").Append(Begin).Append(" (bloc automatique, ne pas modifier)\r\n");
            foreach (string k in _on.OrderBy(k => k, StringComparer.Ordinal)) b.Append(Tweaks[k].Code).Append("\r\n");
            b.Append(End).Append("\r\n");
            return Raw.GetBytes(b.ToString());
        }
    }
}
