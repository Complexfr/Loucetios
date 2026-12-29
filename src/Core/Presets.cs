using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Loucetios.Core
{
    public sealed class Preset
    {
        public string Name, File;
        public DateTime Saved;
        public Dictionary<string, string> Values = new Dictionary<string, string>();
    }

    /// <summary>Presets nommés, en nombre illimité. Ils sont rangés hors des dossiers de DCS.</summary>
    public sealed class PresetStore
    {
        public const string Extension = ".loucetios";
        const string Header = "LOUCETIOS-PRESET 1";
        const int MaxName = 60, MaxSize = 1000000;

        // Propres à l'écran du joueur : gardés dans ses presets, retirés d'un preset importé.
        static readonly string[] ScreenKeys = { "graphics.width", "graphics.height", "graphics.aspect", "graphics.fullScreen" };
        static readonly string[] Prefixes = { "graphics.", "views.cockpit.", "VR." };

        readonly string _dir;
        public PresetStore(string dir) { _dir = dir; }

        public static string CleanName(string name)
        {
            name = new string((name ?? "").Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
            return Cut(name, MaxName).Trim();
        }

        /// <summary>Coupe un nom trop long sans couper un emoji en deux.</summary>
        static string Cut(string s, int max)
        {
            if (s.Length <= max) return s;
            return s.Substring(0, char.IsHighSurrogate(s[max - 1]) ? max - 1 : max);
        }

        /// <summary>Fichiers illisibles ignorés : un preset abîmé ne bloque pas les autres.</summary>
        public List<Preset> List()
        {
            var list = new List<Preset>();
            if (!Directory.Exists(_dir)) return list;
            foreach (string f in Directory.GetFiles(_dir, "*" + Extension))
            {
                try { list.Add(Read(f)); } catch (FormatException) { } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            return list.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public Preset Find(string name)
        {
            name = CleanName(name);
            return List().FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.CurrentCultureIgnoreCase));
        }

        /// <summary>Enregistre les options du fichier, avec d'éventuels remplacements (réglages proposés). Remplace le preset du même nom.</summary>
        public Preset Save(string name, LuaOptions options, OptionsSchema schema, IEnumerable<Recommendation> changes = null)
        {
            var p = new Preset { Name = CleanName(name), Saved = DateTime.Now };
            foreach (string k in options.Keys)
                if (Allowed(k, options.Get(k), schema)) p.Values[k] = options.Get(k);
            if (changes != null)
                foreach (var c in changes)
                    if (p.Values.ContainsKey(c.Key)) p.Values[c.Key] = c.Proposed;
            return Store(p);
        }

        Preset Store(Preset p)
        {
            if (p.Name.Length == 0) throw new ArgumentException(T("Donnez un nom au preset."));
            if (p.Values.Count == 0) throw new InvalidOperationException(T("Aucune option à enregistrer."));
            var same = Find(p.Name);
            Directory.CreateDirectory(_dir);
            p.File = same != null ? same.File : Path.Combine(_dir, Guid.NewGuid().ToString("N") + Extension);
            Write(p, p.File);
            return p;
        }

        public void Rename(Preset p, string name)
        {
            name = CleanName(name);
            if (name.Length == 0) throw new ArgumentException(T("Donnez un nom au preset."));
            var same = Find(name);
            if (same != null && same.File != p.File) throw new InvalidOperationException(T("Un preset porte déjà ce nom."));
            p.Name = name;
            Write(p, p.File);
        }

        public void Delete(Preset p)
        {
            if (!string.Equals(Path.GetFullPath(Path.GetDirectoryName(p.File)), Path.GetFullPath(_dir), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(T("Ce fichier n'est pas un preset de Loucetios."));
            File.Delete(p.File);
        }

        public void Export(Preset p, string file) { Write(p, file); }

        /// <summary>Un nom déjà pris reçoit un numéro : un import ne remplace jamais un preset existant.</summary>
        public Preset Import(string file) { return Add(Read(file)); }

        Preset Add(Preset p)
        {
            foreach (string k in ScreenKeys) p.Values.Remove(k);
            string name = p.Name;
            for (int i = 2; Find(p.Name) != null; i++)
            {
                string suffix = " (" + i + ")";
                p.Name = Cut(name, MaxName - suffix.Length) + suffix;
            }
            return Store(p);
        }

        // ---------------------------------------------------------------- Partage par code

        const string CodePrefix = "LCT1-", CodeEnd = "fin";

        /// <summary>Preset compressé en une ligne de texte, à coller dans une discussion.</summary>
        public static string ToCode(Preset p)
        {
            var copy = new Preset { Name = p.Name, Saved = p.Saved, Values = p.Values.Where(v => !ScreenKeys.Contains(v.Key)).ToDictionary(v => v.Key, v => v.Value) };
            using (var m = new MemoryStream())
            {
                using (var z = new DeflateStream(m, CompressionMode.Compress, true))
                {
                    byte[] text = Encoding.UTF8.GetBytes(Serialize(copy) + CodeEnd);
                    z.Write(text, 0, text.Length);
                }
                return CodePrefix + Convert.ToBase64String(m.ToArray()).TrimEnd('=').Replace('+', '-').Replace('/', '_');
            }
        }

        public Preset ImportCode(string code)
        {
            code = new string((code ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray());
            if (!code.StartsWith(CodePrefix, StringComparison.Ordinal)) throw new FormatException(T("Ce code n'est pas un preset de Loucetios."));
            string b = code.Substring(CodePrefix.Length).Replace('-', '+').Replace('_', '/');
            byte[] packed;
            try { packed = Convert.FromBase64String(b.PadRight((b.Length + 3) / 4 * 4, '=')); }
            catch (FormatException) { throw new FormatException(T("Ce code est incomplet ou abîmé.")); }
            try
            {
                using (var z = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress))
                using (var m = new MemoryStream())
                {
                    var buffer = new byte[8192];
                    int n;
                    while ((n = z.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        m.Write(buffer, 0, n);
                        if (m.Length > MaxSize) throw new FormatException(T("Ce code est trop grand."));
                    }
                    string text = Encoding.UTF8.GetString(m.ToArray());
                    if (!text.EndsWith("\n" + CodeEnd, StringComparison.Ordinal)) throw new InvalidDataException();
                    return Add(Parse(text.Split('\n')));
                }
            }
            catch (InvalidDataException) { throw new FormatException(T("Ce code est incomplet ou abîmé.")); }
        }

        /// <summary>Différences avec les réglages actuels, prêtes à être appliquées.</summary>
        public static List<Recommendation> Compare(Preset p, LuaOptions options, OptionsSchema schema)
        {
            var list = new List<Recommendation>();
            foreach (var v in p.Values)
            {
                string now = options.Get(v.Key);
                if (now == null || LuaValue.Same(now, v.Value) || !Allowed(v.Key, v.Value, schema)) continue;
                list.Add(new Recommendation { Key = v.Key, Label = Labels.Name(v.Key), Current = now, Proposed = v.Value, Reason = T("Preset « {0} ».", p.Name) });
            }
            return list;
        }

        static bool Allowed(string key, string value, OptionsSchema schema)
        {
            if (!Prefixes.Any(p => key.StartsWith(p, StringComparison.Ordinal))) return false;
            if (key == "graphics.fullScreen") return value == "true" || value == "false";
            if (ScreenKeys.Contains(key))
            {
                double d;
                return LuaValue.TryNumber(value, out d) && d > 0 && d <= 32768;
            }
            return schema.Accepts(key, value);
        }

        static string Serialize(Preset p)
        {
            var b = new StringBuilder().Append(Header).Append('\n').Append("nom\t").Append(p.Name).Append('\n')
                .Append("date\t").Append(p.Saved.ToString("s", CultureInfo.InvariantCulture)).Append('\n');
            foreach (var v in p.Values.OrderBy(v => v.Key, StringComparer.Ordinal)) b.Append(v.Key).Append('\t').Append(v.Value).Append('\n');
            return b.ToString();
        }

        static void Write(Preset p, string file)
        {
            string temp = file + ".tmp";
            File.WriteAllText(temp, Serialize(p), new UTF8Encoding(false));
            if (File.Exists(file)) File.Replace(temp, file, null); else File.Move(temp, file);
        }

        static Preset Read(string file)
        {
            if (new FileInfo(file).Length > MaxSize) throw new FormatException(T("Ce fichier n'est pas un preset de Loucetios."));
            var p = Parse(File.ReadAllLines(file, Encoding.UTF8));
            p.File = file;
            return p;
        }

        static Preset Parse(string[] lines)
        {
            if (lines.Length < 3 || lines[0] != Header || !lines[1].StartsWith("nom\t") || !lines[2].StartsWith("date\t"))
                throw new FormatException(T("Ce fichier n'est pas un preset de Loucetios."));
            var p = new Preset { Name = CleanName(lines[1].Substring(4)) };
            if (p.Name.Length == 0) p.Name = T("Sans nom");
            DateTime.TryParse(lines[2].Substring(5), CultureInfo.InvariantCulture, DateTimeStyles.None, out p.Saved);
            foreach (string l in lines.Skip(3))
            {
                int tab = l.IndexOf('\t');
                if (tab <= 0) continue;
                string key = l.Substring(0, tab), value = l.Substring(tab + 1);
                if (Prefixes.Any(x => key.StartsWith(x, StringComparison.Ordinal)) && LuaValue.IsScalar(value)) p.Values[key] = value;
            }
            return p;
        }
    }
}
