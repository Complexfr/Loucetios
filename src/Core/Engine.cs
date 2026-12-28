using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;

namespace Loucetios.Core
{
    public sealed class Analysis
    {
        public List<Recommendation> Items = new List<Recommendation>();
        public int GpuLevel, CpuLevel, TargetFps;
        public bool GpuEstimated, CpuEstimated;
        public string Summary = "";
    }

    /// <summary>
    /// Transforme le scan en réglages proposés. Les règles sont documentées dans SOURCES.md.
    /// Profil Performance : ne propose jamais une valeur plus coûteuse que l'actuelle.
    /// </summary>
    public static class Engine
    {
        sealed class Context
        {
            public LuaOptions Options;
            public OptionsSchema Schema;
            public Profile Profile;
            public List<Recommendation> Items;
            public Dictionary<string, string> Final = new Dictionary<string, string>();

            public string Now(string key)
            {
                string v;
                return Final.TryGetValue(key, out v) ? v : Options.Get(key);
            }
        }

        static readonly string[] VisibilityOrder = { "Low", "Medium", "High", "Ultra", "Extreme" };

        public static Analysis Analyse(PcInfo pc, LuaOptions options, OptionsSchema schema, Profile profile, Usage usage, Autoexec auto = null, int target = 0, int cpuShift = 0)
        {
            var a = new Analysis();
            var x = new Context { Options = options, Schema = schema, Profile = profile, Items = a.Items };
            int p = (int)profile;
            bool vr = usage == Usage.VR;
            bool perf = profile == Profile.Performance;

            int score = Hardware.GpuScore(pc, out a.GpuEstimated);
            int c = a.CpuLevel = Math.Max(0, Hardware.CpuClass(pc, out a.CpuEstimated) - cpuShift);
            double pixels = Pixels(pc, options, vr);
            int refresh = pc.RefreshHz > 0 ? pc.RefreshHz : 60;
            a.TargetFps = target > 0 ? target : vr ? 72 : Math.Max(60, Math.Min(refresh, perf ? 120 : profile == Profile.Balanced ? 90 : 60));

            // Repère : indice 100 (RTX 3060) pour du 1440p à 60 images/s. La charge augmente un peu moins vite que les pixels.
            double ratio = score / (100.0 * Math.Pow(pixels / 3.69, 0.8) * a.TargetFps / 60.0);
            int g = a.GpuLevel = ratio < 0.5 ? 0 : ratio < 0.9 ? 1 : ratio < 1.5 ? 2 : 3;

            Upscaling(x, pc, g, vr);

            string ed = T(" Préréglages officiels de DCS : ");
            // Charge graphique. Les pourcentages viennent d'une mesure publique (9800X3D + RTX 4080, 4K).
            Rank(x, "graphics.SSAO", Pick(p, g, "0000", "0001", "0012"), Impact.High, T("Environ 15 % du temps de rendu sur un banc d'essai public.{0}désactivé en Bas et Moyen.", ed));
            Rank(x, "graphics.clouds", vr ? Pick(p, g, "0001", "0111", "1122") : Pick(p, g, "0112", "0122", "1223"), Impact.High, T("Environ 10 % du temps de rendu sur un banc d'essai public."));
            Rank(x, "graphics.water", Pick(p, g, "0011", "0112", "1122"), Impact.Medium, T("Environ 8 % du temps de rendu sur un banc d'essai public."));
            Rank(x, "graphics.SSLR", Pick(p, g, "0000", "0000", "0001"), Impact.Medium, T("Charge la carte graphique et crée des artefacts.{0}désactivé en Bas, Moyen et VR.", ed));
            Rank(x, "graphics.shadows", Pick(p, g, "1223", "1233", "2344"), Impact.High, T("Charge la carte graphique et le processeur. La résolution des ombres double à chaque cran (1024, 2048, 4096, 8192)."));
            Rank(x, "graphics.secondaryShadows", profile == Profile.Quality ? null : "0", Impact.Low, T("Gain visuel faible selon les retours de joueurs."));
            int shadows;
            if (int.TryParse(x.Now("graphics.shadows"), out shadows) && shadows <= 1)
                Rank(x, "graphics.SSS", "0", Impact.Low, T("DCS le désactive lui-même quand les ombres sont plates ou coupées."));
            else
                Rank(x, "graphics.SSS", Pick(p, g, "0000", "0000", "0011"), Impact.Medium, T("Gain visuel faible.{0}désactivé en Bas, Moyen et VR.", ed));
            FlatShadows(x, p, c);
            Rank(x, "graphics.volumetricLights", profile == Profile.Performance ? "0" : null, Impact.Medium, T("Effet de lumière calculé par la carte graphique.{0}désactivé en Bas.", ed));
            Rank(x, "graphics.cockpitGI", perf || vr ? "0" : null, Impact.Medium, T("Éclairage indirect du cockpit.{0}désactivé en Bas, Moyen et VR.", ed));
            Rank(x, "graphics.heatBlr", perf || vr ? "0" : null, Impact.Low, T("Effet derrière les réacteurs, visible surtout en vue externe."));
            Rank(x, "graphics.motionBlur", "0", Impact.Low, T("Coûte du rendu et réduit la netteté. Désactivé dans tous les préréglages de DCS."));
            Rank(x, "graphics.DOF", "0", Impact.Low, T("Coûte du rendu et floute l'image. Désactivé dans tous les préréglages de DCS."));
            Rank(x, "graphics.LensEffects", profile == Profile.Quality ? null : "0", Impact.Low, T("Désactivé dans tous les préréglages de DCS."));
            Rank(x, "graphics.rainDroplets", perf || vr ? "0" : null, Impact.Low, T("Désactivé dans tous les préréglages de DCS."));

            // Charge processeur
            Visibility(x, p, c);
            Rank(x, "graphics.civTraffic", profile == Profile.Quality ? null : LuaValue.String(""), Impact.Medium, T("Chaque véhicule est simulé par le processeur."));
            Slider(x, "graphics.forestDistanceFactor", new[] { new[] { .5, .6, .7, .8 }, new[] { .6, .7, .8, 1 }, new[] { .8, 1, 1, 1 } }[p][c], Impact.Medium, T("Moins d'arbres à afficher au loin. DCS utilise 0,7 en préréglage Moyen."));
            Slider(x, "graphics.clutterMaxDistance", new[] { 0, 0, 500 }[p], Impact.Medium, T("L'herbe n'est visible qu'au ras du sol."));
            Slider(x, "graphics.chimneySmokeDensity", new[] { 0, 1, 5 }[p], Impact.Low, T("Peu visible en vol. DCS utilise 1 en préréglage Bas."));

            // Mémoire
            Memory(x, pc, p, vr);

            // Cockpit
            Bool(x, "views.cockpit.mirrors", perf ? "false" : null, "false", Impact.High, T("Les rétroviseurs redessinent la scène une seconde fois."));
            Bool(x, "views.cockpit.avionicsMFDEveryFrame", profile == Profile.Quality ? null : "false", "false", Impact.Medium, T("Les écrans du cockpit ne sont plus redessinés à chaque image. Ils peuvent paraître moins fluides."));
            Rank(x, "views.cockpit.avionics", perf && g == 0 ? "1" : null, Impact.Low, T("Réduit la définition des écrans du cockpit."));
            Rank(x, "graphics.anisotropy", perf ? (g == 0 ? "2" : null) : "4", Impact.Low, T("Coût très faible sur une carte récente : inutile de s'en priver."));

            // Fluidité
            Bool(x, "graphics.sync", perf || vr ? "false" : null, "false", Impact.Medium, T("La synchro verticale peut diviser la cadence par deux dès que l'écran n'est plus suivi. Des déchirures d'image sont possibles sans écran FreeSync ou G-Sync."));
            double cap;
            int need = vr ? 90 : refresh;
            if (LuaValue.TryNumber(options.Get("graphics.maxFPS"), out cap) && cap < need)
                Force(x, "graphics.maxFPS", LuaValue.Number(Math.Min(300, Math.Max(180, refresh))), Impact.High, T("La limite actuelle ({0}) est inférieure à ce que l'affichage peut montrer.", cap));

            if (vr)
            {
                double density;
                if (LuaValue.TryNumber(options.Get("VR.pixel_density"), out density) && density > 1)
                    Force(x, "VR.pixel_density", "1", Impact.High, T("Le coût augmente avec le carré de la valeur : {0} = {1} fois plus de pixels.", density.ToString("0.##"), (density * density).ToString("0.#")));
                Bool(x, "VR.bloom", profile == Profile.Quality ? null : "false", "false", Impact.Low, T("Effet lumineux facultatif."));
                Bool(x, "VR.enableHMDMask", "true", "true", Impact.Medium, T("Ne calcule pas les pixels que les lentilles cachent."));
                if (perf && options.Get("VR.openxr_quadView") == "false" && schema.Accepts("VR.openxr_quadView", "true"))
                    a.Items.Add(new Recommendation { Key = "VR.openxr_quadView", Label = Labels.Name("VR.openxr_quadView"), Current = "false", Proposed = "true", Impact = Impact.High, Selected = false, Reason = T("Net au centre, allégé sur les bords. Le casque ou son logiciel OpenXR doit le prendre en charge. Aide la carte graphique, mais charge plus le processeur.") });
            }

            // Hors du menu graphique
            if (profile != Profile.Quality && options.Get("plugins.Tacview.tacviewModuleEnabled") == "true" && options.Get("plugins.Tacview.tacviewFlightDataRecordingEnabled") == "true")
                Force(x, "plugins.Tacview.tacviewDataCaptureMode", "16", Impact.Medium, T("Mode le moins coûteux selon l'éditeur. Les trajectoires sont un peu moins précises. Pour un gain maximal, coupez l'enregistrement dans les options Tacview."));
            if (auto != null && perf)
            {
                Hidden(a, auto, "autoexec.objects", Impact.Medium, T("Expérimental : moins d'objets lointains à traiter. Des joueurs signalent moins de saccades, sans mesure publiée. Peut réduire la portée des nacelles de visée."));
                Hidden(a, auto, "autoexec.disable_write_track", Impact.Low, T("Moins d'écritures disque en vol. Gain faible selon Eagle Dynamics. Vous n'aurez plus de replays exploitables."));
            }

            a.Items.Sort((l, r) => r.Impact != l.Impact ? r.Impact.CompareTo(l.Impact) : string.Compare(l.Label, r.Label, StringComparison.CurrentCulture));
            string[] gt = { T("très juste"), T("juste"), T("suffisante"), T("confortable") };
            string[] ct = { T("limité"), T("moyen"), T("rapide"), T("très rapide") };
            a.Summary = T("Objectif visé : {0} images/s. Carte graphique {1} pour cette définition, processeur {2} pour DCS.", a.TargetFps, gt[g], ct[c]);
            if (a.GpuEstimated) a.Summary += T(" Carte graphique non répertoriée : estimation d'après sa mémoire.");
            if (a.CpuEstimated) a.Summary += T(" Processeur non répertorié : niveau moyen supposé.");
            return a;
        }

        /// <summary>Réglage absent du menu de DCS : proposé, mais jamais coché d'office.</summary>
        static void Hidden(Analysis a, Autoexec auto, string key, Impact impact, string reason)
        {
            if (auto.Get(key) == "false")
                a.Items.Add(new Recommendation { Key = key, Label = Labels.Name(key), Current = "false", Proposed = "true", Impact = impact, Reason = reason, Selected = false });
        }

        static double Pixels(PcInfo pc, LuaOptions o, bool vr)
        {
            if (vr) return 8.0; // Ordre de grandeur pour deux yeux ; la définition réelle dépend du casque.
            double w, h;
            if (LuaValue.TryNumber(o.Get("graphics.width"), out w) && LuaValue.TryNumber(o.Get("graphics.height"), out h) && w * h > 500000)
                return w * h / 1e6;
            return pc.ScreenWidth > 0 ? pc.ScreenWidth * (double)pc.ScreenHeight / 1e6 : 2.07;
        }

        /// <summary>Une ligne par profil, un caractère par niveau de carte graphique.</summary>
        static string Pick(int profile, int level, params string[] rows) { return rows[profile][level].ToString(); }

        static void Upscaling(Context x, PcInfo pc, int g, bool vr)
        {
            string now = LuaValue.ToText(x.Options.Get("graphics.Upscaling"));
            bool perf = x.Profile == Profile.Performance;
            bool needed = perf ? g <= 2 : x.Profile == Profile.Balanced ? g <= 1 : g == 0;
            string why = T("Le jeu est calculé en définition réduite puis agrandi. Gain net si la carte graphique est la limite, nul si c'est le processeur.");

            // Le menu de DCS impose l'anti-aliasing associé : DLSS avec DLAA, FSR et NIS avec TAA.
            if (now == "OFF" && needed)
            {
                bool dlss = Hardware.SupportsDlss(pc.GpuName);
                if (Force(x, "graphics.Upscaling", LuaValue.String(dlss ? "DLSS" : "FSR"), Impact.High, why))
                    Force(x, "graphics.AA", LuaValue.String(dlss ? "DLAA" : "TAA"), Impact.Medium, T("DCS associe toujours cet anti-aliasing à ce type de mise à l'échelle."));
            }
            else if (now == "OFF" && perf && LuaValue.ToText(x.Options.Get("graphics.AA")) == "MSAA")
                Force(x, "graphics.AA", LuaValue.String("TAA"), Impact.High, T("Le MSAA est l'anti-aliasing le plus coûteux de DCS."));

            string mode = LuaValue.ToText(x.Now("graphics.Upscaling"));
            if (mode == "DLSS")
            {
                string v = perf ? new[] { "3", "2", "1", "1" }[g] : g == 0 ? "2" : "1";
                double cur, want;
                LuaValue.TryNumber(x.Options.Get("graphics.DLSS_PerfQuality"), out cur);
                LuaValue.TryNumber(v, out want);
                if (!perf || want > cur || cur < 1) Force(x, "graphics.DLSS_PerfQuality", v, Impact.High, why);
            }
            else if (mode == "FSR" || mode == "NIS")
            {
                double v = perf ? new[] { .59, .67, .77, .85 }[g] : x.Profile == Profile.Balanced ? new[] { .67, .77, .85, .9 }[g] : new[] { .77, .85, .9, .9 }[g];
                Slider(x, "graphics.Scaling", v, Impact.High, T("{0} En dessous de 0,6, les écrans du cockpit deviennent difficiles à lire.", why));
            }
        }

        static void FlatShadows(Context x, int p, int c)
        {
            // Valeurs non ordonnées : 0 = complètes (le plus coûteux), 1 = plates, 2 = désactivées.
            string want = p == 2 ? null : p == 0 && c == 0 ? "2" : "1";
            string now = x.Options.Get("graphics.flatTerrainShadows");
            if (want == null || now == null) return;
            double n, w;
            if (LuaValue.TryNumber(now, out n) && LuaValue.TryNumber(want, out w) && w > n)
                Force(x, "graphics.flatTerrainShadows", want, Impact.High, T("Gain important signalé au-dessus des villes et des forêts. DCS utilise « Plates » en préréglages Bas, Moyen et VR."));
        }

        static void Visibility(Context x, int p, int c)
        {
            string want = new[] { new[] { "Low", "Medium", "Medium", "High" }, new[] { "Medium", "Medium", "High", "High" }, new[] { "Medium", "High", "Ultra", "Extreme" } }[p][c];
            string now = LuaValue.ToText(x.Options.Get("graphics.visibRange"));
            int from = Array.IndexOf(VisibilityOrder, now), to = Array.IndexOf(VisibilityOrder, want);
            if (from < 0 || from == to || (p == 0 && to > from)) return;
            Force(x, "graphics.visibRange", LuaValue.String(want), Impact.High, T("Réglage qui pèse le plus sur le processeur. Bâtiments affichés jusqu'à 10 km (Basse), 15 (Moyenne), 20 (Haute), 25 (Ultra) ou 30 (Extrême)."));
        }

        static void Memory(Context x, PcInfo pc, int p, bool vr)
        {
            if (pc.VramGb > 0)
            {
                double v = pc.VramGb - (vr ? 3 : 0);
                // 12 Go : 11,4 Go occupés mesurés sur Syrie en multijoueur, textures au maximum.
                bool tight = v < (p == 0 ? 13 : 9.5);
                string tex = v < 5.5 ? "0" : tight && (p == 0 || v < 7.5) ? "1" : "2";
                Rank(x, "graphics.textures", tex, Impact.Medium, T("{0} Go de mémoire vidéo. Quand elle déborde, DCS saccade.", Math.Round(pc.VramGb)));
                string terrain = LuaValue.String(tight ? "min" : "max");
                string now = x.Options.Get("graphics.terrainTextures");
                if (now != null && !LuaValue.Same(now, terrain) && !(p == 0 && !tight))
                    Force(x, "graphics.terrainTextures", terrain, Impact.Medium, T("{0} Go de mémoire vidéo. Quand elle déborde, DCS saccade.", Math.Round(pc.VramGb)));
            }
            if (pc.RamGb > 0)
            {
                double ram = Math.Round(pc.RamGb);
                double radius = Math.Max(30000, Math.Min(150000, ram * 2000));
                Slider(x, "graphics.preloadRadius", radius, Impact.Low, T("Adapté à {0} Go de mémoire vive, à raison de 2 km par Go.", ram));
            }
        }

        /// <summary>Réglage dont le coût croît avec la valeur.</summary>
        static void Rank(Context x, string key, string want, Impact impact, string reason)
        {
            if (want == null) return;
            string now = x.Options.Get(key);
            double n, w;
            if (LuaValue.TryNumber(now, out n) && LuaValue.TryNumber(want, out w))
            {
                if (x.Profile == Profile.Performance && w >= n) return;
            }
            Force(x, key, want, impact, reason);
        }

        static void Slider(Context x, string key, double want, Impact impact, string reason)
        {
            double now;
            if (!LuaValue.TryNumber(x.Options.Get(key), out now)) return;
            if (x.Profile == Profile.Performance && want >= now) return;
            if (Math.Abs(want - now) <= 0.05 * Math.Max(Math.Abs(now), Math.Abs(want))) return; // écart imperceptible
            Force(x, key, LuaValue.Number(want), impact, reason);
        }

        static void Bool(Context x, string key, string want, string cheap, Impact impact, string reason)
        {
            if (want == null || (x.Profile == Profile.Performance && want != cheap)) return;
            Force(x, key, want, impact, reason);
        }

        static bool Force(Context x, string key, string want, Impact impact, string reason)
        {
            string now = x.Options.Get(key);
            if (now == null || LuaValue.Same(now, want) || !x.Schema.Accepts(key, want)) return false;
            x.Final[key] = want;
            x.Items.Add(new Recommendation { Key = key, Label = Labels.Name(key), Current = now, Proposed = want, Impact = impact, Reason = reason });
            return true;
        }
    }
}
