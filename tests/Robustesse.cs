// Tests de robustesse : fichiers abîmés, valeurs extrêmes, suites d'actions au hasard. Aucun fichier de DCS n'est nécessaire.
// Lancés seuls par « dotnet run --project tests », avec les autres quand les deux fichiers de DCS sont donnés.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using Loucetios.Core;

static class Robustesse
{
    static int _failed, _count;
    static readonly Dictionary<string, int> Seen = new Dictionary<string, int>();
    static void Ok(bool condition, string name, string detail = "")
    {
        _count++;
        if (condition) return;
        _failed++;
        Seen.TryGetValue(name, out int n);
        Seen[name] = n + 1;
        if (n < 3) Console.WriteLine("ÉCHEC  " + name + (detail == "" ? "" : " : " + detail));
    }

    /// <summary>Exception levée par une action, sauf celles attendues.</summary>
    static string Bad(Action a, params Type[] expected)
    {
        try { a(); return null; }
        catch (Exception e) { return expected.Contains(e.GetType()) ? null : e.GetType().Name + " " + e.Message; }
    }

    static readonly string[] Steps = { "clouds", "water", "SSAO", "SSLR", "SSS", "shadows", "secondaryShadows", "volumetricLights", "cockpitGI", "heatBlr", "motionBlur", "DOF", "LensEffects", "rainDroplets", "flatTerrainShadows", "textures", "anisotropy" };
    static readonly int[] Max = { 3, 2, 2, 1, 1, 4, 1, 1, 1, 2, 2, 2, 3, 2, 2, 2, 4 };

    static string Combo(params string[] values) { return ":combo({" + string.Join(",", values.Select(v => "x:Value(" + v + ")")) + "})\n"; }

    static readonly string SchemaText = string.Concat(Steps.Select((s, i) => "graphics('" + s + "')" + Combo(Enumerable.Range(0, Max[i] + 1).Select(v => v.ToString()).ToArray())))
        + "graphics('visibRange')" + Combo("'Low'", "'Medium'", "'High'", "'Ultra'", "'Extreme'") + "graphics('civTraffic')" + Combo("''", "'low'", "'medium'", "'high'")
        + "graphics('Upscaling')" + Combo("'OFF'", "'DLSS'", "'FSR'", "'NIS'") + "graphics('AA')" + Combo("'OFF'", "'MSAA'", "'TAA'", "'DLAA'") + "graphics('DLSS_PerfQuality')" + Combo("0", "1", "2", "3", "4")
        + "graphics('terrainTextures')" + Combo("'min'", "'max'")
        + "graphics('Scaling'):slider(Range(0.5, 1))\ngraphics('maxFPS'):slider(Range(30, 300))\ngraphics('forestDistanceFactor'):slider(Range(0.5, 1))\ngraphics('clutterMaxDistance'):slider(Range(0, 1500))\n"
        + "graphics('chimneySmokeDensity'):slider(Range(0, 10))\ngraphics('preloadRadius'):slider(Range(100, 150000))\ngraphics('sync'):checkbox()\n"
        + "viewsCockpit('mirrors'):checkbox()\nviewsCockpit('avionicsMFDEveryFrame'):checkbox()\nviewsCockpit('avionics')" + Combo("0", "1", "2", "3")
        + "VR('pixel_density'):slider(Range(0.5, 2.5))\nVR('bloom'):checkbox()\nVR('enableHMDMask'):checkbox()\nVR('openxr_quadView'):checkbox()\n";

    static string Pick(Random r, params string[] v) { return v[r.Next(v.Length)]; }
    static string N(double v) { return LuaValue.Number(v); }

    static string RandomOptions(Random r, bool vr = false)
    {
        var b = new StringBuilder("options = {\n\t[\"difficulty\"] = {\n\t\t[\"units\"] = \"metric\",\n\t},\n\t[\"graphics\"] = {\n");
        for (int i = 0; i < Steps.Length; i++) b.Append("\t\t[\"" + Steps[i] + "\"] = " + r.Next(Max[i] + 1) + ",\n");
        Action<string, string> add = (k, v) => b.Append("\t\t[\"" + k + "\"] = " + v + ",\n");
        string up = Pick(r, "OFF", "DLSS", "FSR", "NIS");
        add("visibRange", "\"" + Pick(r, "Low", "Medium", "High", "Ultra", "Extreme") + "\""); add("civTraffic", "\"" + Pick(r, "", "low", "medium", "high") + "\"");
        add("Upscaling", "\"" + up + "\""); add("AA", "\"" + (up == "OFF" ? Pick(r, "OFF", "MSAA", "TAA", "DLAA") : up == "DLSS" ? "DLAA" : "TAA") + "\""); add("DLSS_PerfQuality", r.Next(5).ToString());
        add("terrainTextures", "\"" + Pick(r, "min", "max") + "\""); add("Scaling", N(0.5 + r.NextDouble() / 2)); add("maxFPS", r.Next(30, 301).ToString()); add("forestDistanceFactor", N(0.5 + r.NextDouble() / 2));
        add("clutterMaxDistance", r.Next(1501).ToString()); add("chimneySmokeDensity", r.Next(11).ToString()); add("preloadRadius", r.Next(100, 150001).ToString()); add("sync", Pick(r, "true", "false"));
        add("width", Pick(r, "1920", "2560", "3440", "3840")); add("height", Pick(r, "1080", "1440", "2160"));
        b.Append("\t},\n\t[\"views\"] = {\n\t\t[\"cockpit\"] = {\n");
        add("mirrors", Pick(r, "true", "false")); add("avionicsMFDEveryFrame", Pick(r, "true", "false")); add("avionics", r.Next(4).ToString());
        b.Append("\t\t},\n\t},\n\t[\"VR\"] = {\n");
        add("enable", vr ? "true" : "false"); add("pixel_density", N(0.5 + r.NextDouble() * 2)); add("bloom", Pick(r, "true", "false")); add("enableHMDMask", Pick(r, "true", "false")); add("openxr_quadView", Pick(r, "true", "false"));
        return b.Append("\t},\n\t[\"player\"] = \"Pilote \u00C3\u00A9 -- [[ }\",\n}\n").ToString();
    }

    static PcInfo RandomPc(Random r)
    {
        return new PcInfo
        {
            CpuName = Pick(r, "", "AMD Ryzen 7 5800X 8-Core Processor", "AMD Ryzen 7 9800X3D 8-Core Processor", "Intel(R) Core(TM) i5-7400 CPU @ 3.00GHz", "inconnu"), Cores = r.Next(0, 17),
            GpuName = Pick(r, "", "NVIDIA GeForce RTX 4090", "NVIDIA GeForce GTX 1060 6GB", "AMD Radeon RX 7700 XT", "NVIDIA GeForce RTX 3050 Laptop GPU", "inconnue"), VramGb = Pick(r, "0", "4", "6", "8", "12", "16", "24")[0] - '0' + r.Next(3) * 8,
            RamGb = new[] { 0, 8, 16, 32, 64, 128 }[r.Next(6)], RefreshHz = new[] { 0, 59, 60, 144, 240, 360, 540 }[r.Next(7)], ScreenWidth = r.Next(2) * 2560, ScreenHeight = 1440
        };
    }

    // ------------------------------------------------------------------------------------------------ Lecture des options

    static void Lua()
    {
        var r = new Random(1);
        for (int i = 0; i < 4000; i++)
        {
            string text = RandomOptions(r);
            var o = LuaOptions.FromText(text);
            string key = o.Keys.ElementAt(r.Next(o.Keys.Count()));
            var before = o.Keys.ToDictionary(k => k, k => o.Get(k));
            if (LuaValue.IsScalar(o.Get(key)))
            {
                o.Set(key, "\"nouveau\""); Ok(o.Keys.Count() == before.Count && before.All(b => b.Key == key || o.Get(b.Key) == b.Value), "options : une écriture ne touche qu'une valeur", key);
                o.Set(key, before[key]); Ok(o.Text == text, "options : retour à l'identique", key);
            }
            var chars = text.ToCharArray();
            for (int j = r.Next(1, 6); j > 0; j--) chars[r.Next(chars.Length)] = Pick(r, "{", "}", "\"", "\\", "[", "]", "-", "=", ",", "\0", "'")[0];
            string broken = new string(chars).Substring(0, r.Next(3) == 0 ? r.Next(chars.Length) : chars.Length);
            Ok(Bad(() => LuaOptions.FromText(broken), typeof(FormatException)) == null, "options abîmées : erreur claire", Bad(() => LuaOptions.FromText(broken), typeof(FormatException)));
        }
        foreach (string t in new[] { "", " ", "\u00EF", "\u00EF\u00BB", "\u00EF\u00BB\u00BF", "options", "options =", "options = {", "options = {}", "options = { a = \"\\", "options = { [", new string('\0', 5000), "--", "--[[", "options = nil" })
            Ok(Bad(() => LuaOptions.FromText(t), typeof(FormatException)) == null, "options limites : erreur claire", t.Replace('\0', '0') + " " + Bad(() => LuaOptions.FromText(t), typeof(FormatException)));
        foreach (string v in new[] { "+1", " 1", "1 ", "NaN", "Infinity", "-Infinity", "\u221E", "1,5", "--1", "(1)", "nil", "\"a", "\"", "\"a\"b\"", "\"\0\"" })
            Ok(!LuaValue.IsScalar(v), "valeur Lua incorrecte refusée", v);
        foreach (string v in new[] { "1", "-1", "0.5", "-0.25", "1e-05", "2.3888888888889", "\"\"", "\"DLSS\"", "true" }) Ok(LuaValue.IsScalar(v), "valeur Lua correcte acceptée", v);
    }

    // ------------------------------------------------------------------------------------------------ Conseils

    static void Advice(OptionsSchema schema)
    {
        var r = new Random(2);
        string[] cheaperWhenLower = Steps.Where(s => s != "flatTerrainShadows").Select(s => "graphics." + s).Concat(new[] { "graphics.preloadRadius", "graphics.forestDistanceFactor", "graphics.clutterMaxDistance", "graphics.Scaling", "VR.pixel_density" }).ToArray();
        for (int i = 0; i < 6000; i++)
        {
            var usage = (Usage)r.Next(2);
            var profile = (Profile)r.Next(3);
            var pc = RandomPc(r);
            int target = new[] { 0, 60, 90, 120, 144 }[r.Next(5)];
            var o = LuaOptions.FromText(RandomOptions(r, usage == Usage.VR));
            string id = profile + "/" + usage + "/" + target + "/" + pc.GpuName;
            Analysis a = null;
            string error = Bad(() => a = Engine.Analyse(pc, o, schema, profile, usage, Autoexec.FromText(""), target));
            Ok(error == null, "conseils : pas d'erreur", id + " " + error);
            if (error != null) continue;
            Ok(a.Items.Select(x => x.Key).Distinct().Count() == a.Items.Count, "conseils : pas de doublon", id);
            var game = a.Items.Where(x => !x.Key.StartsWith(Autoexec.Prefix)).ToList();
            foreach (var x in game)
            {
                Ok(schema.Accepts(x.Key, x.Proposed) && !LuaValue.Same(x.Current, x.Proposed), "conseils : valeur admise et différente", id + " " + x.Key + "=" + x.Proposed);
                if (profile == Profile.Performance && cheaperWhenLower.Contains(x.Key))
                    Ok(double.Parse(x.Proposed, CultureInfo.InvariantCulture) < double.Parse(x.Current, CultureInfo.InvariantCulture) || x.Key == "graphics.Scaling" && LuaValue.ToText(o.Get("graphics.Upscaling")) == "OFF", "conseils : Performances n'alourdit rien", id + " " + x.Key + " " + x.Current + " > " + x.Proposed);
                o.Set(x.Key, x.Proposed);
            }
            var again = Engine.Analyse(pc, o, schema, profile, usage, null, target);
            Ok(again.Items.Count == 0, "conseils : plus rien à proposer après application", id + " " + string.Join(",", again.Items.Select(x => x.Key + " " + x.Current + ">" + x.Proposed)));
            Ok(Bad(() => Advisor.Check(pc, new DcsInstall { ConfigDir = "DCS" })) == null, "constats : pas d'erreur");
        }
        // Puces dont le numéro se lit de travers
        foreach (var c in new[] { ("13th Gen Intel(R) Core(TM) i7-1355U", 2), ("12th Gen Intel(R) Core(TM) i7-1260P", 2), ("11th Gen Intel(R) Core(TM) i7-1185G7", 1), ("Intel(R) Core(TM) i5-1035G1 CPU", 1), ("Intel(R) Core(TM) i9-14900K", 2), ("Intel(R) Core(TM) i7-9700K CPU", 0), ("AMD Ryzen 7 5800X3D 8-Core Processor", 2), ("AMD Ryzen AI 9 HX 370 w/ Radeon 890M", 2), ("AMD Ryzen 9 9950X3D 16-Core Processor", 3) })
        {
            int level = Hardware.CpuClass(new PcInfo { CpuName = c.Item1, Cores = 8 }, out bool est);
            Ok(level == c.Item2 && !est, "processeur reconnu", c.Item1 + " : " + level);
        }
        foreach (var g in new[] { ("NVIDIA GeForce RTX 4070 SUPER", 218), ("NVIDIA GeForce RTX 4070 Ti", 235), ("NVIDIA GeForce RTX 3080 Ti Laptop GPU", 159), ("AMD Radeon RX 6800 XT", 200), ("AMD Radeon RX 6800S", 127), ("AMD Radeon(TM) RX 7600M XT", 84), ("AMD Radeon RX 7700S", 120), ("NVIDIA GeForce GTX 1660 SUPER", 70), ("Intel(R) Arc(TM) A770 Graphics", 105) })
        {
            int s = Hardware.GpuScore(new PcInfo { GpuName = g.Item1 }, out bool est);
            Ok(s == g.Item2 && !est, "carte graphique reconnue", g.Item1 + " : " + s);
        }
        Func<int, int, string, int> memory = (now, rated, type) => Advisor.Check(new PcInfo { RamGb = 32, RamSticks = 2, RamMhz = now, RamRatedMhz = rated, RamType = type }, null).Count(f => f.Detail.Contains("XMP"));
        Ok(memory(2666, 2667, "DDR4") == 1 && memory(3600, 3603, "DDR4") == 0, "mémoire : un écart d'arrondi n'est pas une alerte");
        Ok(memory(2667, 2667, "DDR4") == 1, "mémoire : 2667 est aussi une vitesse de base");
        Ok(memory(2133, 3200, "DDR4") == 1, "mémoire : un seul conseil XMP");
    }

    // ------------------------------------------------------------------------------------------------ Écriture et annulation

    static void Writing(OptionsSchema schema, string root)
    {
        var r = new Random(3);
        string saved = Path.Combine(root, "Saved Games", "DCS"), game = Path.Combine(root, "DCS World");
        Directory.CreateDirectory(Path.Combine(saved, "Config")); Directory.CreateDirectory(game);
        var dcs = new DcsInstall { InstallDir = game, ConfigDir = saved };
        for (int i = 0; i < 60; i++)
        {
            string backup = Path.Combine(root, "b" + i);
            var ap = new Applier(dcs, backup);
            File.WriteAllBytes(dcs.OptionsPath, Encoding.Latin1.GetBytes(RandomOptions(r)));
            string own = Pick(r, null, "", "-- moi", "a = 1\r\n", "x = 2\n\n");
            if (own == null) File.Delete(dcs.AutoexecPath); else File.WriteAllText(dcs.AutoexecPath, own);
            byte[] start = File.ReadAllBytes(dcs.OptionsPath);
            int done = 0;
            for (int j = 0; j < 5; j++)
            {
                var items = Engine.Analyse(RandomPc(r), LuaOptions.Load(dcs.OptionsPath), schema, (Profile)r.Next(3), (Usage)r.Next(2), Autoexec.Load(dcs.AutoexecPath)).Items.Where(x => r.Next(3) > 0).ToList();
                if (items.Count == 0) continue;
                ap.Apply(items); done++;
                System.Threading.Thread.Sleep(2);
            }
            while (done-- > 0) { ap.Undo(out int skipped); Ok(skipped == 0, "annulation : rien d'oublié"); }
            Ok(File.ReadAllBytes(dcs.OptionsPath).SequenceEqual(start), "annulations en chaîne : options à l'octet près");
            Ok((File.Exists(dcs.AutoexecPath) ? File.ReadAllText(dcs.AutoexecPath) : "") == (own ?? ""), "annulations en chaîne : autoexec à l'octet près", own);
            Ok(ap.LastBackup() == null, "annulations en chaîne : plus rien à annuler");
        }
        Ok(!Directory.GetFiles(saved, "*tmp*", SearchOption.AllDirectories).Any(), "aucun fichier temporaire ne reste");

        // Fichier tenu par un autre logiciel, ou en lecture seule : tout échoue proprement (règles propres à Windows)
        if (OperatingSystem.IsWindows())
            foreach (bool locked in new[] { true, false })
            {
                var ap = new Applier(dcs, Path.Combine(root, "verrou" + locked));
                File.WriteAllBytes(dcs.OptionsPath, Encoding.Latin1.GetBytes(RandomOptions(r)));
                string before = File.ReadAllText(dcs.OptionsPath);
                var water = LuaOptions.Load(dcs.OptionsPath).Get("graphics.water");
                var change = new[] { new Recommendation { Key = "graphics.water", Label = "Eau", Current = water, Proposed = water == "0" ? "1" : "0" } };
                if (!locked) File.SetAttributes(dcs.OptionsPath, FileAttributes.ReadOnly);
                string e;
                using (locked ? new FileStream(dcs.OptionsPath, FileMode.Open, FileAccess.Read, FileShare.Read) : null) e = Bad(() => ap.Apply(change));
                File.SetAttributes(dcs.OptionsPath, FileAttributes.Normal);
                bool written = File.ReadAllText(dcs.OptionsPath) != before;
                Console.WriteLine("options.lua " + (locked ? "verrouillé" : "en lecture seule") + " : " + (e ?? "écrit"));
                Ok(written == (e == null) && (ap.LastBackup() != null) == written, "options.lua bloqué : tout ou rien");
                Ok(!Directory.GetFiles(saved, "*tmp*", SearchOption.AllDirectories).Any(), "options.lua bloqué : aucun fichier temporaire");
            }

        // Le joueur ajoute ses lignes après le bloc de Loucetios
        foreach (string nl in new[] { "\n", "\r\n" })
        {
            var a = Autoexec.FromText("premier = 1");
            a.Set("autoexec.objects", "true");
            var b = Autoexec.FromText(Encoding.Latin1.GetString(a.ToBytes()) + "dernier = 2" + nl);
            b.Set("autoexec.objects", "false");
            var lines = Encoding.Latin1.GetString(b.ToBytes()).Split('\n').Select(l => l.Trim()).Where(l => l != "").ToArray();
            Ok(lines.SequenceEqual(new[] { "premier = 1", "dernier = 2" }), "autoexec : les lignes du joueur ne se collent pas", string.Join("|", lines));
        }
    }

    // ------------------------------------------------------------------------------------------------ Presets

    static void Presets(OptionsSchema schema, string root)
    {
        var r = new Random(4);
        var store = new PresetStore(Path.Combine(root, "presets"));
        string text = RandomOptions(r);
        var o = LuaOptions.FromText(text);
        string code = PresetStore.ToCode(store.Save("Base", o, schema));
        for (int i = 0; i < 3000; i++)
        {
            var c = code.ToCharArray();
            for (int j = r.Next(1, 4); j > 0; j--) c[r.Next(c.Length)] = "ABCxyz019-_ é"[r.Next(13)];
            string broken = new string(c, 0, r.Next(2) == 0 ? c.Length : r.Next(c.Length));
            Preset p = null;
            string e = Bad(() => p = store.ImportCode(broken), typeof(FormatException));
            Ok(e == null, "code de preset abîmé : erreur claire", e);
            if (p != null) { Ok(PresetStore.Compare(p, o, schema).All(x => schema.Accepts(x.Key, x.Proposed)), "code de preset abîmé : valeurs admises"); store.Delete(p); }
        }
        foreach (string bad in new[] { "LCT1-!!!", "LCT1-A", "LCT1-é" })
            try { store.ImportCode(bad); Ok(false, "code invalide refusé"); } catch (FormatException e) { Ok(e.Message.Contains("code"), "code invalide : message de Loucetios", e.Message); }
        // Un preset partagé ne doit jamais pouvoir écrire une valeur que Lua ne sait pas lire.
        foreach (string v in new[] { "+1", " 1", "1 ", "\t1", "NaN", "Infinity" })
        {
            string file = Path.Combine(root, "p.loucetios");
            File.WriteAllText(file, "LOUCETIOS-PRESET 1\nnom\tPiège\ndate\t2026-01-01T00:00:00\ngraphics.water\t" + v + "\n");
            foreach (string now in new[] { "0", "2" })
            {
                o.Set("graphics.water", now);
                Preset p = null;
                if (Bad(() => p = store.Import(file), typeof(FormatException), typeof(InvalidOperationException)) != null || p == null) continue;
                Ok(PresetStore.Compare(p, o, schema).Count == 0, "preset partagé : valeur illisible par Lua refusée", "[" + v + "]");
                store.Delete(p);
            }
        }
        string plane = new string('a', 59) + "\U0001F6E9";
        store.Save(plane, o, schema);
        Ok(store.Find(plane) != null, "nom coupé au milieu d'un emoji");
        foreach (string n in new[] { "CON", "..", "a/b\\c:*?\"<>|", "\u200F\u0627\u0644\u0639", "{0}", "'; --", "\t x \n" })
        {
            var p = store.Save(n, o, schema);
            Ok(store.Find(n) != null && Path.GetDirectoryName(p.File) == Path.Combine(root, "presets"), "nom de preset étrange", n);
            Ok(store.ImportCode(PresetStore.ToCode(p)).Name.EndsWith("(2)"), "nom étrange partagé par code", n);
        }
        File.WriteAllBytes(Path.Combine(root, "presets", "abime.loucetios"), new byte[4000]);
        Ok(store.List().Count > 5, "preset abîmé : les autres restent lisibles");
    }

    // ------------------------------------------------------------------------------------------------ Scripts d'export

    static void Exports(string root)
    {
        string saved = Path.Combine(root, "Saved2", "DCS"), scripts = Path.Combine(saved, "Scripts"), export = Path.Combine(scripts, "Export.lua");
        Directory.CreateDirectory(scripts);
        var probes = new Probes(new DcsInstall { InstallDir = Path.Combine(root, "DCS World"), ConfigDir = saved }, "-- fps", "local OFF = {\n--OFF--\n}\nlocal MEASURE = false --MEASURE--\n");
        var r = new Random(5);
        string[] lines = { "dofile(lfs.writedir()..'Scripts/A.lua')", "pcall(function() local d=require('lfs');dofile(d.writedir()..[[Mods\\Services\\DCS-SRS\\Scripts\\DCS-SimpleRadioStandalone.lua]]); end,nil);", "dofile(lfs.writedir()..[[Scripts\\Tacview GameExport.lua]])", "-- rien", "", "local x = 1" };
        for (int i = 0; i < 300; i++)
        {
            string nl = Pick(r, "\n", "\r\n"), text = Pick(r, "", "\u00EF\u00BB\u00BF") + string.Join(nl, Enumerable.Range(0, r.Next(1, 7)).Select(_ => Pick(r, lines))) + Pick(r, "", nl);
            if (text.Trim('\u00EF', '\u00BB', '\u00BF', ' ', '\r', '\n') == "") continue;
            File.WriteAllBytes(export, Encoding.Latin1.GetBytes(text));
            var keys = probes.List().Select(s => s.Key).ToList();
            string e = Bad(() =>
            {
                for (int j = 0; j < 8; j++)
                    if (keys.Count > 0 && r.Next(2) == 0) probes.SetEnabled(keys[r.Next(keys.Count)], r.Next(2) == 0); else probes.SetScripts(r.Next(2) == 0);
                Ok(probes.List().Select(s => s.Key).OrderBy(k => k).SequenceEqual(keys.OrderBy(k => k)), "scripts : liste stable");
                foreach (string k in keys) probes.SetEnabled(k, true);
                probes.SetScripts(false);
            });
            Ok(e == null, "scripts : pas d'erreur", e);
            Ok(File.ReadAllBytes(export).SequenceEqual(Encoding.Latin1.GetBytes(text)), "scripts : Export.lua rendu à l'octet près");
        }
        // Les autres logiciels sont désinstallés pendant que la mesure est active
        File.WriteAllText(export, lines[0]);
        probes.SetScripts(true);
        string only = File.ReadAllText(export);
        File.WriteAllText(export, only.Substring(0, only.IndexOf("dofile(lfs.writedir()..'Scripts/A")));
        Ok(Bad(() => probes.SetScripts(false)) == null && !probes.ScriptsOn, "scripts : la mesure s'arrête même si Export.lua ne contient plus rien d'autre");
    }

    // ------------------------------------------------------------------------------------------------ Mesures et recherche guidée

    static void Measures(OptionsSchema schema, string root)
    {
        var r = new Random(6);
        string saved = Path.Combine(root, "Saved3", "DCS"), logs = Path.Combine(saved, "Logs"), follow = Path.Combine(root, "suivi");
        Directory.CreateDirectory(logs); Directory.CreateDirectory(follow);
        var dcs = new DcsInstall { ConfigDir = saved };
        string good = "LOUCETIOS-FPS 1\nmission\tTest\nmulti\tfalse\n" + string.Concat(Enumerable.Range(0, 20).Select(i => "F\t" + (1798000000 + i) + "\t" + string.Join(",", Enumerable.Repeat("20", 50)) + "\n"));
        string sample = string.Concat(Enumerable.Range(0, 10).Select(i => (1798000000 + 2 * i) + "\t60\t8000\t50\t30000\t20000\t90\n"));
        string script = string.Concat(Enumerable.Range(0, 5).Select(i => "S\t" + (1798000000 + 5 * i) + "\t5000\ta.lua\t10\t5\t3\n"));
        Func<string, string> spoil = t =>
        {
            var c = t.ToCharArray();
            for (int j = r.Next(1, 8); j > 0; j--) c[r.Next(c.Length)] = "\t\n0-,.e9NS\0"[r.Next(11)];
            return new string(c, 0, r.Next(3) == 0 ? r.Next(c.Length) : c.Length);
        };
        for (int i = 0; i < 1500; i++)
        {
            File.WriteAllText(Path.Combine(logs, "loucetios-fps-1.tsv"), spoil(good)); File.WriteAllText(Path.Combine(logs, "loucetios-scripts-1.tsv"), spoil(script)); File.WriteAllText(Path.Combine(follow, "suivi-1.tsv"), spoil(sample));
            List<Flight> list = null;
            string e = Bad(() => list = Flights.Load(dcs, follow, 12, 180));
            Ok(e == null, "mesures abîmées : pas d'erreur", e);
            if (list != null) Ok(list.All(f => f.PerSecond.Count > 0 && f.Fps > 0 && !double.IsNaN(f.Fps) && !double.IsInfinity(f.Fps)), "mesures abîmées : chiffres lisibles");
        }
        foreach (string t in new[] { "1e300", "99999999999999999999", "-1e300", "NaN", "Infinity" })
        {
            Ok(Bad(() => Flights.Read("x", new[] { "LOUCETIOS-FPS 1", "F\t" + t + "\t20,20" })) == null, "mesure : date impossible ignorée", t);
            Ok(Bad(() => Sample.Parse(t + "\t1\t1\t1\t1\t1\t1")) == null, "surveillance : date impossible ignorée", t);
        }

        // Le joueur change le réglage en cours d'essai
        var o = LuaOptions.FromText(RandomOptions(r));
        o.Set("graphics.water", "2");
        var trial = Trials.Start(new Flight { Fps = 50 }, new[] { new Recommendation { Key = "graphics.water", Current = "2", Proposed = "0" } });
        Ok(trial.Next.Fits(o) && !trial.Next.Holds(o), "essai pas encore appliqué");
        o.Set("graphics.water", "0");
        Ok(trial.Next.Holds(o), "essai en place");
        o.Set("graphics.water", "1");
        Ok(!trial.Next.Holds(o), "essai modifié par le joueur : repéré");
        string file = Path.Combine(root, "essais.tsv");
        trial.Begin(trial.Next, DateTime.Now); trial.Save(file);
        string saved0 = File.ReadAllText(file);
        for (int i = 0; i < 500; i++) { File.WriteAllText(file, spoil(saved0)); string e = Bad(() => { var t = Trials.Load(file); if (t != null) { var _ = t.Steps.Select(s => s.Label + s.Fits(o) + s.Holds(o)).ToList(); } }); Ok(e == null, "essais abîmés : pas d'erreur", e); }
    }

    // ------------------------------------------------------------------------------------------------ Auto-test

    static void Auto(OptionsSchema schema)
    {
        var r = new Random(7);
        for (int i = 0; i < 1500; i++)
        {
            var o = LuaOptions.FromText(RandomOptions(r));
            var profile = (Profile)r.Next(3);
            bool full = r.Next(2) == 0, weak = r.Next(4) == 0;
            int target = new[] { 60, 72, 90, 120, 144 }[r.Next(5)], calls = 0;
            double noise = new[] { 0, 0.01, 0.1, 0.5 }[r.Next(4)], basis = 4 + r.NextDouble() * 30;
            var cost = new Dictionary<string, double>();
            Shot last = null;
            var t = new AutoTest(o, schema, Pick(r, "NVIDIA GeForce RTX 4070", "AMD Radeon RX 7700 XT", ""), profile, target, full, (level, set) =>
            {
                if (++calls > 60) throw new Exception("boucle");
                if (weak && level == 3) throw new InvalidOperationException();
                double ms = basis + level * 3;
                foreach (var s in set) { string k = s.Key + s.Value; if (!cost.ContainsKey(k)) cost[k] = r.NextDouble() * 3; ms += cost[k]; }
                ms = Math.Max(1000.0 / AutoTest.Cap(target), ms * (1 + noise * (r.NextDouble() - 0.5)));
                return last = new Shot { Ms = ms, Low1 = 700 / ms };
            }, (a, b) => Ok(a <= b, "auto-test : avancement cohérent"));
            string e = Bad(t.Run);
            Ok(e == null, "auto-test au hasard : pas d'erreur", profile + "/" + full + " " + e);
            if (e != null) continue;
            var result = t.Result(o);
            Ok(result.All(x => schema.Accepts(x.Key, x.Proposed)) && result.Select(x => x.Key).Distinct().Count() == result.Count, "auto-test au hasard : résultat applicable");
            Ok(t.Tweaks.Where(x => x.Kept).All(x => !x.Up) || t.After.Fps >= target - 0.01, "auto-test au hasard : relever tient l'objectif");
            Ok(result.Count == 0 || t.Tweaks.Any(x => x.Kept && x.Up) || t.After.Ms < t.Before.Ms * (1 + noise), "auto-test au hasard : garder veut dire gagner");
            Ok(profile != Profile.Performance || t.Tweaks.All(x => !x.Up), "auto-test au hasard : Performances ne relève rien");
        }
        string lines = "E\t1\tville\nS\t1\tville\t1\t2\t" + string.Join(",", Enumerable.Repeat("10.00", 50)) + "\nS\t1\tb\t1\t2\t" + string.Join(",", Enumerable.Repeat("12.00", 50)) + "\nS\t1\tc\t1\t2\t" + string.Join(",", Enumerable.Repeat("9.00", 50)) + "\nF\t1\nX\t1\tpause";
        for (int i = 0; i < 3000; i++)
        {
            var c = lines.ToCharArray();
            for (int j = r.Next(1, 8); j > 0; j--) c[r.Next(c.Length)] = "\t\n0-,.e9NSFX\0"[r.Next(13)];
            Shot shot = null;
            string e = Bad(() => shot = AutoFiles.Read(new string(c, 0, r.Next(c.Length + 1)).Split('\n'), 1, out _, out _, out _));
            Ok(e == null && (shot == null || shot.Ms > 0 && !double.IsInfinity(shot.Ms)), "résultat d'essai abîmé : pas d'erreur", e);
        }
    }

    // ------------------------------------------------------------------------------------------------ Entretien

    static void Care(string root)
    {
        string saved = Path.Combine(root, "Saved4", "DCS"), state = Path.Combine(root, "etat");
        Directory.CreateDirectory(Path.Combine(saved, "Config"));
        var dcs = new DcsInstall { ConfigDir = saved, Version = "1" };
        File.WriteAllText(dcs.OptionsPath, RandomOptions(new Random(8)));
        UpdateWatch.Check(dcs, state);
        string copy = Path.Combine(state, "DCS", "options.lua");
        File.WriteAllBytes(copy, new byte[100]); // coupure de courant pendant l'écriture
        dcs.Version = "2";
        Ok(Bad(() => UpdateWatch.Check(dcs, state)) == null, "mise à jour : copie abîmée sans conséquence");
        dcs.Version = "3";
        Ok(Bad(() => Ok(UpdateWatch.Check(dcs, state) != null, "mise à jour : de nouveau suivie")) == null, "mise à jour : la suivante est vue");
        File.SetAttributes(dcs.OptionsPath, FileAttributes.ReadOnly);
        UpdateWatch.Check(dcs, state);
        Ok((File.GetAttributes(copy) & FileAttributes.ReadOnly) == 0 && Bad(() => UpdateWatch.Check(dcs, state)) == null, "mise à jour : options en lecture seule");
        File.SetAttributes(dcs.OptionsPath, FileAttributes.Normal);

        string zip = Path.Combine(root, "c.zip");
        Directory.CreateDirectory(Path.Combine(saved, "Config", "Input", "é à [x]"));
        File.WriteAllText(Path.Combine(saved, "Config", "Input", "é à [x]", "Clavier {1}.diff.lua"), "touches");
        ConfigBackup.Create(dcs, zip);
        byte[] whole = File.ReadAllBytes(zip);
        var r = new Random(9);
        string before = File.ReadAllText(dcs.OptionsPath);
        foreach (int cut in new[] { 0, 10, whole.Length / 2, whole.Length - 5 })
        {
            File.WriteAllBytes(zip, whole.Take(cut).ToArray());
            string message = null;
            try { ConfigBackup.Restore(dcs, zip); } catch (Exception e) { message = e.Message; }
            Ok(message != null && message.Contains("Loucetios") && File.ReadAllText(dcs.OptionsPath) == before, "sauvegarde tronquée : refus clair, options intactes", message);
        }
        // Une archive abîmée au milieu ne doit pas remplacer une partie des fichiers seulement.
        for (int i = 0; i < 200; i++)
        {
            var b = (byte[])whole.Clone();
            for (int j = 0; j < 4; j++) b[r.Next(b.Length)] ^= (byte)(1 + r.Next(255));
            File.WriteAllBytes(zip, b);
            File.WriteAllText(dcs.OptionsPath, "marque");
            bool failed = false;
            try { ConfigBackup.Restore(dcs, zip); } catch (Exception) { failed = true; }
            if (failed) Ok(File.ReadAllText(dcs.OptionsPath) == "marque", "sauvegarde abîmée : tout ou rien");
        }
        File.WriteAllText(dcs.OptionsPath, before);
        for (int i = 0; i < 300; i++)
        {
            var c = "2026-12-27 21:00:00.000 ERROR   Lua (Main): C:\\Saved Games\\DCS\\Scripts\\Hooks\\a.lua:12\n# C0000005 ACCESS_VIOLATION\n=== Log closed.".ToCharArray();
            for (int j = 0; j < 6; j++) c[r.Next(c.Length)] = (char)r.Next(1, 300);
            string e = Bad(() => DcsLog.Analyse(new string(c).Split('\n')));
            Ok(e == null, "journal abîmé : pas d'erreur", e);
        }
    }

    // ------------------------------------------------------------------------------------------------ Langues

    static void Languages(OptionsSchema schema, string root)
    {
        var o = LuaOptions.FromText(RandomOptions(new Random(10)));
        string folder = Path.Combine(AppContext.BaseDirectory, "langues");
        foreach (string culture in new[] { "fr-FR", "en-US", "tr-TR", "ar-SA", "th-TH", "fa-IR", "hi-IN", "de-DE" })
            foreach (string code in Lang.Codes)
            {
                CultureInfo.CurrentCulture = new CultureInfo(culture);
                string id = code + "/" + culture;
                string e = Bad(() =>
                {
                    string file = Path.Combine(folder, code + ".txt");
                    using (var s = File.Exists(file) ? File.OpenRead(file) : null)
                    {
                        Ok(s != null || code == "fr", "langue présente", code);
                        Lang.Use(code, s);
                    }
                    foreach (var pc in new[] { new PcInfo(), RandomPc(new Random(11)) })
                        foreach (Usage u in new[] { Usage.Screen, Usage.VR })
                            Report.Build(pc, new DcsInstall { ConfigDir = "DCS", FreeGb = 3, ExportScripts = { "a", "b", "c" }, AutoexecOverrides = { "x" } }, u, new[] { new KeyValuePair<Profile, Analysis>(Profile.Performance, Engine.Analyse(pc, o, schema, Profile.Performance, u)) }, Advisor.Check(pc, null), new List<string> { "x" });
                    var values = new object[] { 1, 2, 3, 4, 5 };
                    foreach (string t in Lang.All) if (t.Contains("{0}")) Lang.T(t, values);
                    string text = o.Text;
                    var a = Engine.Analyse(new PcInfo { GpuName = "NVIDIA GeForce GTX 1060 6GB", VramGb = 6, RamGb = 16 }, o, schema, Profile.Performance, Usage.Screen);
                    var changed = LuaOptions.FromText(text);
                    foreach (var x in a.Items) changed.Set(x.Key, x.Proposed);
                    Ok(!changed.Text.Contains("\u200E") && changed.Get("graphics.maxFPS") != null && a.Items.All(x => x.Proposed.All(ch => ch < 128)), "langue : valeurs écrites sans virgule ni chiffre local", id);
                    var store = new PresetStore(Path.Combine(root, "langue-" + id.Replace('/', '-')));
                    store.Save("I İ ı i", o, schema); Ok(store.Find("I İ ı i") != null && store.List()[0].Saved.Year == DateTime.Now.Year, "langue : preset relu", id);
                });
                Ok(e == null, "langue : pas d'erreur", id + " " + e);
            }
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Lang.Use("fr", null);
    }

    public static int Run()
    {
        var schema = OptionsSchema.Parse(SchemaText);
        string root = Path.Combine(Path.GetTempPath(), "loucetios-r-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        foreach (var part in new (string, Action)[] { ("lecture", Lua), ("conseils", () => Advice(schema)), ("écriture", () => Writing(schema, root)), ("presets", () => Presets(schema, root)), ("scripts", () => Exports(root)), ("mesures", () => Measures(schema, root)), ("auto-test", () => Auto(schema)), ("entretien", () => Care(root)), ("langues", () => Languages(schema, root)) })
        {
            int count = _count, failed = _failed;
            string e = null;
            try { part.Item2(); } catch (Exception x) { e = x.ToString(); }
            Ok(e == null, part.Item1 + " : arrêt inattendu", e);
            Console.WriteLine("Robustesse, " + part.Item1 + " : " + (_count - count - (_failed - failed)) + " / " + (_count - count));
        }
        // La sauvegarde d'un fichier en lecture seule l'est aussi : Windows refuse alors de l'effacer.
        foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal);
        Directory.Delete(root, true);
        foreach (var s in Seen) Console.WriteLine("  " + s.Value + " x " + s.Key);
        Console.WriteLine(_count - _failed + " / " + _count + " contrôles de robustesse réussis");
        return _failed == 0 ? 0 : 1;
    }
}
