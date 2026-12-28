using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Loucetios.Core
{
    /// <summary>
    /// Valeurs acceptées par la version de DCS installée, lues dans
    /// MissionEditor\modules\Options\optionsDb.lua (lecture seule).
    /// Une valeur que le menu de DCS ne propose pas n'est jamais recommandée.
    /// </summary>
    public sealed class OptionsSchema
    {
        sealed class Entry
        {
            public List<string> Values;
            public double Min, Max;
            public bool IsSlider;
        }

        readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);
        public int Count { get { return _entries.Count; } }

        public static string PathIn(string installDir)
        {
            return Path.Combine(installDir, "MissionEditor", "modules", "Options", "optionsDb.lua");
        }

        public static OptionsSchema Load(string file) { return Parse(File.ReadAllText(file, Encoding.UTF8)); }

        public static OptionsSchema Parse(string text)
        {
            text = Regex.Replace(text, @"--\[\[.*?\]\]", "", RegexOptions.Singleline);
            text = Regex.Replace(text, @"--[^\n]*", "");

            // Les listes AA et Upscaling sont construites par des fonctions du fichier.
            var functions = new Dictionary<string, List<string>>();
            foreach (Match f in Regex.Matches(text, @"local function (get\w+)\(\)(.*?)\nend", RegexOptions.Singleline))
                functions[f.Groups[1].Value] = Values(f.Groups[2].Value);

            var schema = new OptionsSchema();
            var starts = Regex.Matches(text, @"^(graphics|viewsCockpit|VR|misc|sound|difficulty)\(\s*'(\w+)'\s*\)", RegexOptions.Multiline);
            for (int i = 0; i < starts.Count; i++)
            {
                string prefix = Prefix(starts[i].Groups[1].Value);
                if (prefix == null) continue;
                int from = starts[i].Index + starts[i].Length;
                int to = i + 1 < starts.Count ? starts[i + 1].Index : text.Length;
                string body = text.Substring(from, to - from);
                Entry entry = null;

                Match slider = Regex.Match(body, @":slider\(\s*Range\(\s*(-?[\d.]+)\s*,\s*(-?[\d.]+)\s*\)");
                Match call = Regex.Match(body, @":combo\(\s*(get\w+)\(\)");
                if (slider.Success)
                {
                    double min, max;
                    if (LuaValue.TryNumber(slider.Groups[1].Value, out min) && LuaValue.TryNumber(slider.Groups[2].Value, out max))
                        entry = new Entry { IsSlider = true, Min = min, Max = max };
                }
                else if (call.Success)
                {
                    List<string> v;
                    if (functions.TryGetValue(call.Groups[1].Value, out v)) entry = new Entry { Values = v };
                }
                else if (body.Contains(":checkbox()")) entry = new Entry { Values = new List<string> { "true", "false" } };
                else if (body.Contains(":combo({")) entry = new Entry { Values = Values(body) };

                if (entry != null) schema._entries[prefix + starts[i].Groups[2].Value] = entry;
            }
            return schema;
        }

        /// <summary>Ajoute le mode d'enregistrement de Tacview si la version installée propose les valeurs connues.</summary>
        public void AddTacview(string configDir)
        {
            string file = Path.Combine(configDir, "Mods", "tech", "Tacview", "Options", "optionsDb.lua");
            if (!File.Exists(file)) return;
            string text = File.ReadAllText(file, Encoding.UTF8);
            if (Regex.IsMatch(text, @"CAPTURE_MODE_BALANCED\):Value\(8\)") && Regex.IsMatch(text, @"CAPTURE_MODE_FAST\):Value\(16\)"))
                _entries["plugins.Tacview.tacviewDataCaptureMode"] = new Entry { Values = new List<string> { "8", "16" } };
        }

        static List<string> Values(string body)
        {
            var list = new List<string>();
            foreach (Match m in Regex.Matches(body, @":Value\(\s*(""[^""]*""|'[^']*'|-?[\d.]+|true|false)"))
                list.Add(m.Groups[1].Value);
            return list;
        }

        static string Prefix(string function)
        {
            switch (function)
            {
                case "graphics": return "graphics.";
                case "viewsCockpit": return "views.cockpit.";
                case "VR": return "VR.";
                default: return null;
            }
        }

        public bool Accepts(string key, string literal)
        {
            Entry e;
            if (!_entries.TryGetValue(key, out e)) return false;
            if (e.IsSlider)
            {
                double d;
                return LuaValue.TryNumber(literal, out d) && d >= e.Min - 1e-9 && d <= e.Max + 1e-9;
            }
            foreach (string v in e.Values) if (LuaValue.Same(v, literal)) return true;
            return false;
        }
    }
}
