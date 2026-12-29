using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Loucetios.Core;
using Microsoft.Win32;

namespace Loucetios.Windows
{
    /// <summary>
    /// Réglages Windows du compte de l'utilisateur, sans droits administrateur. L'ancienne valeur est gardée pour l'annulation.
    /// </summary>
    public sealed class Tweaks
    {
        public sealed class Tweak
        {
            public string Id, Title, Detail;
            public Func<string> Get;
            public Action<string> Set;
            public string Wanted;
            public Func<string, bool> Enough; // autre valeur aussi bonne, à ne pas changer
            public bool Done { get { string v = Get(); return v == Wanted || Enough != null && Enough(v); } }
        }

        static readonly Guid Balanced = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"), Best = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");
        const string Missing = "(absent)";
        readonly string _journal;
        public readonly List<Tweak> All = new List<Tweak>();

        public Tweaks(string journal, DcsInstall dcs, bool twoCards)
        {
            _journal = journal;
            All.Add(new Tweak { Id = "alimentation", Title = T("Mode d'alimentation « Meilleures performances »"), Detail = T("Consomme plus et chauffe plus, même hors du jeu."), Get = Power, Set = SetPower, Wanted = Balanced + "|" + Best, Enough = Fast });
            All.Add(Value("mode-jeu", T("Mode Jeu de Windows"), T("Windows limite ses tâches de fond pendant le jeu."), @"Software\Microsoft\GameBar", "AutoGameModeEnabled", "1"));
            All.Add(Value("captures", T("Couper l'enregistrement permanent du jeu"), T("La Xbox Game Bar n'enregistre plus en continu en arrière-plan."), @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "HistoricalCaptureEnabled", "0"));
            if (twoCards && dcs != null && dcs.InstallDir != null)
                All.Add(Value("carte", T("Imposer la carte graphique dédiée à DCS"), T("Utile sur un PC portable à deux cartes graphiques."), @"Software\Microsoft\DirectX\UserGpuPreferences", Scanner.Exe(dcs.InstallDir), "GpuPreference=2;"));
        }

        /// <summary>Plan actif et mode choisi dans les paramètres Windows.</summary>
        public static string Power() { return Native.ActiveScheme() + "|" + Native.Overlay(); }

        public static void SetPower(string value)
        {
            string[] p = value.Split('|');
            Native.SetScheme(new Guid(p[0]));
            if (new Guid(p[0]) == Balanced) Native.SetOverlay(new Guid(p[1]));
        }

        /// <summary>Plans « Performances élevées » et « Performances optimales » de Windows : déjà au maximum.</summary>
        static bool Fast(string power) { return power.StartsWith("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c|") || power.StartsWith("e9a42b02-d5df-448d-aa00-03f14749eb61|"); }

        public static void BestPower() { if (!Fast(Power())) SetPower(Balanced + "|" + Best); }

        static Tweak Value(string id, string title, string detail, string key, string name, string wanted)
        {
            return new Tweak
            {
                Id = id, Title = title, Detail = detail, Wanted = wanted,
                Get = () => { using (var k = Registry.CurrentUser.OpenSubKey(key)) return Convert.ToString((k == null ? null : k.GetValue(name)) ?? Missing); },
                Set = v =>
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(key))
                    {
                        int n;
                        if (v == Missing) k.DeleteValue(name, false);
                        else if (int.TryParse(v, out n)) k.SetValue(name, n, RegistryValueKind.DWord);
                        else k.SetValue(name, v, RegistryValueKind.String);
                    }
                }
            };
        }

        Dictionary<string, string> Journal()
        {
            if (!File.Exists(_journal)) return new Dictionary<string, string>();
            return File.ReadAllLines(_journal).Select(l => l.Split('\t')).Where(f => f.Length == 2).ToDictionary(f => f[0], f => f[1]);
        }

        void Save(Dictionary<string, string> j)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_journal));
            File.WriteAllLines(_journal, j.Select(p => p.Key + "\t" + p.Value));
        }

        public bool CanUndo { get { return Journal().Count > 0; } }

        public void Apply(Tweak t)
        {
            var j = Journal();
            if (!j.ContainsKey(t.Id)) { j[t.Id] = t.Get(); Save(j); }
            t.Set(t.Wanted);
            if (!t.Done) throw new InvalidOperationException(T("Windows n'a pas gardé ce réglage : {0}.", t.Title));
        }

        public int Undo()
        {
            var j = Journal();
            int n = 0;
            foreach (var t in All)
            {
                string old;
                if (!j.TryGetValue(t.Id, out old)) continue;
                if (t.Get() == t.Wanted) { t.Set(old); n++; } // modifié depuis par l'utilisateur : laissé tel quel
                j.Remove(t.Id);
                Save(j);
            }
            return n;
        }
    }
}
