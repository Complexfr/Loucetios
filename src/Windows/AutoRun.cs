using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Loucetios.Core;

namespace Loucetios.Windows
{
    /// <summary>
    /// Fait tourner l'auto-test : lance DCS, lui donne les essais un par un, le ferme, puis remet les options d'origine.
    /// N'écrit que dans Saved Games\DCS et n'arrête jamais DCS de force.
    /// </summary>
    public sealed class AutoRun
    {
        readonly DcsInstall _dcs;
        readonly string _state, _script;
        readonly byte[][] _missions;
        readonly Applier _applier;
        readonly Action<string> _tell;
        int _number;
        volatile bool _cancel;

        public AutoRun(DcsInstall dcs, string state, string script, byte[][] missions, Applier applier, Action<string> tell)
        {
            _dcs = dcs; _state = state; _script = script; _missions = missions; _applier = applier; _tell = tell;
        }

        string In(params string[] parts) { return Path.Combine(new[] { _dcs.ConfigDir }.Concat(parts).ToArray()); }
        string Hook { get { return In("Scripts", "Hooks", "loucetios_autotest.lua"); } }
        string Mission(int level) { return In("Missions", AutoFiles.Mission + (level == 0 ? "" : "_" + level) + ".miz"); }
        string OrderFile { get { return In("Logs", "loucetios-autotest-ordre.txt"); } }
        string ResultFile { get { return In("Logs", "loucetios-autotest-resultat.tsv"); } }

        /// <summary>Raison pour laquelle l'auto-test ne peut pas tourner, ou null.</summary>
        public static string Blocked(DcsInstall dcs, Usage usage)
        {
            if (usage == Usage.VR) return T("L'auto-test se fait sur écran. Choisissez « Sur écran » sur l'accueil.");
            if (!Directory.Exists(Path.Combine(dcs.InstallDir, "Mods", "terrains", "Caucasus"))) return T("L'auto-test utilise la carte gratuite Caucasus, qui n'est pas installée.");
            if (dcs.IsSteam && !Alive("steam")) return T("Ouvrez Steam, puis recommencez.");
            return null;
        }

        static bool Alive(string name)
        {
            var all = Process.GetProcessesByName(name);
            foreach (var p in all) p.Dispose();
            return all.Length > 0;
        }

        public void Cancel() { _cancel = true; }

        // ------------------------------------------------------------ Options d'origine

        /// <summary>Un auto-test a été coupé avant d'avoir remis les options.</summary>
        public static bool Pending(string state, DcsInstall dcs)
        {
            return File.Exists(state) && File.ReadLines(state).FirstOrDefault() == dcs.ConfigDir;
        }

        /// <summary>État vide ou d'un dossier DCS disparu : plus rien à remettre, et il bloquerait l'auto-test pour toujours.</summary>
        static bool Orphan(string state)
        {
            if (!File.Exists(state)) return false;
            string dir = (File.ReadLines(state).FirstOrDefault() ?? "").Trim('\0', ' ');
            return dir == "" || !File.Exists(new DcsInstall { ConfigDir = dir }.OptionsPath);
        }

        public void Restore()
        {
            if (!Pending(_state, _dcs)) return;
            var values = File.ReadAllLines(_state).Skip(1).Select(l => l.Split('\t')).Where(f => f.Length == 2).ToDictionary(f => f[0], f => f[1]);
            _applier.Overwrite(values);
            foreach (string f in new[] { Hook, OrderFile, ResultFile }.Concat(Enumerable.Range(0, _missions.Length).Select(Mission))) UserFiles.Delete(_dcs, f);
            File.Delete(_state);
        }

        // ------------------------------------------------------------ Déroulement

        /// <summary>À lancer hors du fil de l'interface. Revient quand DCS est fermé et que les options d'origine sont remises.</summary>
        public void Run(AutoTest test, LuaOptions options, int cap)
        {
            if (Orphan(_state)) File.Delete(_state);
            if (File.Exists(_state)) throw new InvalidOperationException(T("Un auto-test précédent n'est pas terminé. Fermez DCS, puis relancez Loucetios."));
            var temporary = new Dictionary<string, string> { { "graphics.sync", "false" }, { "graphics.maxFPS", LuaValue.Number(cap) } };
            var original = test.Base.Concat(temporary).GroupBy(p => p.Key).Select(g => g.Key).Where(k => options.Get(k) != null).ToDictionary(k => k, k => options.Get(k));
            Directory.CreateDirectory(Path.GetDirectoryName(_state));
            File.WriteAllLines(_state, new[] { _dcs.ConfigDir }.Concat(original.Select(o => o.Key + "\t" + o.Value)));
            Native.StayAwake(true);
            try
            {
                _applier.Overwrite(temporary);
                Directory.CreateDirectory(In("Missions"));
                for (int level = 0; level < _missions.Length; level++)
                {
                    UserFiles.Check(_dcs, Mission(level));
                    UserFiles.Replace(Mission(level), _missions[level]);
                }
                UserFiles.WriteText(_dcs, ResultFile, "");
                test.Run();
            }
            finally
            {
                try { Close(); }
                finally { Native.StayAwake(false); }
                Restore();
            }
        }

        /// <summary>Un essai. DCS est relancé s'il s'est fermé, une seule fois par essai.</summary>
        public Shot Measure(int level, Dictionary<string, string> set)
        {
            for (int attempt = 1; ; attempt++)
            {
                try { return Once(level, set); }
                catch (TryAgain e)
                {
                    if (attempt == 2) throw new InvalidOperationException(e.Message);
                    WaitClosed();
                }
            }
        }

        sealed class TryAgain : Exception { public TryAgain(string message) : base(message) { } }

        void Send(bool stop, int level, Dictionary<string, string> set)
        {
            UserFiles.WriteText(_dcs, OrderFile, AutoFiles.Order(++_number, DateTime.Now.AddMinutes(20), stop, level, set));
        }

        Shot Once(int level, Dictionary<string, string> set)
        {
            if (_cancel) throw new OperationCanceledException();
            // DCS qui vient de finir un essai peut encore être en train de se fermer.
            bool running = Alive("DCS") && !Refusing();
            if (!running) WaitClosed();
            if (!running) UserFiles.WriteText(_dcs, ResultFile, "");
            Send(false, level, set);
            if (!running) Launch();
            DateTime start = DateTime.UtcNow, seen = start;
            string shown = null;
            while (true)
            {
                Thread.Sleep(500);
                if (_cancel) throw new OperationCanceledException();
                string step, error, refused;
                var shot = AutoFiles.Read(Results(), _number, out step, out error, out refused);
                if (shot != null) return shot;
                if (refused != null) throw new InvalidOperationException(T("DCS a refusé un réglage de l'auto-test ({0}).", refused));
                if (error != null) throw new TryAgain(Explain(error));
                if (step != shown) { shown = step; _tell(Describe(step)); }
                if (Alive("DCS")) seen = DateTime.UtcNow;
                else if ((DateTime.UtcNow - seen).TotalSeconds > (seen == start ? 120 : 15)) throw new TryAgain(T("DCS s'est fermé pendant l'auto-test."));
                if ((DateTime.UtcNow - start).TotalMinutes > 15) throw new InvalidOperationException(step == null ? T("DCS n'est pas arrivé à son menu. Vérifiez qu'il se connecte seul et n'affiche aucun message, puis recommencez.") : T("L'auto-test ne répond plus."));
            }
        }

        List<string> Results()
        {
            try { return UserFiles.SharedLines(ResultFile).ToList(); }
            catch (IOException) { return new List<string>(); }
        }

        /// <summary>Le script de DCS a annoncé sa fin : ne plus lui envoyer d'essai.</summary>
        bool Refusing()
        {
            var last = Results().Select(l => l.Split('\t')).LastOrDefault(f => f.Length > 2 && f[0] == "E");
            return last != null && last[2] == "fin";
        }

        static string Describe(string step)
        {
            switch (step)
            {
                case null: return T("DCS démarre. Ne touchez pas au PC.");
                case "menu": case "arret": return T("Essai suivant...");
                case "ville": return T("Mesure au-dessus de la ville...");
                case "aerodrome": return T("Mesure sur l'aérodrome...");
                case "bataille": return T("Mesure au milieu des combats...");
                case "flotte": return T("Mesure au milieu des navires...");
                case "patrouilles": return T("Mesure parmi les avions...");
                case "nuages": return T("Mesure dans les nuages...");
                default: return T("Chargement de la scène...");
            }
        }

        static string Explain(string error)
        {
            switch (error)
            {
                case "mission": case "chargement": case "pause": return T("DCS n'a pas pu ouvrir la scène de l'auto-test.");
                case "camera": return T("DCS n'a pas suivi la caméra de l'auto-test.");
                case "images": return T("La mesure est trop courte ou DCS est resté bloqué.");
                default: return T("L'auto-test s'est arrêté dans DCS ({0}).", error);
            }
        }

        void Launch()
        {
            UserFiles.WriteText(_dcs, Hook, _script);
            string exe = Scanner.Exe(_dcs.InstallDir);
            var info = new ProcessStartInfo(exe, "--no-launcher --force_disable_VR -w \"" + Path.GetFileName(_dcs.ConfigDir) + "\"") { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = false };
            if (_dcs.IsSteam) info.EnvironmentVariables["SteamAppId"] = info.EnvironmentVariables["SteamGameId"] = "223750";
            try { using (Process.Start(info)) { } }
            catch (Win32Exception e)
            {
                if (e.NativeErrorCode == 740) throw new InvalidOperationException(T("DCS est réglé pour démarrer en administrateur. Retirez ce réglage dans les propriétés de DCS.exe, puis recommencez."));
                throw;
            }
        }

        void Close()
        {
            if (!Alive("DCS")) return;
            _tell(T("Fermeture de DCS..."));
            Send(true, 0, new Dictionary<string, string>());
            WaitClosed();
        }

        /// <summary>DCS n'est jamais arrêté de force : s'il reste ouvert, demander au joueur de le fermer.</summary>
        void WaitClosed()
        {
            DateTime start = DateTime.UtcNow;
            bool asked = false;
            for (int absent = 0; absent < 3; absent = Scanner.DcsIsRunning() ? 0 : absent + 1)
            {
                Thread.Sleep(1000);
                if (asked || (DateTime.UtcNow - start).TotalSeconds < 120) continue;
                asked = true;
                _tell(T("DCS ne s'est pas fermé seul. Fermez-le : vos options seront alors remises en place."));
            }
        }
    }
}
