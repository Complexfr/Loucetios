using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Loucetios.Core
{
    /// <summary>Mesure d'un essai : temps moyen par image et cadence des 1 % les plus lents, sur la pire scène.</summary>
    public sealed class Shot
    {
        public double Ms, Low1;
        public double Fps { get { return 1000 / Ms; } }
    }

    /// <summary>Une option, ou plusieurs options liées, changée pendant l'auto-test.</summary>
    public sealed class Tweak
    {
        public string Label;
        public Dictionary<string, string> Set = new Dictionary<string, string>();
        public double Look;          // importance visuelle, sert à choisir quoi sacrifier ou relever en premier
        public double Gain;          // millisecondes gagnées par image ; négatif pour un réglage relevé
        public bool Up, Measured, Kept;
    }

    /// <summary>Un niveau de charge de la batterie complète, avec les options d'origine puis les options choisies.</summary>
    public sealed class Load
    {
        public int Units;
        public Shot Before, After;
        public bool Failed;          // DCS s'est fermé ou n'a pas ouvert la scène
    }

    /// <summary>Fichiers échangés avec le script qui tourne dans DCS.</summary>
    public static class AutoFiles
    {
        public const string Mission = "loucetios_autotest";

        public static string Order(int number, DateTime limit, bool stop, int level, IEnumerable<KeyValuePair<string, string>> set)
        {
            var s = new StringBuilder("LOUCETIOS-ORDRE 1\n");
            s.Append(Clock.ToUnix(limit).ToString(CultureInfo.InvariantCulture)).Append('\n').Append(number).Append('\n').Append(stop ? "fin" : "essai " + level).Append('\n');
            foreach (var p in set) s.Append(p.Key).Append('\t').Append(p.Value).Append('\n');
            return s.Append("FIN\n").ToString();
        }

        /// <summary>Résultat d'un essai, ou null tant qu'il n'est pas terminé.</summary>
        public static Shot Read(IEnumerable<string> lines, int number, out string step, out string error, out string refused)
        {
            step = error = refused = null;
            var means = new List<double>();
            var lows = new List<double>();
            bool done = false;
            foreach (string line in lines)
            {
                string[] f = line.Split('\t');
                int n;
                if (f.Length < 2 || !int.TryParse(f[1], out n)) continue;
                if (f[0] == "X" && n >= number - 1) error = f.Length > 2 ? f[2] : "?";
                if (n != number) continue;
                if (f[0] == "E" && f.Length > 2) step = f[2];
                else if (f[0] == "R" && f.Length > 2) refused = f[2];
                else if (f[0] == "F") done = true;
                else if (f[0] == "S" && f.Length > 5)
                {
                    var ms = new List<double>();
                    foreach (string s in f[5].Split(','))
                    {
                        double v;
                        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v > 0) ms.Add(v);
                    }
                    if (ms.Count < 20) { error = "images"; continue; }
                    means.Add(ms.Average());
                    ms.Sort();
                    lows.Add(1000 / ms[(int)(ms.Count * 0.99)]);
                }
            }
            return done && means.Count == 3 ? new Shot { Ms = means.Average(), Low1 = lows.Min() } : null;
        }
    }

    /// <summary>
    /// Recherche des meilleures options : mesure chaque réglage seul, garde ceux qui comptent, puis vérifie l'ensemble.
    /// Ne connaît pas DCS : la mesure est fournie par l'appelant.
    /// </summary>
    public sealed class AutoTest
    {
        sealed class Ladder { public string Key; public string[] Levels; public int Perf, Balanced, Top; public double Look; }

        // Niveaux du moins coûteux au plus coûteux. Les options lues seulement au démarrage de DCS n'y sont pas,
        // ni celles du cockpit, que les scènes de l'auto-test ne montrent pas.
        static readonly Ladder[] Ladders =
        {
            new Ladder { Key = "graphics.visibRange", Levels = new[] { "\"Low\"", "\"Medium\"", "\"High\"", "\"Ultra\"", "\"Extreme\"" }, Perf = 1, Balanced = 2, Top = 3, Look = 8 },
            new Ladder { Key = "graphics.shadows", Levels = new[] { "0", "1", "2", "3", "4" }, Perf = 2, Balanced = 3, Top = 4, Look = 8 },
            new Ladder { Key = "graphics.clouds", Levels = new[] { "0", "1", "2", "3" }, Perf = 1, Balanced = 2, Top = 3, Look = 6 },
            new Ladder { Key = "graphics.flatTerrainShadows", Levels = new[] { "2", "1", "0" }, Perf = 1, Balanced = 1, Top = 2, Look = 4 },
            new Ladder { Key = "graphics.water", Levels = new[] { "0", "1", "2" }, Perf = 0, Balanced = 1, Top = 2, Look = 4 },
            new Ladder { Key = "graphics.forestDistanceFactor", Levels = new[] { "0.5", "0.7", "1" }, Perf = 0, Balanced = 1, Top = 2, Look = 3 },
            new Ladder { Key = "graphics.SSAO", Levels = new[] { "0", "1", "2" }, Perf = 0, Balanced = 0, Top = 1, Look = 2 },
            new Ladder { Key = "graphics.SSLR", Levels = new[] { "0", "1" }, Perf = 0, Balanced = 0, Top = 1, Look = 2 },
            new Ladder { Key = "graphics.SSS", Levels = new[] { "0", "1" }, Perf = 0, Balanced = 0, Top = 1, Look = 2 },
            new Ladder { Key = "graphics.volumetricLights", Levels = new[] { "0", "1" }, Perf = 0, Balanced = 1, Top = 1, Look = 2 },
            new Ladder { Key = "graphics.clutterMaxDistance", Levels = new[] { "0", "500", "1000" }, Perf = 0, Balanced = 1, Top = 2, Look = 2 },
            new Ladder { Key = "graphics.secondaryShadows", Levels = new[] { "0", "1" }, Perf = 0, Balanced = 0, Top = 1, Look = 1 },
            new Ladder { Key = "graphics.civTraffic", Levels = new[] { "\"\"", "\"low\"", "\"medium\"", "\"high\"" }, Perf = 0, Balanced = 1, Top = 2, Look = 1 },
            new Ladder { Key = "graphics.heatBlr", Levels = new[] { "0", "1", "2" }, Perf = 0, Balanced = 1, Top = 2, Look = 1 },
        };

        const double MinGain = 0.02, Drift = 0.05;
        const int CheckEvery = 6;

        const int Heavy = 2, Extreme = 3;

        readonly Func<int, Dictionary<string, string>, Shot> _measure;
        readonly Action<int, int> _progress;
        readonly Profile _profile;
        readonly double _goal, _cap;
        readonly bool _full;
        int _done, _total, _level;

        public Dictionary<string, string> Base = new Dictionary<string, string>();
        public List<Tweak> Tweaks = new List<Tweak>();
        public Shot Before, After;
        public bool Disturbed, AtCap;
        public bool Spare;           // la scène calme laisse de la marge, mais elle ne suffit pas pour relever un réglage
        public bool Flat;            // aucun réglage essayé ne fait gagner d'images

        /// <summary>Niveaux de charge, du plus léger au plus lourd. Nombre d'unités : voir missions/generer.py.</summary>
        public readonly Load[] Loads = { new Load { Units = 11 }, new Load { Units = 131 }, new Load { Units = 361 }, new Load { Units = 811 } };

        /// <summary>Limite d'images pendant le test : deux fois l'objectif, pour ne pas pousser la carte sans raison.</summary>
        public static int Cap(int target) { return Math.Min(300, Math.Max(120, target * 2)); }

        public AutoTest(LuaOptions options, OptionsSchema schema, string gpu, Profile profile, int target, bool full, Func<int, Dictionary<string, string>, Shot> measure, Action<int, int> progress)
        {
            _measure = measure;
            _progress = progress;
            _profile = profile;
            _full = full;
            _goal = 1000.0 / target;
            _cap = 1000.0 / Cap(target);
            foreach (bool up in new[] { false, true })
            {
                if (up && profile == Profile.Performance) continue;
                foreach (var l in Ladders)
                {
                    int now = Level(l, options.Get(l.Key)), want = up ? (profile == Profile.Quality ? l.Top : l.Balanced) : (profile == Profile.Performance ? l.Perf : l.Balanced);
                    if (now < 0 || (up ? want <= now : want >= now) || !schema.Accepts(l.Key, l.Levels[want])) continue;
                    Add(options, up, l.Look, l.Key, l.Levels[want]);
                }
            }
            Upscaling(options, schema, gpu);
            foreach (string k in Tweaks.SelectMany(t => t.Set.Keys).Distinct()) Base[k] = options.Get(k);
        }

        /// <summary>Rang de la valeur actuelle, arrondi au niveau inférieur pour un curseur. -1 si elle est inconnue.</summary>
        static int Level(Ladder l, string now)
        {
            if (now == null) return -1;
            for (int i = 0; i < l.Levels.Length; i++) if (LuaValue.Same(l.Levels[i], now)) return i;
            double v, x;
            if (l.Key != "graphics.forestDistanceFactor" && l.Key != "graphics.clutterMaxDistance" || !LuaValue.TryNumber(now, out v)) return -1;
            int level = -1;
            for (int i = 0; i < l.Levels.Length; i++) if (LuaValue.TryNumber(l.Levels[i], out x) && v > x) level = i;
            return level;
        }

        void Add(LuaOptions options, bool up, double look, params string[] pairs)
        {
            var t = new Tweak { Label = Labels.Name(pairs[0]), Up = up, Look = look };
            for (int i = 0; i < pairs.Length; i += 2) t.Set[pairs[i]] = pairs[i + 1];
            if (t.Set.Any(s => options.Get(s.Key) == null) || t.Set.All(s => LuaValue.Same(options.Get(s.Key), s.Value))) return;
            Tweaks.Add(t);
        }

        void Upscaling(LuaOptions options, OptionsSchema schema, string gpu)
        {
            string mode = LuaValue.ToText(options.Get("graphics.Upscaling"));
            bool perf = _profile == Profile.Performance;
            double now;
            if (mode == "OFF")
            {
                bool dlss = Hardware.SupportsDlss(gpu);
                string up = LuaValue.String(dlss ? "DLSS" : "FSR"), aa = LuaValue.String(dlss ? "DLAA" : "TAA"), key = dlss ? "graphics.DLSS_PerfQuality" : "graphics.Scaling", value = dlss ? "1" : "0.77";
                if (schema.Accepts("graphics.Upscaling", up) && schema.Accepts("graphics.AA", aa) && schema.Accepts(key, value))
                    Add(options, false, 10, "graphics.Upscaling", up, "graphics.AA", aa, key, value);
            }
            else if (mode == "DLSS" && LuaValue.TryNumber(options.Get("graphics.DLSS_PerfQuality"), out now))
            {
                if (perf && now < 2) Add(options, false, 10, "graphics.DLSS_PerfQuality", "2");
                else if (!perf && now > 1) Add(options, true, 10, "graphics.DLSS_PerfQuality", "1");
            }
            else if ((mode == "FSR" || mode == "NIS") && LuaValue.TryNumber(options.Get("graphics.Scaling"), out now))
            {
                double low = perf ? 0.67 : 0.77, high = _profile == Profile.Quality ? 0.9 : 0.77;
                if (now > low + 0.02) Add(options, false, 10, "graphics.Scaling", LuaValue.Number(low));
                if (!perf && now < high - 0.02) Add(options, true, 10, "graphics.Scaling", LuaValue.Number(high));
            }
        }

        Shot Try(IEnumerable<Tweak> tweaks)
        {
            var set = new Dictionary<string, string>(Base);
            foreach (var t in tweaks) foreach (var s in t.Set) set[s.Key] = s.Value;
            var shot = _measure(_level, set);
            _progress(++_done, Math.Max(_total, _done));
            return shot;
        }

        /// <summary>Lance la recherche. Les réglages à garder ont Kept à vrai ; aucun si rien ne fait mieux que les réglages actuels.</summary>
        public void Run()
        {
            _total = _full ? 7 : 3;
            _progress(0, _total);
            Try(new Tweak[0]); // premier passage : textures et shaders se chargent, la mesure ne compte pas
            if (_full)
            {
                AtLoad(Extreme, new Tweak[0]);
                // Le niveau lourd vient en dernier : c'est sur lui que les options sont choisies.
                foreach (int level in new[] { 0, 1, Extreme, Heavy }) Loads[level].Before = AtLoad(level, new Tweak[0]);
            }
            Before = _full ? Loads[Heavy].Before : Try(new Tweak[0]);
            Search();
            var kept = Tweaks.Where(t => t.Kept).ToList();
            if (!_full || kept.Count == 0) return;
            Loads[Heavy].After = After;
            foreach (int level in new[] { 0, 1, Extreme }) if (Loads[level].After == null) Loads[level].After = AtLoad(level, kept);
        }

        /// <summary>Mesure à un niveau de charge. Seul le niveau extrême a le droit d'échouer : la batterie continue alors sans lui.</summary>
        Shot AtLoad(int level, IEnumerable<Tweak> tweaks)
        {
            if (Loads[level].Failed) return null;
            _level = level;
            try { return Try(tweaks); }
            catch (InvalidOperationException)
            {
                if (level != Extreme) throw;
                Loads[level].Failed = true;
                return null;
            }
        }

        void Search()
        {
            AtCap = Before.Ms <= _cap * 1.03;
            bool lower = _profile == Profile.Performance ? !AtCap : Before.Ms > _goal;
            bool spare = _profile != Profile.Performance && Before.Ms <= _goal * 0.85;
            Spare = spare && !_full;
            // La scène calme ne montre pas ce qu'un réglage coûte en multijoueur : ne rien relever sans mesure en forte charge.
            bool raise = spare && _full && Loads[Extreme].Before != null && Loads[Extreme].Before.Ms <= _goal;
            var list = Tweaks.Where(t => t.Up ? raise : lower).ToList();
            if (list.Count == 0) { After = Before; return; }
            _total = _done + list.Count + (list.Count + CheckEvery - 1) / CheckEvery + (_full ? 4 : 1);

            double reference = Before.Ms, noise = 0;
            for (int i = 0; i < list.Count; i += CheckEvery)
            {
                var group = list.Skip(i).Take(CheckEvery).ToList();
                var ms = group.Select(t => Try(new[] { t }).Ms).ToList();
                double again = Try(new Tweak[0]).Ms;
                if (Math.Abs(again / reference - 1) > Drift) Disturbed = true; else noise = Math.Max(noise, Math.Abs(again - reference));
                // Le PC chauffe ou ralentit peu à peu : comparer à la référence du même moment.
                for (int j = 0; j < group.Count; j++)
                {
                    group[j].Gain = reference + (again - reference) * (j + 1) / (group.Count + 1) - ms[j];
                    group[j].Measured = true;
                }
                reference = again;
            }

            double floor = Math.Max(MinGain * reference, 1.5 * noise);
            if (lower) Lower(list, reference, floor); else Raise(list, reference, floor);
        }

        void Lower(List<Tweak> list, double reference, double floor)
        {
            var order = list.Where(t => t.Gain >= floor).OrderByDescending(t => t.Gain / t.Look).ToList();
            Flat = order.Count == 0;
            if (Flat) { After = Before; return; }
            var kept = new List<Tweak>();
            double expected = reference;
            foreach (var t in order)
            {
                if (_profile != Profile.Performance && expected <= _goal * 0.97) break;
                kept.Add(t);
                expected -= t.Gain;
            }
            for (int left = 3; ; left--)
            {
                After = Try(kept);
                var next = order.Except(kept).FirstOrDefault();
                if (_profile == Profile.Performance || After.Ms <= _goal || next == null || left == 1) break;
                kept.Add(next);
            }
            // L'ensemble doit faire mieux que les réglages actuels, sinon rien ne change.
            if (After.Ms <= reference - floor) foreach (var t in kept) t.Kept = true; else After = Before;
        }

        /// <summary>Un réglage dont le coût ne se voit pas n'est pas relevé : le processeur peut le masquer. L'ensemble doit tenir l'objectif jusqu'au niveau extrême.</summary>
        void Raise(List<Tweak> list, double reference, double floor)
        {
            var kept = new List<Tweak>();
            double expected = reference;
            foreach (var t in list.Where(t => -t.Gain >= floor).OrderByDescending(t => t.Look / -t.Gain))
            {
                if (expected - t.Gain > _goal * 0.93) continue;
                kept.Add(t);
                expected -= t.Gain;
            }
            After = Before;
            for (int left = 3; left > 0 && kept.Count > 0; left--)
            {
                var shot = AtLoad(Heavy, kept);
                if (shot.Ms <= _goal)
                {
                    var extreme = AtLoad(Extreme, kept);
                    if (extreme == null) return;
                    if (extreme.Ms <= _goal)
                    {
                        After = shot;
                        Loads[Extreme].After = extreme;
                        foreach (var t in kept) t.Kept = true;
                        return;
                    }
                }
                kept.Remove(kept.OrderBy(t => t.Gain).First());
            }
        }

        public List<Recommendation> Result(LuaOptions options)
        {
            var list = new List<Recommendation>();
            foreach (var t in Tweaks.Where(t => t.Kept))
                foreach (var s in t.Set)
                    if (!LuaValue.Same(options.Get(s.Key), s.Value))
                        list.Add(new Recommendation { Key = s.Key, Label = Labels.Name(s.Key), Current = options.Get(s.Key), Proposed = s.Value, Reason = T("Auto-test.") });
            return list;
        }
    }
}
