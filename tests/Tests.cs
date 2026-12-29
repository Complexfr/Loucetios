// Tests sans dépendance : dotnet run --project tests -- <options.lua> <optionsDb.lua>
// Sans argument : seulement les tests de robustesse, qui n'ont besoin d'aucun fichier de DCS.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Loucetios.Core;

static class Tests
{
    static int _failed, _count;
    static void Ok(bool condition, string name) { _count++; if (!condition) { _failed++; Console.WriteLine("ÉCHEC  " + name); } }
    static bool Throws(Action a) { try { a(); return false; } catch (Exception) { return true; } }

    static string HashTree(string dir)
    {
        using var sha = SHA256.Create();
        var all = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal)
            .Select(f => f + Convert.ToHexString(sha.ComputeHash(File.ReadAllBytes(f))) + File.GetLastWriteTimeUtc(f).Ticks);
        return string.Join("\n", all);
    }

    static PcInfo Pc(string cpu, int cores, string gpu, double vram, double ram, int w = 1920, int h = 1080, int hz = 60)
    {
        return new PcInfo { CpuName = cpu, Cores = cores, GpuName = gpu, VramGb = vram, RamGb = ram, ScreenWidth = w, ScreenHeight = h, RefreshHz = hz, MaxRefreshHz = hz };
    }

    static int Main(string[] args)
    {
        if (args.Length == 0) return Robustesse.Run();
        string text = Encoding.Latin1.GetString(File.ReadAllBytes(args[0]));
        var schema = OptionsSchema.Load(args[1]);

        // Lecture et écriture sans perte
        var o = LuaOptions.FromText(text);
        Ok(o.ToBytes().SequenceEqual(File.ReadAllBytes(args[0])), "aller-retour à l'octet près");
        Ok(o.Get("graphics.visibRange") == "\"Ultra\"", "lecture d'une chaîne");
        Ok(o.Get("views.cockpit.mirrors") == "false", "lecture imbriquée");
        o.Set("graphics.visibRange", "\"Low\"");
        Ok(o.Text == text.Replace("[\"visibRange\"] = \"Ultra\"", "[\"visibRange\"] = \"Low\""), "une seule valeur modifiée");
        Ok(Throws(() => o.Set("graphics.inconnue", "1")), "clé absente refusée");
        Ok(Throws(() => o.Set("graphics.water", "os.exit()")), "code Lua refusé");
        Ok(Throws(() => o.Set("graphics.water", "\"a\\\"b\"")), "chaîne avec échappement refusée");
        Ok(Throws(() => LuaOptions.FromText("options = { [\"a\"] = 1")), "fichier tronqué refusé");
        Ok(LuaOptions.FromText("options = { -- x\n a = \"}\", b = { 1, 2 }, }").Get("b.2") == "2", "commentaires et listes");
        Ok(LuaOptions.FromText("\u00EF\u00BB\u00BFoptions = { a = 1 }").Get("a") == "1", "BOM accepté");

        // Schéma officiel
        Ok(schema.Accepts("graphics.visibRange", "\"Extreme\"") && !schema.Accepts("graphics.visibRange", "\"Mega\""), "schéma liste");
        Ok(schema.Accepts("graphics.Scaling", "0.67") && !schema.Accepts("graphics.Scaling", "0.4"), "schéma curseur");
        Ok(schema.Accepts("graphics.Upscaling", "\"DLSS\"") && schema.Accepts("graphics.AA", "\"TAA\""), "schéma fonctions");
        Ok(schema.Accepts("views.cockpit.mirrors", "false") && schema.Accepts("VR.bloom", "true"), "schéma cases");

        // Configurations variées
        var pcs = new List<PcInfo>
        {
            Pc("AMD Ryzen 7 5800X 8-Core Processor", 8, "AMD Radeon RX 7700 XT", 12, 64, 3440, 1440, 144),
            Pc("AMD Ryzen 7 9800X3D 8-Core Processor", 8, "NVIDIA GeForce RTX 4090", 24, 64, 3840, 2160, 120),
            Pc("Intel(R) Core(TM) i5-7400 CPU @ 3.00GHz", 4, "NVIDIA GeForce GTX 1060 6GB", 6, 16),
            Pc("13th Gen Intel(R) Core(TM) i7-13700H", 14, "NVIDIA GeForce RTX 4060 Laptop GPU", 8, 16, 1920, 1080, 144),
            Pc("Intel(R) Core(TM) Ultra 7 265K", 20, "Intel(R) Arc(TM) B580 Graphics", 12, 32, 2560, 1440, 165),
            Pc("CPU inconnu", 6, "Carte inconnue", 8, 32), Pc("", 0, "", 0, 0, 0, 0, 0)
        };
        foreach (var pc in pcs.Take(2))
        {
            var src = LuaOptions.FromText(text);
            src.Set("graphics.textures", "2"); src.Set("graphics.terrainTextures", "\"max\"");
            var a = Engine.Analyse(pc, src, schema, Profile.Performance, default(Usage));
            bool lower = a.Items.Any(r => r.Key == "graphics.textures" && r.Proposed == "1") && a.Items.Any(r => r.Key == "graphics.terrainTextures" && r.Proposed == "\"min\"");
            Ok(lower == (pc.VramGb == 12), pc.GpuName + " : Performances allège les textures jusqu'à 12 Go");
        }
        foreach (var pc in pcs)
            foreach (Usage u in Enum.GetValues(typeof(Usage)))
                foreach (Profile p in Enum.GetValues(typeof(Profile)))
                {
                    var src = LuaOptions.FromText(text);
                    if (Array.IndexOf(args, "--upscaling-off") >= 0) src.Set("graphics.Upscaling", "\"OFF\"");
                    var a = Engine.Analyse(pc, src, schema, p, u);
                    string id = pc.GpuName + "/" + u + "/" + p;
                    Ok(a.Items.All(r => schema.Accepts(r.Key, r.Proposed)), id + " : valeurs admises par DCS");
                    Ok(a.Items.Select(r => r.Key).Distinct().Count() == a.Items.Count, id + " : pas de doublon");
                    Ok(a.Items.All(r => r.Label != r.Key && r.Reason.Length > 0), id + " : libellés présents");
                    foreach (var r in a.Items) src.Set(r.Key, r.Proposed);
                    var again = Engine.Analyse(pc, src, schema, p, u);
                    Ok(again.Items.Count == 0, id + " : stable après application (" + string.Join(",", again.Items.Select(r => r.Key + "=" + r.Proposed)) + ")");
                    string up = LuaValue.ToText(src.Get("graphics.Upscaling")), aa = LuaValue.ToText(src.Get("graphics.AA"));
                    Ok(up == "OFF" || aa == (up == "DLSS" ? "DLAA" : "TAA"), id + " : anti-aliasing cohérent");
                    Ok(up != "DLSS" || Hardware.SupportsDlss(pc.GpuName), id + " : DLSS réservé aux RTX");
                }

        bool est;
        Ok(Hardware.GpuScore(Pc("", 8, "NVIDIA GeForce RTX 3060 Ti", 8, 0), out est) == 132, "RTX 3060 Ti distincte de RTX 3060");
        Ok(Hardware.GpuScore(Pc("", 8, "NVIDIA GeForce RTX 4070 Ti SUPER", 16, 0), out est) == 235, "RTX 4070 Ti SUPER");
        Ok(Hardware.CpuClass(Pc("Intel(R) Core(TM) i7-1165G7", 4, "", 0, 0), out est) == 0, "i7-1165G7");
        Ok(Hardware.CpuClass(Pc("AMD Ryzen 7 5800X3D", 8, "", 0, 0), out est) == 2, "5800X3D");
        Ok(Hardware.CpuClass(Pc("Intel(R) Core(TM) i9-9900K CPU", 8, "", 0, 0), out est) == 0, "9900K");

        // Application, intégrité, annulation
        string root = Path.Combine(Path.GetTempPath(), "loucetios-" + Guid.NewGuid().ToString("N"));
        string game = Path.Combine(root, "DCS World"), saved = Path.Combine(root, "Saved Games", "DCS");
        foreach (string d in new[] { game + "/bin", game + "/Config", saved + "/Config", saved + "/fxo/sub", saved + "/metashaders2", saved + "/Mods" }) Directory.CreateDirectory(d);
        File.WriteAllText(game + "/bin/DCS.exe", "exe");
        File.WriteAllText(game + "/Config/graphics.lua", "g");
        File.WriteAllText(saved + "/Mods/m.lua", "mod");
        File.WriteAllText(saved + "/fxo/sub/a.fxo", "x");
        File.WriteAllText(saved + "/metashaders2/b", "x");
        File.Copy(args[0], saved + "/Config/options.lua");
        File.SetAttributes(saved + "/Config/options.lua", FileAttributes.Normal);
        byte[] original = File.ReadAllBytes(saved + "/Config/options.lua");
        string gameBefore = HashTree(game), modsBefore = HashTree(saved + "/Mods");

        var dcs = new DcsInstall { InstallDir = game, ConfigDir = saved };
        var ap = new Applier(dcs, Path.Combine(root, "backup"));
        var analysis = Engine.Analyse(pcs[0], LuaOptions.Load(dcs.OptionsPath), schema, Profile.Performance, Usage.Screen);
        Ok(analysis.Items.Count > 5, "des réglages sont proposés");
        ap.Apply(analysis.Items);
        var after = LuaOptions.Load(dcs.OptionsPath);
        Ok(analysis.Items.All(r => after.Get(r.Key) == r.Proposed), "réglages écrits");
        Ok(File.ReadAllBytes(ap.LastBackup() + "/options.lua").SequenceEqual(original), "sauvegarde identique à l'original");
        int skipped;
        ap.Undo(out skipped);
        Ok(File.ReadAllBytes(dcs.OptionsPath).SequenceEqual(original) && skipped == 0, "annulation à l'octet près");
        Ok(ap.LastBackup() == null, "une annulation ne se rejoue pas");

        ap.Apply(analysis.Items);
        after = LuaOptions.Load(dcs.OptionsPath);
        after.Set("graphics.visibRange", "\"Extreme\"");
        File.WriteAllBytes(dcs.OptionsPath, after.ToBytes());
        ap.Undo(out skipped);
        Ok(skipped == 1 && LuaOptions.Load(dcs.OptionsPath).Get("graphics.visibRange") == "\"Extreme\"", "choix ultérieur du joueur conservé");
        Ok(Throws(() => ap.Apply(analysis.Items)), "analyse périmée refusée");

        Ok(ap.ClearShaderCache() == 2 && Directory.Exists(saved + "/fxo"), "cache vidé");
        // Réglages hors menu
        string autoPath = dcs.AutoexecPath;
        const string own = "-- à moi\r\noptions.graphics.ScreenshotQuality = 75";
        foreach (string start in new[] { null, own })
        {
            if (start != null) File.WriteAllText(autoPath, start);
            byte[] opt = File.ReadAllBytes(dcs.OptionsPath);
            var full = Engine.Analyse(pcs[0], LuaOptions.Load(dcs.OptionsPath), schema, Profile.Performance, Usage.Screen, Autoexec.Load(autoPath));
            Ok(full.Items.Count(r => r.Key.StartsWith("autoexec.")) == 2 && full.Items.Where(r => r.Key.StartsWith("autoexec.")).All(r => !r.Selected), "réglages hors menu proposés, non cochés");
            ap.Apply(full.Items);
            Ok(Autoexec.Load(autoPath).Get("autoexec.objects") == "true" && (start == null || File.ReadAllText(autoPath).StartsWith(own)), "bloc autoexec écrit");
            if (start != null) File.Copy(autoPath, Path.Combine(Path.GetTempPath(), "loucetios-autoexec.cfg"), true);
            Ok(!Engine.Analyse(pcs[0], LuaOptions.Load(dcs.OptionsPath), schema, Profile.Performance, Usage.Screen, Autoexec.Load(autoPath)).Items.Any(), "stable après autoexec");
            ap.Undo(out skipped);
            Ok(skipped == 0 && File.ReadAllBytes(dcs.OptionsPath).SequenceEqual(opt) && (start == null ? !File.Exists(autoPath) : File.ReadAllText(autoPath) == own), "annulation autoexec à l'octet près");
        }
        Ok(Autoexec.FromText("disable_write_track = false").Get("autoexec.disable_write_track") == null, "ligne du joueur respectée");
        Ok(Autoexec.FromText("-- disable_write_track = false").Get("autoexec.disable_write_track") == "false", "commentaire ignoré");

        // Presets
        var store = new PresetStore(root + "/presets");
        var cur = LuaOptions.Load(dcs.OptionsPath);
        for (int i = 0; i < 150; i++) store.Save("Preset " + i, cur, schema);
        Ok(store.List().Count == 150, "150 presets");
        var perfPreset = store.Save("Perf : été/hiver ✈", cur, schema, analysis.Items);
        Ok(store.Find("perf : ÉTÉ/hiver ✈") != null, "nom avec caractères spéciaux");
        var diff = PresetStore.Compare(perfPreset, cur, schema);
        Ok(diff.Count == analysis.Items.Count(r => r.Proposed != cur.Get(r.Key) && !r.Key.StartsWith("plugins.")), "différences du preset");
        ap.Apply(diff);
        Ok(PresetStore.Compare(store.Find("Perf : été/hiver ✈"), LuaOptions.Load(dcs.OptionsPath), schema).Count == 0, "preset appliqué");
        ap.Apply(PresetStore.Compare(store.Find("Preset 0"), LuaOptions.Load(dcs.OptionsPath), schema));
        Ok(LuaOptions.Load(dcs.OptionsPath).Text == cur.Text, "retour par un autre preset");
        store.Save("Preset 0", cur, schema);
        Ok(store.List().Count == 151, "même nom remplacé");
        store.Rename(store.Find("Preset 1"), "Vol de nuit");
        Ok(store.Find("Preset 1") == null && store.Find("Vol de nuit") != null, "renommé");
        Ok(Throws(() => store.Rename(store.Find("Vol de nuit"), "Preset 2")), "nom déjà pris refusé");
        Ok(Throws(() => store.Save("  ", cur, schema)), "nom vide refusé");
        store.Export(store.Find("Vol de nuit"), root + "/partage.loucetios");
        var imported = store.Import(root + "/partage.loucetios");
        Ok(imported.Name == "Vol de nuit (2)" && !imported.Values.ContainsKey("graphics.width") && imported.Values.ContainsKey("graphics.water"), "import sans écran ni écrasement");
        File.WriteAllText(root + "/piege.loucetios", "LOUCETIOS-PRESET 1\nnom\tPiège\ndate\t2026-01-01T00:00:00\ngraphics.water\tos.execute('x')\ngraphics.clouds\t99\nplayer.name\t\"x\"\ngraphics.shadows\t1\n");
        var trap = PresetStore.Compare(store.Import(root + "/piege.loucetios"), cur, schema);
        Ok(trap.Count == 1 && trap[0].Key == "graphics.shadows", "valeurs invalides d'un import ignorées");
        File.WriteAllText(root + "/faux.loucetios", "n'importe quoi");
        Ok(Throws(() => store.Import(root + "/faux.loucetios")), "faux preset refusé");
        store.Delete(store.Find("Vol de nuit"));
        Ok(store.Find("Vol de nuit") == null && File.Exists(root + "/partage.loucetios"), "supprimé");

        // Partage par code
        string code = PresetStore.ToCode(store.Find("Preset 5"));
        var shared = store.ImportCode(" " + code.Insert(40, "\r\n"));
        Ok(shared.Name == "Preset 5 (2)" && !shared.Values.ContainsKey("graphics.width") && shared.Values["graphics.water"] == cur.Get("graphics.water"), "code de partage");
        Ok(code.Length < 3000, "code de " + code.Length + " caractères");
        foreach (string bad in new[] { "", "abc", "LCT1-", "LCT1-!!!", code.Substring(0, code.Length / 2) }) Ok(Throws(() => store.ImportCode(bad)), "code invalide refusé : " + bad.Length);

        // Objectif et situations
        foreach (int target in new[] { 60, 90, 120 })
            Ok(Engine.Analyse(pcs[0], cur, schema, Profile.Performance, Usage.Screen, null, target).TargetFps == target, "objectif " + target);
        foreach (string n in Situations.Names)
            Ok(Situations.Analyse(n, pcs[0], cur, schema).Items.All(r => schema.Accepts(r.Key, r.Proposed)), "situation " + n);

        // Scripts de mesure
        string lua = Path.Combine(AppContext.BaseDirectory, "lua"), exportPath = saved + "/Scripts/Export.lua";
        var probes = new Probes(dcs, File.ReadAllText(lua + "/loucetios_mesure.lua"), File.ReadAllText(lua + "/loucetios_export.lua"));
        Ok(Throws(() => probes.SetScripts(true)), "sans Export.lua, rien à mesurer");
        Directory.CreateDirectory(saved + "/Scripts");
        string bomExport = "\u00EF\u00BB\u00BFdofile(lfs.writedir()..'Scripts/wwt/wwtExport.lua')\r\n-- dofile('Scripts/vieux.lua')\r\ndofile(lfs.writedir() .. [[Scripts\\MOZA\\MOZA.lua]])\r\nlocal x='\u00E9'";
        foreach (string exportText in new[] { bomExport, bomExport.Substring(3).Replace("\r\n", "\n") })
        {
            byte[] exportBytes = Encoding.Latin1.GetBytes(exportText);
            File.WriteAllBytes(exportPath, exportBytes);
            Ok(string.Join(",", probes.List().Select(x => x.Key)) == "wwt/wwtexport.lua,moza/moza.lua", "scripts listés");
            probes.SetScripts(true); probes.SetScripts(true);
            Ok(probes.ScriptsOn && Encoding.Latin1.GetString(File.ReadAllBytes(exportPath)).Split("bloc automatique").Length == 2, "un seul bloc");
            probes.SetEnabled("moza/moza.lua", false);
            Ok(probes.ScriptsOn && probes.List().Single(x => !x.Enabled).Name == "moza", "script en pause");
            probes.SetScripts(false);
            Ok(!probes.ScriptsOn && !probes.List()[1].Enabled, "pause gardée sans la mesure");
            probes.SetEnabled("moza/moza.lua", true);
            Ok(File.ReadAllBytes(exportPath).SequenceEqual(exportBytes) && !Directory.Exists(saved + "/Scripts/Loucetios"), "Export.lua rendu à l'octet près");
        }
        Ok(Throws(() => probes.SetEnabled("a\"] = os.exit()", false)), "nom de script piégé refusé");
        probes.SetFps(true);
        Ok(probes.FpsOn, "mesure des FPS installée");
        probes.SetFps(false);
        Ok(!probes.FpsOn, "mesure des FPS retirée");

        // Vols
        Directory.CreateDirectory(saved + "/Logs");
        long t0 = DateTimeOffset.Now.AddMinutes(-10).ToUnixTimeSeconds();
        var rows = new List<string> { "LOUCETIOS-FPS 1", "mission\tTest", "multi\ttrue" };
        for (int i = 0; i < 120; i++) rows.Add("F\t" + (t0 + i) + "\t" + string.Join(",", Enumerable.Repeat(20, 45)) + ",100");
        rows.Add("F\t" + (t0 + 121) + "\t5000"); rows.Add("F\tabîmé");
        File.WriteAllLines(saved + "/Logs/loucetios-fps-1.tsv", rows);
        File.WriteAllLines(saved + "/Logs/loucetios-scripts-1.tsv", Enumerable.Range(0, 24).Select(i => "S\t" + (t0 + i * 5) + "\t5000\texemple/exemple_export.lua\t500\t5\t48"));
        Directory.CreateDirectory(root + "/suivi");
        File.WriteAllLines(root + "/suivi/suivi-1.tsv", Enumerable.Range(0, 60).Select(i => new Sample { Time = DateTimeOffset.FromUnixTimeSeconds(t0 + i * 2).LocalDateTime, Gpu = 60, VramMb = 8000, FreeRamMb = 30000 }.ToLine()));
        var flight = Flights.Load(dcs, root + "/suivi", 12, 180).Single();
        Ok(flight.Frames == 120 * 46 && Math.Abs(flight.Fps - 46) < 0.01 && flight.Multiplayer, "images par seconde : " + flight.Fps);
        Ok(Math.Abs(flight.StuttersPerMinute - 60) < 0.01 && Math.Abs(flight.Low1 - 10) < 0.01, "saccades et 1 % bas");
        Ok(flight.Scripts.Single().Name == "exemple_export" && Math.Abs(flight.Scripts[0].MsPerSecond - 100) < 0.01 && flight.Scripts[0].MaxMs == 48, "coût d'un script");
        Ok(flight.Limit == Limit.Cpu, "processeur limitant");
        foreach (var d in new[] { (97.0, 8000.0, 30000.0, 180.0, Limit.Gpu), (97, 12200, 30000, 180, Limit.Vram), (60, 8000, 900, 180, Limit.Ram), (60, 8000, 30000, 46, Limit.Cap), (89, 8000, 30000, 180, Limit.Unknown) })
        {
            foreach (var x in flight.Samples) { x.Gpu = d.Item1; x.VramMb = d.Item2; x.FreeRamMb = d.Item3; }
            flight.Limit = Limit.Unknown;
            Flights.Diagnose(flight, 12, d.Item4);
            Ok(flight.Limit == d.Item5, "diagnostic " + d.Item5);
        }

        // Recherche guidée
        var trial = Trials.Start(flight, analysis.Items.Take(2));
        trial.Begin(trial.Next, DateTime.Now); trial.Save(root + "/essais.tsv");
        trial = Trials.Load(root + "/essais.tsv");
        Ok(trial.Current.Key == analysis.Items[0].Key && Math.Abs(trial.Best - 46) < 0.01, "essai relu");
        Ok(!trial.Judge(new Flight { Fps = 47 }) && trial.Best < 46.1, "gain de 2 % ignoré");
        trial.Begin(trial.Next, DateTime.Now);
        Ok(trial.Judge(new Flight { Fps = 50 }) && trial.Best == 50 && trial.Next == null, "gain de 9 % gardé");

        var off = LuaOptions.FromText(cur.Text); off.Set("graphics.Upscaling", "\"OFF\""); off.Set("graphics.AA", "\"MSAA\"");
        var pair = Trials.Start(flight, Trials.Pair(Engine.Analyse(pcs[0], off, schema, Profile.Performance, Usage.Screen).Items)).Steps.Single(x => x.Key.StartsWith("graphics.Upscaling"));
        Ok(pair.Changes(true).Count == 2 && pair.Fits(off) && !pair.Fits(cur) && pair.Changes(false)[1].Proposed == "\"MSAA\"", "réglages liés essayés ensemble");

        // Journal, mods, nettoyage, sauvegarde, mise à jour
        var logFindings = DcsLog.Analyse(new[] { "2026-12-27 21:00:00.000 ERROR   Lua::Config (Main): load error C:\\Users\\x\\Saved Games\\DCS\\Scripts\\Hooks\\bhHook.lua:12", "# C0000005 ACCESS_VIOLATION at 00007ff", "DXGI_ERROR_DEVICE_REMOVED" });
        Ok(logFindings.Count == 4 && logFindings.Any(x => x.Title.Contains("bhHook.lua : 1")) && logFindings.Any(x => x.Title.Contains("C0000005")), "journal analysé");
        File.WriteAllText(game + "/bin/dxgi.dll", "x");
        Directory.CreateDirectory(saved + "/Mods/aircraft/SYN");
        Ok(Mods.Check(dcs).Count == 2, "mods");
        Directory.Delete(saved + "/Mods/aircraft", true); File.Delete(game + "/bin/dxgi.dll");
        File.WriteAllText(saved + "/Logs/vieux.zip", "x"); File.SetLastWriteTime(saved + "/Logs/vieux.zip", DateTime.Now.AddDays(-20)); File.WriteAllText(saved + "/Logs/neuf.zip", "x");
        Ok(Cleaner.Find(dcs, DateTime.Now)[0].Files.Single().Name == "vieux.zip", "anciens journaux");
        Directory.CreateDirectory(saved + "/Config/Input/F-16/joystick");
        File.WriteAllText(saved + "/Config/Input/F-16/joystick/a.diff.lua", "avant"); File.WriteAllText(saved + "/Config/network.vault", "secret");
        ConfigBackup.Create(dcs, root + "/z/c.zip");
        using (var z = System.IO.Compression.ZipFile.OpenRead(root + "/z/c.zip")) Ok(z.Entries.All(e => !e.FullName.Contains("vault")) && z.Entries.Count == 4, "sauvegarde sans identifiants (" + z.Entries.Count + ")");
        File.WriteAllText(saved + "/Config/Input/F-16/joystick/a.diff.lua", "après");
        ConfigBackup.Restore(dcs, root + "/z/c.zip");
        Ok(File.ReadAllText(saved + "/Config/Input/F-16/joystick/a.diff.lua") == "avant", "commandes restaurées");
        foreach (string evilName in new[] { "../x.lua", "Config/Input/../../x", "Config/network.vault", "Config/Input\\..\\x" })
        {
            using (var z = new System.IO.Compression.ZipArchive(File.Create(root + "/p.zip"), System.IO.Compression.ZipArchiveMode.Create)) z.CreateEntry(evilName).Open().Dispose();
            Ok(Throws(() => ConfigBackup.Restore(dcs, root + "/p.zip")), "archive piégée refusée : " + evilName);
        }
        dcs.Version = "2.9.1"; Ok(UpdateWatch.Check(dcs, root + "/etat") == null, "première version vue");
        var moved = LuaOptions.Load(dcs.OptionsPath); byte[] keep = moved.ToBytes(); moved.Set("graphics.water", moved.Get("graphics.water") == "0" ? "1" : "0"); File.WriteAllBytes(dcs.OptionsPath, moved.ToBytes());
        dcs.Version = "2.9.2"; Ok(UpdateWatch.Check(dcs, root + "/etat").Detail.Contains("Eau") && UpdateWatch.Check(dcs, root + "/etat") == null, "mise à jour signalée une fois");
        File.WriteAllBytes(dcs.OptionsPath, keep);
        Ok(Advisor.FrameGeneration("AMD Radeon RX 7700 XT") != null && Advisor.FrameGeneration("NVIDIA GeForce RTX 3080") == null && Advisor.FrameGeneration("NVIDIA GeForce RTX 5070") != null, "génération d'images");

        // Auto-test : la recherche face à un DCS simulé
        var heavy = LuaOptions.FromText(text);
        foreach (var p in new[] { new[] { "graphics.visibRange", "\"Ultra\"" }, new[] { "graphics.shadows", "4" }, new[] { "graphics.clouds", "3" }, new[] { "graphics.SSAO", "2" }, new[] { "graphics.water", "2" }, new[] { "graphics.Upscaling", "\"FSR\"" }, new[] { "graphics.Scaling", "0.9" } }) heavy.Set(p[0], p[1]);
        AutoTest Simulate(LuaOptions start, Profile profile, int target, double scale, double wobble, bool full = false, bool weak = false)
        {
            var random = new Random(4);
            int calls = 0;
            var t = new AutoTest(start, schema, "AMD Radeon RX 7700 XT", profile, target, full, (level, set) =>
            {
                calls++;
                string V(string k) => set.TryGetValue("graphics." + k, out var v) ? v : start.Get("graphics." + k);
                double N(string k) { LuaValue.TryNumber(V(k), out var d); return d; }
                if (weak && level == 3) throw new InvalidOperationException("fermé");
                double ms = 8 + 2 * level + 0.8 * Array.IndexOf(new[] { "\"Low\"", "\"Medium\"", "\"High\"", "\"Ultra\"", "\"Extreme\"" }, V("visibRange")) + 0.5 * N("shadows") + 0.4 * N("clouds") + 0.02 * N("water") + 6 * N("Scaling");
                ms = Math.Max(1000.0 / AutoTest.Cap(target), ms * scale * (1 + wobble * (random.NextDouble() - 0.5)));
                return new Shot { Ms = calls == 1 ? ms * 3 : ms, Low1 = 700 / ms };
            }, (a, b) => { if (a > b) Ok(false, "avancement au-delà du total"); });
            t.Run();
            Ok(calls <= (full ? 36 : 30), "nombre d'essais raisonnable : " + calls);
            return t;
        }
        bool Kept(AutoTest t, string key) => t.Tweaks.Any(x => x.Kept && x.Set.ContainsKey("graphics." + key));
        foreach (double wobble in new[] { 0, 0.01 })
        {
            var fast = Simulate(heavy, Profile.Performance, 120, 1, wobble);
            Ok(Kept(fast, "visibRange") && Kept(fast, "shadows") && Kept(fast, "clouds") && Kept(fast, "Scaling") && fast.After.Fps > fast.Before.Fps * 1.15, "auto-test : gains gardés");
            Ok(!Kept(fast, "SSAO") && !Kept(fast, "water"), "auto-test : réglage sans effet laissé tel quel");
            Ok(fast.Tweaks.All(x => !x.Up), "auto-test : Performances ne relève rien");
            var even = Simulate(heavy, Profile.Balanced, 57, 1, wobble);
            Ok(Math.Abs(even.Before.Ms - 19.04) < 0.3 && even.After.Fps >= 57 * 0.99 && even.Tweaks.Count(x => x.Kept) <= fast.Tweaks.Count(x => x.Kept), "auto-test : Équilibré atteint l'objectif");
            var easy = Simulate(heavy, Profile.Balanced, 54, 1, wobble);
            Ok(easy.After.Fps >= 54 && easy.Tweaks.Count(x => x.Kept) < fast.Tweaks.Count(x => x.Kept), "auto-test : Équilibré s'arrête à l'objectif");
            var low = LuaOptions.FromText(heavy.Text);
            low.Set("graphics.visibRange", "\"Low\""); low.Set("graphics.shadows", "1"); low.Set("graphics.clouds", "0");
            var calm = Simulate(low, Profile.Quality, 60, 0.8, wobble);
            Ok(calm.Spare && calm.Tweaks.All(x => !x.Kept && !x.Measured), "auto-test : la scène calme ne relève rien");
            var rich = Simulate(low, Profile.Quality, 60, 0.7, wobble, true);
            Ok(rich.Tweaks.Any(x => x.Kept) && rich.Tweaks.All(x => x.Up || !x.Kept) && rich.Loads.All(l => l.After.Fps >= 60), "batterie : Qualité relève sous l'objectif, à toutes les charges");
            Ok(!Kept(rich, "SSAO") && !Kept(rich, "SSLR"), "batterie : un coût invisible n'est pas relevé");
            Ok(Simulate(low, Profile.Quality, 60, 0.9, wobble, true).Tweaks.All(x => !x.Up || !x.Kept), "batterie : rien n'est relevé si 811 unités passent sous l'objectif");
            Ok(Simulate(low, Profile.Quality, 60, 0.7, wobble, true, true).Tweaks.All(x => !x.Kept), "batterie : rien n'est relevé si le niveau extrême échoue");
        }
        foreach (bool weak in new[] { false, true })
        {
            var full = Simulate(heavy, Profile.Performance, 120, 1, 0.01, true, weak);
            Ok(full.Loads.Take(3).All(l => !l.Failed && l.After.Fps > l.Before.Fps * 1.1) && full.Before == full.Loads[2].Before && full.After == full.Loads[2].After, "batterie : avant et après à chaque charge");
            Ok(full.Loads[0].Before.Fps > full.Loads[1].Before.Fps && full.Loads[1].Before.Fps > full.Loads[2].Before.Fps, "batterie : charge croissante");
            Ok(full.Loads[3].Failed == weak && (full.Loads[3].After == null) == weak, "batterie : un échec au niveau extrême n'arrête pas le reste");
        }
        Ok(Simulate(heavy, Profile.Performance, 60, 0.3, 0).AtCap, "auto-test : limite atteinte signalée");
        var flat = Simulate(LuaOptions.FromText(heavy.Text), Profile.Performance, 120, 1, 0.01).Result(heavy);
        Ok(flat.All(r => schema.Accepts(r.Key, r.Proposed)) && flat.Count > 0, "auto-test : valeurs admises par DCS");
        var twice = new AutoTest(heavy, schema, "x", Profile.Performance, 60, true, (l, s) => new Shot { Ms = 20, Low1 = 40 }, (a, b) => { });
        twice.Run();
        Ok(twice.Result(heavy).Count == 0 && twice.After == twice.Before && twice.Flat && twice.Loads.All(l => l.Before != null && l.After == null), "auto-test : aucun gain, aucun changement");

        // Auto-test : échange avec le vrai script, joué par tests/autotest.lua
        string orderText = AutoFiles.Order(7, DateTime.Now.AddMinutes(5), false, 2, new Dictionary<string, string> { { "graphics.shadows", "2" } });
        Ok(orderText.EndsWith("graphics.shadows\t2\nFIN\n") && orderText.StartsWith("LOUCETIOS-ORDRE 1\n") && orderText.Contains("\n7\nessai 2\n"), "ordre écrit");
        string fr = string.Join(",", Enumerable.Repeat("10.00", 99)) + ",50.00";
        var lines = new[] { "E\t1\tville", "S\t1\tville\t1\t2\t" + fr, "S\t1\taerodrome\t1\t2\t" + fr, "S\t1\tnuages\t1\t2\t" + fr };
        Ok(AutoFiles.Read(lines, 1, out var step, out var error, out var refused) == null && step == "ville" && error == null, "essai en cours");
        var shot = AutoFiles.Read(lines.Append("F\t1"), 1, out step, out error, out refused);
        Ok(shot != null && Math.Abs(shot.Ms - 10.4) < 1e-6 && Math.Abs(shot.Low1 - 20) < 1e-6, "essai lu");
        Ok(AutoFiles.Read(new[] { "R\t2\tgraphics.x" }, 2, out step, out error, out refused) == null && refused == "graphics.x", "refus lu");
        byte[] untouched = File.ReadAllBytes(dcs.OptionsPath);
        var current = LuaOptions.Load(dcs.OptionsPath);
        ap.Overwrite(new Dictionary<string, string> { { "graphics.shadows", "0" }, { "graphics.inconnue", "1" } });
        Ok(LuaOptions.Load(dcs.OptionsPath).Get("graphics.shadows") == "0", "valeur temporaire écrite");
        ap.Overwrite(new Dictionary<string, string> { { "graphics.shadows", current.Get("graphics.shadows") } });
        Ok(File.ReadAllBytes(dcs.OptionsPath).SequenceEqual(untouched), "options d'origine remises à l'octet près");

        File.WriteAllText(game + "/victime", "v");
        gameBefore = gameBefore == "" ? "" : HashTree(game);
        Directory.Delete(saved + "/fxo", true);
        Directory.CreateSymbolicLink(saved + "/fxo", game);
        Ok(Throws(() => ap.ClearShaderCache()), "cache redirigé vers le jeu refusé");
        var evil = new Applier(new DcsInstall { InstallDir = game, ConfigDir = game }, Path.Combine(root, "b2"));
        File.Copy(args[0], game + "/Config/options.lua");
        gameBefore = HashTree(game);
        Ok(Throws(() => evil.Apply(Engine.Analyse(pcs[0], LuaOptions.Load(game + "/Config/options.lua"), schema, Profile.Performance, Usage.Screen).Items)), "écriture dans l'installation refusée");
        Ok(HashTree(game) == gameBefore, "installation de DCS intacte");
        Ok(HashTree(saved + "/Mods") == modsBefore, "autres fichiers intacts");
        File.Delete(saved + "/fxo");
        Directory.Delete(root, true);

        if (Array.IndexOf(args, "--montrer") >= 0)
            foreach (var pc in pcs.Take(4))
                Console.WriteLine(Report.Build(pc, null, Usage.Screen, Enum.GetValues(typeof(Profile)).Cast<Profile>().Select(p => new KeyValuePair<Profile, Analysis>(p, Engine.Analyse(pc, LuaOptions.FromText(text), schema, p, Usage.Screen))), Advisor.Check(pc, null), new List<string>()));
        Console.WriteLine(_count - _failed + " / " + _count + " contrôles réussis");
        return _failed == 0 ? 0 : 1;
    }
}
