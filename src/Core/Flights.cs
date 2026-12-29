using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Loucetios.Core
{
    /// <summary>Un relevé de la surveillance. Une valeur négative signifie « non lue ».</summary>
    public sealed class Sample
    {
        public DateTime Time;
        public double Gpu = -1, VramMb = -1, GpuTemp = -1, FreeRamMb = -1, DcsRamMb = -1, MainThread = -1;

        static string N(double v) { return v.ToString("0.#", CultureInfo.InvariantCulture); }
        public string ToLine() { return string.Join("\t", new[] { Clock.ToUnix(Time).ToString(CultureInfo.InvariantCulture), N(Gpu), N(VramMb), N(GpuTemp), N(FreeRamMb), N(DcsRamMb), N(MainThread) }); }

        public static Sample Parse(string line)
        {
            string[] f = line.Split('\t');
            if (f.Length != 7) return null;
            var v = new double[7];
            for (int i = 0; i < 7; i++) if (!double.TryParse(f[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i])) return null;
            if (!Clock.Valid(v[0])) return null;
            return new Sample { Time = Clock.FromUnix(v[0]), Gpu = v[1], VramMb = v[2], GpuTemp = v[3], FreeRamMb = v[4], DcsRamMb = v[5], MainThread = v[6] };
        }
    }

    static class Clock
    {
        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        /// <summary>Une date hors de 1970-2100 vient d'un fichier abîmé.</summary>
        public static bool Valid(double s) { return s >= 0 && s < 4102444800; }
        public static DateTime FromUnix(double s) { return Epoch.AddSeconds(s).ToLocalTime(); }
        public static long ToUnix(DateTime t) { return (long)(t.ToUniversalTime() - Epoch).TotalSeconds; }
    }

    public sealed class ScriptCost { public string Name; public double MsPerSecond, MaxMs; }

    public enum Limit { Unknown, Cpu, Gpu, Vram, Ram, Cap }

    public sealed class Flight
    {
        public string File, Mission = "";
        public bool Multiplayer;
        public DateTime Start, End;
        public int Frames;
        public double Seconds, Fps, Low1, Median, StuttersPerMinute;
        public List<double> PerSecond = new List<double>();
        public List<Sample> Samples = new List<Sample>();
        public List<ScriptCost> Scripts = new List<ScriptCost>();
        public Limit Limit;
        public string Diagnosis = "", Advice = "";
        public bool Usable { get { return Seconds >= 60; } }
    }

    /// <summary>Lit les mesures écrites pendant le vol et en déduit les images par seconde, les saccades et le composant qui limite.</summary>
    public static class Flights
    {
        public static string LogDir(DcsInstall dcs) { return Path.Combine(dcs.ConfigDir, "Logs"); }

        public static List<Flight> Load(DcsInstall dcs, string monitorDir, double vramGb, double cap)
        {
            var list = new List<Flight>();
            string dir = LogDir(dcs);
            if (!Directory.Exists(dir)) return list;
            foreach (string f in Directory.GetFiles(dir, "loucetios-fps-*.tsv"))
            {
                try
                {
                    var flight = Read(f, UserFiles.SharedLines(f));
                    if (flight != null && flight.Mission.IndexOf(AutoFiles.Mission, StringComparison.OrdinalIgnoreCase) < 0) list.Add(flight);
                }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            var samples = Lines(monitorDir, "suivi-*.tsv").Select(Sample.Parse).Where(s => s != null).ToList();
            var scripts = Lines(dir, "loucetios-scripts-*.tsv").Select(l => l.Split('\t')).Where(f => f.Length == 7 && f[0] == "S").ToList();
            foreach (var f in list)
            {
                f.Samples = samples.Where(s => s.Time >= f.Start && s.Time <= f.End).OrderBy(s => s.Time).ToList();
                f.Scripts = Costs(scripts, f);
                Diagnose(f, vramGb, cap);
            }
            return list.OrderByDescending(f => f.Start).ToList();
        }

        static IEnumerable<string> Lines(string dir, string pattern)
        {
            var all = new List<string>();
            if (!Directory.Exists(dir)) return all;
            foreach (string f in Directory.GetFiles(dir, pattern))
            {
                try { all.AddRange(UserFiles.SharedLines(f)); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            return all;
        }

        public static Flight Read(string file, IEnumerable<string> lines)
        {
            var f = new Flight { File = file };
            var all = new List<int>();
            bool header = false;
            foreach (string line in lines)
            {
                if (!header) { if (line != "LOUCETIOS-FPS 1") return null; header = true; continue; }
                string[] p = line.Split('\t');
                if (p.Length == 2 && p[0] == "mission") f.Mission = p[1];
                else if (p.Length == 2 && p[0] == "multi") f.Multiplayer = p[1] == "true";
                else if (p.Length == 3 && p[0] == "F")
                {
                    double t;
                    if (!double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out t) || !Clock.Valid(t)) continue;
                    var ms = new List<int>();
                    foreach (string s in p[2].Split(','))
                    {
                        int v;
                        // Au-delà de 2 s, c'est un chargement ou une mise en veille, pas une saccade.
                        if (int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out v) && v <= 2000) ms.Add(v);
                    }
                    double sum = ms.Sum();
                    if (sum <= 0) continue;
                    f.End = Clock.FromUnix(t);
                    if (all.Count == 0) f.Start = f.End.AddSeconds(-1);
                    all.AddRange(ms);
                    f.PerSecond.Add(1000.0 * ms.Count / sum);
                }
            }
            if (all.Count == 0) return null;
            f.Frames = all.Count;
            f.Seconds = all.Sum(v => (double)v) / 1000;
            f.Fps = f.Frames / f.Seconds;
            all.Sort();
            f.Median = all[all.Count / 2];
            f.Low1 = 1000.0 / Math.Max(1, all[Math.Min(all.Count - 1, (int)(all.Count * 0.99))]);
            double hitch = Math.Max(50, 2.5 * f.Median);
            f.StuttersPerMinute = all.Count(v => v >= hitch) * 60 / f.Seconds;
            return f;
        }

        static List<ScriptCost> Costs(List<string[]> rows, Flight flight)
        {
            var sum = new Dictionary<string, double[]>();
            foreach (string[] r in rows)
            {
                double t, span, ms, max;
                if (!double.TryParse(r[1], NumberStyles.Float, CultureInfo.InvariantCulture, out t) || !double.TryParse(r[2], NumberStyles.Float, CultureInfo.InvariantCulture, out span)
                    || !double.TryParse(r[4], NumberStyles.Float, CultureInfo.InvariantCulture, out ms) || !double.TryParse(r[6], NumberStyles.Float, CultureInfo.InvariantCulture, out max) || !Clock.Valid(t)) continue;
                DateTime time = Clock.FromUnix(t);
                // La première tranche contient l'initialisation des scripts, avant le vol.
                if (time < flight.Start.AddSeconds(5) || time > flight.End.AddSeconds(5)) continue;
                double[] s;
                if (!sum.TryGetValue(r[3], out s)) sum[r[3]] = s = new double[3];
                s[0] += ms; s[1] += span; s[2] = Math.Max(s[2], max);
            }
            return sum.Where(s => s.Value[1] > 0).Select(s => new ScriptCost { Name = Path.GetFileNameWithoutExtension(s.Key), MsPerSecond = 1000 * s.Value[0] / s.Value[1], MaxMs = s.Value[2] })
                .OrderByDescending(s => s.MsPerSecond).ToList();
        }

        static double Middle(IEnumerable<double> values)
        {
            var v = values.Where(x => x >= 0).OrderBy(x => x).ToList();
            return v.Count == 0 ? -1 : v[v.Count / 2];
        }

        public static void Diagnose(Flight f, double vramGb, double cap)
        {
            var s = f.Samples;
            double gpu = Middle(s.Select(x => x.Gpu)), vram = Middle(s.Select(x => x.VramMb)), ram = Middle(s.Select(x => x.FreeRamMb));
            if (s.Count < 10 || gpu < 0)
            {
                f.Diagnosis = T("Composant limitant inconnu : Loucetios doit rester ouvert pendant le vol pour surveiller le PC.");
                return;
            }
            string load = T("Carte graphique occupée à {0} %.", gpu.ToString("0"));
            if (ram >= 0 && ram < 1500) { f.Limit = Limit.Ram; f.Diagnosis = T("La mémoire vive est presque pleine. {0}", load); f.Advice = T("Fermez des logiciels. Si cela se répète, passez à 32 ou 64 Go de mémoire vive."); }
            else if (vramGb > 0 && vram >= vramGb * 1024 * 0.95) { f.Limit = Limit.Vram; f.Diagnosis = T("La mémoire vidéo est pleine à {0} %. {1}", (100 * vram / (vramGb * 1024)).ToString("0"), load); f.Advice = T("Baissez les textures. Pour un achat, visez une carte avec plus de mémoire vidéo."); }
            else if (cap > 0 && f.Fps >= cap * 0.97) { f.Limit = Limit.Cap; f.Diagnosis = T("La limite de {0} images/s est atteinte. {1}", cap.ToString("0"), load); f.Advice = T("Ce PC a de la marge : montez la qualité ou relevez la limite."); }
            else if (gpu >= 93) { f.Limit = Limit.Gpu; f.Diagnosis = T("La carte graphique limite. {0}", load); f.Advice = T("Baissez l'échelle de rendu, les nuages, l'occlusion ambiante ou les ombres. Pour un achat, la carte graphique passe en premier."); }
            else if (gpu < 85) { f.Limit = Limit.Cpu; f.Diagnosis = T("Le processeur ou les scripts limitent. {0}", load); f.Advice = T("Baissez la distance de visibilité, le trafic civil et les scripts d'export. Pour un achat, le processeur passe en premier ; une nouvelle carte graphique n'apporterait presque rien."); }
            else { f.Diagnosis = T("Processeur et carte graphique sont proches de l'équilibre. {0}", load); f.Advice = T("Aucun composant ne limite nettement."); }
        }
    }

    /// <summary>Recherche guidée : un réglage par vol, gardé seulement si la mesure progresse nettement.</summary>
    public sealed class Trials
    {
        /// <summary>Un essai. Deux réglages liés sont changés ensemble et séparés par « ; ».</summary>
        public sealed class Step
        {
            public string Key, From, To;
            public double Fps;
            public string State = "attente"; // attente, encours, garde, retire, passe
            public string Label { get { return Labels.Name(Key.Split(';')[0]); } }

            public List<Recommendation> Changes(bool forward)
            {
                string[] k = Key.Split(';'), a = (forward ? From : To).Split(';'), b = (forward ? To : From).Split(';');
                return k.Select((key, i) => new Recommendation { Key = key, Label = Labels.Name(key), Current = a[i], Proposed = b[i], Reason = T("Recherche guidée.") }).ToList();
            }

            /// <summary>Le réglage peut être essayé : ses valeurs sont encore celles du départ.</summary>
            public bool Fits(LuaOptions o) { return At(o, true); }
            /// <summary>Les valeurs de l'essai sont toujours en place : le joueur n'y a pas touché.</summary>
            public bool Holds(LuaOptions o) { return At(o, false); }
            bool At(LuaOptions o, bool start) { return Changes(start).All(c => o.Get(c.Key) != null && LuaValue.Same(o.Get(c.Key), c.Current)); }
        }
        public const double Gain = 1.03; // sous 3 %, l'écart se confond avec la variation d'un vol à l'autre

        public double Best;
        public DateTime Since;
        public List<Step> Steps = new List<Step>();
        public Step Current { get { return Steps.FirstOrDefault(s => s.State == "encours"); } }
        public Step Next { get { return Steps.FirstOrDefault(s => s.State == "attente"); } }

        public static Trials Start(Flight reference, IEnumerable<Recommendation> items)
        {
            return new Trials { Best = reference.Fps, Steps = items.Select(r => new Step { Key = r.Key, From = r.Current, To = r.Proposed }).ToList() };
        }

        /// <summary>DCS associe toujours l'anti-aliasing à la mise à l'échelle : les essayer ensemble.</summary>
        public static List<Recommendation> Pair(IEnumerable<Recommendation> items)
        {
            var list = items.ToList();
            var up = list.FirstOrDefault(r => r.Key == "graphics.Upscaling");
            var aa = list.FirstOrDefault(r => r.Key == "graphics.AA");
            if (up == null || aa == null) return list;
            list.Remove(aa);
            list[list.IndexOf(up)] = new Recommendation { Key = up.Key + ";" + aa.Key, Current = up.Current + ";" + aa.Current, Proposed = up.Proposed + ";" + aa.Proposed };
            return list;
        }

        public void Begin(Step s, DateTime now) { s.State = "encours"; Since = now; }

        /// <summary>Vrai si le réglage est gardé, faux s'il faut le retirer.</summary>
        public bool Judge(Flight f)
        {
            var s = Current;
            s.Fps = f.Fps;
            bool keep = f.Fps >= Best * Gain;
            s.State = keep ? "garde" : "retire";
            if (keep) Best = f.Fps;
            return keep;
        }

        public void Save(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var c = CultureInfo.InvariantCulture;
            var lines = new List<string> { "LOUCETIOS-ESSAIS 1", Best.ToString("R", c) + "\t" + Clock.ToUnix(Since).ToString(c) };
            lines.AddRange(Steps.Select(s => string.Join("\t", new[] { s.Key, s.From, s.To, s.Fps.ToString("R", c), s.State })));
            System.IO.File.WriteAllLines(file, lines);
        }

        public static Trials Load(string file)
        {
            if (!System.IO.File.Exists(file)) return null;
            string[] l = System.IO.File.ReadAllLines(file);
            if (l.Length < 3 || l[0] != "LOUCETIOS-ESSAIS 1") return null;
            var c = CultureInfo.InvariantCulture;
            var t = new Trials();
            string[] head = l[1].Split('\t');
            double since;
            if (head.Length != 2 || !double.TryParse(head[0], NumberStyles.Float, c, out t.Best) || !double.TryParse(head[1], NumberStyles.Float, c, out since) || !Clock.Valid(since)) return null;
            t.Since = Clock.FromUnix(since);
            foreach (string line in l.Skip(2))
            {
                string[] f = line.Split('\t');
                if (f.Length != 5) return null;
                var s = new Step { Key = f[0], From = f[1], To = f[2], State = f[4] };
                double.TryParse(f[3], NumberStyles.Float, c, out s.Fps);
                t.Steps.Add(s);
            }
            return t;
        }
    }
}
