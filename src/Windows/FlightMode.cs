using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using Loucetios.Core;

namespace Loucetios.Windows
{
    /// <summary>
    /// Prépare le PC, lance DCS, puis remet tout en place.
    /// Les logiciels choisis reçoivent une demande de fermeture normale ; aucun n'est arrêté de force.
    /// </summary>
    public sealed class FlightMode
    {
        public sealed class App { public string Path, Title; }

        static readonly HashSet<string> Ignored = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Loucetios", "explorer", "DCS", "DCS_updater", "ApplicationFrameHost", "SystemSettings", "TextInputHost", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "Taskmgr", "mmc"
        };

        readonly string _state;
        public FlightMode(string state) { _state = state; }

        /// <summary>Logiciels de l'utilisateur qui ont une fenêtre ouverte.</summary>
        public static List<App> Running()
        {
            var list = new List<App>();
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            foreach (var p in Process.GetProcesses())
                using (p)
                {
                    try
                    {
                        if (p.MainWindowHandle == IntPtr.Zero || Ignored.Contains(p.ProcessName)) continue;
                        string path = p.MainModule.FileName;
                        if (UserFiles.IsInside(path, windows) || list.Any(a => UserFiles.SamePath(a.Path, path))) continue;
                        string title = p.MainModule.FileVersionInfo.FileDescription;
                        list.Add(new App { Path = path, Title = string.IsNullOrEmpty(title) ? p.ProcessName : title });
                    }
                    catch (Exception) { /* logiciel protégé ou déjà fermé : ne pas y toucher */ }
                }
            return list.OrderBy(a => a.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>Une session précédente n'a pas été remise en place, par exemple après une coupure.</summary>
        public bool Pending { get { return File.Exists(_state); } }

        /// <summary>À lancer hors du fil de l'interface. Revient quand DCS est fermé et que tout est remis en place.</summary>
        public void Run(DcsInstall dcs, List<string> close, bool power, bool priority, Action<string> tell)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_state));
            // Une session coupée n'a pas encore été remise en place : garder son état d'origine, pas l'état actuel.
            var closed = Pending ? File.ReadAllLines(_state).ToList() : new List<string>();
            string oldPower = closed.Count > 0 ? closed[0] : "";
            if (closed.Count > 0) closed.RemoveAt(0);
            if (oldPower == "" && power) oldPower = Tweaks.Power();
            Save(oldPower, closed);
            try
            {
                var kept = new List<string>();
                foreach (string path in close)
                {
                    tell(T("Fermeture de {0}...", System.IO.Path.GetFileNameWithoutExtension(path)));
                    if (Close(path)) { if (!closed.Contains(path)) closed.Add(path); Save(oldPower, closed); } else kept.Add(System.IO.Path.GetFileNameWithoutExtension(path));
                }
                if (power) Tweaks.BestPower();
                Start(dcs);
                tell(T("DCS se lance.{0} Laissez Loucetios ouvert : tout sera remis en place à la fin.", kept.Count > 0 ? T(" Restés ouverts : {0}.", string.Join(", ", kept.ToArray())) : ""));
                Wait(priority);
            }
            finally { Restore(); }
        }

        static bool Close(string path)
        {
            foreach (var p in Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(path)))
                using (p)
                {
                    try { if (p.MainWindowHandle != IntPtr.Zero && UserFiles.SamePath(p.MainModule.FileName, path)) p.CloseMainWindow(); }
                    catch (Exception) { }
                }
            for (int i = 0; i < 20; i++)
            {
                Thread.Sleep(500);
                if (!Alive(path)) return true;
            }
            return false; // réduit dans la barre des tâches, ou il demande d'enregistrer un document
        }

        static bool Alive(string path)
        {
            var all = Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(path));
            foreach (var p in all) p.Dispose();
            return all.Length > 0;
        }

        static void Start(DcsInstall dcs)
        {
            var info = dcs.IsSteam ? new ProcessStartInfo("steam://rungameid/223750") : new ProcessStartInfo(Scanner.Exe(dcs.InstallDir)) { WorkingDirectory = dcs.InstallDir };
            info.UseShellExecute = true;
            Process.Start(info);
        }

        static void Wait(bool priority)
        {
            DateTime limit = DateTime.UtcNow.AddMinutes(5);
            while (!Scanner.DcsIsRunning())
            {
                if (DateTime.UtcNow > limit) throw new InvalidOperationException(T("DCS ne s'est pas lancé. Tout a été remis en place."));
                Thread.Sleep(2000);
            }
            // DCS se ferme et se relance entre son lanceur et le jeu.
            for (int absent = 0; absent < 10; absent = Scanner.DcsIsRunning() ? 0 : absent + 1)
            {
                Thread.Sleep(3000);
                if (!priority) continue;
                foreach (var p in Process.GetProcessesByName("DCS"))
                    using (p)
                    {
                        try { if (p.PriorityClass == ProcessPriorityClass.Normal) p.PriorityClass = ProcessPriorityClass.AboveNormal; } catch (Exception) { }
                    }
            }
        }

        void Save(string power, List<string> closed) { File.WriteAllLines(_state, new[] { power }.Concat(closed)); }

        public void Restore()
        {
            if (!Pending) return;
            string[] l = File.ReadAllLines(_state);
            File.Delete(_state);
            foreach (string path in l.Skip(1))
            {
                try { if (File.Exists(path) && !Alive(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(path) }); }
                catch (Exception) { }
            }
            if (l.Length > 0 && l[0] != "") Tweaks.SetPower(l[0]);
        }
    }
}
