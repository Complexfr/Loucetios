using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Loucetios.Core
{
    /// <summary>
    /// Lit options.lua et remplace uniquement des valeurs simples déjà présentes.
    /// Le reste du fichier (ordre, commentaires, encodage) est conservé à l'octet près.
    /// </summary>
    public sealed class LuaOptions
    {
        // Latin-1 associe chaque octet à un caractère : l'aller-retour est sans perte, même pour de l'UTF-8.
        static readonly Encoding Raw = Encoding.GetEncoding("ISO-8859-1");

        sealed class Span { public int Start; public int End; }

        string _text;
        Dictionary<string, Span> _spans;

        LuaOptions(string text)
        {
            _text = text;
            _spans = new Parser(text).Parse();
        }

        public static LuaOptions Load(string path) { return FromBytes(File.ReadAllBytes(path)); }
        public static LuaOptions FromBytes(byte[] content) { return new LuaOptions(Raw.GetString(content)); }
        public static LuaOptions FromText(string text) { return new LuaOptions(text); }

        public byte[] ToBytes() { return Raw.GetBytes(_text); }
        public string Text { get { return _text; } }
        public IEnumerable<string> Keys { get { return _spans.Keys; } }

        /// <summary>Valeur Lua brute (ex. <c>"Ultra"</c>, <c>0.7</c>, <c>true</c>), ou null si la clé est absente.</summary>
        public string Get(string key)
        {
            Span s;
            return _spans.TryGetValue(key, out s) ? _text.Substring(s.Start, s.End - s.Start) : null;
        }

        public void Set(string key, string literal)
        {
            Span s;
            if (!_spans.TryGetValue(key, out s)) throw new KeyNotFoundException(T("Option absente : {0}", key));
            if (!LuaValue.IsScalar(literal)) throw new ArgumentException(T("Valeur Lua refusée : {0}", literal));
            _text = _text.Substring(0, s.Start) + literal + _text.Substring(s.End);
            _spans = new Parser(_text).Parse();
        }

        sealed class Parser
        {
            readonly string _t;
            int _p;
            readonly Dictionary<string, Span> _out = new Dictionary<string, Span>(StringComparer.Ordinal);

            public Parser(string text) { _t = text; }

            public Dictionary<string, Span> Parse()
            {
                Skip();
                if (string.CompareOrdinal(_t, _p, "\u00EF\u00BB\u00BF", 0, 3) == 0) _p += 3; // BOM UTF-8
                Skip();
                if (Identifier() != "options") throw Error(T("« options » attendu"));
                Expect('=');
                Table("");
                Skip();
                if (_p < _t.Length) throw Error(T("contenu inattendu après la table"));
                return _out;
            }

            void Table(string prefix)
            {
                Expect('{');
                int index = 1;
                while (true)
                {
                    Skip();
                    if (_p >= _t.Length) throw Error(T("table non fermée"));
                    if (_t[_p] == '}') { _p++; return; }

                    string name;
                    if (_t[_p] == '[')
                    {
                        _p++;
                        Skip();
                        int s = _p;
                        Scalar();
                        name = LuaValue.ToText(_t.Substring(s, _p - s));
                        Expect(']');
                        Expect('=');
                    }
                    else
                    {
                        int back = _p;
                        name = Identifier();
                        Skip();
                        if (name.Length > 0 && _p < _t.Length && _t[_p] == '=') _p++;
                        else { _p = back; name = (index++).ToString(CultureInfo.InvariantCulture); }
                    }

                    Skip();
                    string key = prefix.Length == 0 ? name : prefix + "." + name;
                    if (_p < _t.Length && _t[_p] == '{') Table(key);
                    else
                    {
                        int s = _p;
                        Scalar();
                        _out[key] = new Span { Start = s, End = _p };
                    }

                    Skip();
                    if (_p < _t.Length && (_t[_p] == ',' || _t[_p] == ';')) _p++;
                    else if (_p >= _t.Length || _t[_p] != '}') throw Error(T("« , » ou « } » attendu"));
                }
            }

            void Scalar()
            {
                if (_p >= _t.Length) throw Error(T("valeur attendue"));
                char c = _t[_p];
                if (c == '"' || c == '\'')
                {
                    _p++;
                    while (_p < _t.Length && _t[_p] != c)
                    {
                        if (_t[_p] == '\\') _p++;
                        _p++;
                    }
                    if (_p >= _t.Length) throw Error(T("chaîne non fermée"));
                    _p++;
                    return;
                }
                int s = _p;
                while (_p < _t.Length && (char.IsLetterOrDigit(_t[_p]) || _t[_p] == '.' || _t[_p] == '-' || _t[_p] == '+' || _t[_p] == '_')) _p++;
                if (_p == s) throw Error(T("valeur attendue"));
            }

            string Identifier()
            {
                int s = _p;
                while (_p < _t.Length && (char.IsLetterOrDigit(_t[_p]) || _t[_p] == '_')) _p++;
                return _t.Substring(s, _p - s);
            }

            void Expect(char c)
            {
                Skip();
                if (_p >= _t.Length || _t[_p] != c) throw Error(T("« {0} » attendu", c));
                _p++;
            }

            void Skip()
            {
                while (_p < _t.Length)
                {
                    if (char.IsWhiteSpace(_t[_p])) _p++;
                    else if (string.CompareOrdinal(_t, _p, "--", 0, 2) == 0)
                    {
                        if (string.CompareOrdinal(_t, _p, "--[[", 0, 4) == 0)
                        {
                            int e = _t.IndexOf("]]", _p, StringComparison.Ordinal);
                            if (e < 0) throw Error(T("commentaire non fermé"));
                            _p = e + 2;
                        }
                        else while (_p < _t.Length && _t[_p] != '\n') _p++;
                    }
                    else break;
                }
            }

            FormatException Error(string message)
            {
                int line = 1;
                for (int i = 0; i < _p && i < _t.Length; i++) if (_t[i] == '\n') line++;
                return new FormatException(T("options.lua, ligne {0} : {1}", line, message));
            }
        }
    }

    public static class LuaValue
    {
        public static bool IsScalar(string v)
        {
            if (string.IsNullOrEmpty(v)) return false;
            if (v == "true" || v == "false") return true;
            // Plus strict que TryNumber : « +1 » est un nombre pour .NET, mais une erreur de syntaxe pour Lua.
            if (Regex.IsMatch(v, @"\A-?([0-9]+\.?[0-9]*|\.[0-9]+)([eE][-+]?[0-9]+)?\z")) return true;
            if (v.Length < 2 || v[0] != '"' || v[v.Length - 1] != '"') return false;
            string inner = v.Substring(1, v.Length - 2);
            return inner.IndexOfAny(new[] { '"', '\\', '\n', '\r', '\0' }) < 0;
        }

        public static bool TryNumber(string v, out double d)
        {
            d = 0;
            return v != null && double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d);
        }

        public static string Number(double d) { return d.ToString("0.####", CultureInfo.InvariantCulture); }
        public static string String(string s) { return "\"" + s + "\""; }

        public static string ToText(string v)
        {
            if (v != null && v.Length >= 2 && (v[0] == '"' || v[0] == '\'')) return v.Substring(1, v.Length - 2);
            return v;
        }

        public static bool Same(string a, string b)
        {
            double x, y;
            if (TryNumber(a, out x) && TryNumber(b, out y)) return Math.Abs(x - y) < 1e-6;
            return ToText(a) == ToText(b);
        }
    }
}
