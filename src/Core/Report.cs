using System;
using System.Collections.Generic;
using System.Text;

namespace Loucetios.Core
{
    /// <summary>Rapport texte. Il ne contient ni nom d'utilisateur, ni chemin de dossier.</summary>
    public static class Report
    {
        public static string Build(PcInfo pc, DcsInstall dcs, Usage usage, IEnumerable<KeyValuePair<Profile, Analysis>> analyses, List<Finding> findings, List<string> scanErrors)
        {
            var b = new StringBuilder();
            b.AppendLine("Loucetios - rapport du " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
            b.AppendLine().AppendLine("PC");
            foreach (string l in Lines(pc)) b.AppendLine("  " + l);
            if (dcs != null) b.AppendLine().AppendLine("DCS " + dcs.Version + " (" + dcs + "), disque " + (dcs.DriveKind == "" ? "de type inconnu" : dcs.DriveKind) + ", " + dcs.UserMods + " mods dans Saved Games");
            foreach (var pair in analyses)
            {
                b.AppendLine().AppendLine("Profil " + ProfileName(pair.Key) + " (" + (usage == Usage.VR ? "VR" : "écran") + ")").AppendLine("  " + pair.Value.Summary);
                foreach (var r in pair.Value.Items) b.AppendLine("  [" + ImpactName(r.Impact) + "] " + r.Label + " : " + r.CurrentText + " -> " + r.ProposedText);
                if (pair.Value.Items.Count == 0) b.AppendLine("  Aucun changement proposé.");
            }
            b.AppendLine().AppendLine("Constats");
            foreach (var f in findings) b.AppendLine("  [" + f.Severity + "] " + f.Title);
            if (scanErrors.Count > 0)
            {
                b.AppendLine().AppendLine("Éléments non détectés");
                foreach (string e in scanErrors) b.AppendLine("  " + e);
            }
            return b.ToString();
        }

        public static List<string> Lines(PcInfo pc)
        {
            const string none = "non détecté";
            return new List<string>
            {
                "Processeur : " + (pc.CpuName == "" ? none : pc.CpuName + " (" + pc.Cores + " cœurs, " + pc.Threads + " threads)"),
                "Carte graphique : " + (pc.GpuName == "" ? none : pc.GpuName + (pc.VramGb > 0 ? ", " + pc.VramGb.ToString("0.#") + " Go" : "")),
                "Pilote : " + (pc.GpuDriver == "" ? none : pc.GpuDriver + (pc.GpuDriverDate == "" ? "" : " du " + pc.GpuDriverDate)),
                "Mémoire vive : " + (pc.RamGb <= 0 ? none : Math.Round(pc.RamGb) + " Go " + pc.RamType + (pc.RamMhz > 0 ? " à " + pc.RamMhz + " MT/s" : "")),
                "Écran : " + (pc.ScreenWidth <= 0 ? none : pc.ScreenWidth + " x " + pc.ScreenHeight + " à " + pc.RefreshHz + " Hz"),
                "Windows : " + (pc.Windows == "" ? none : pc.Windows),
            };
        }

        public static string ProfileName(Profile p) { return p == Profile.Performance ? "Performances" : p == Profile.Balanced ? "Équilibré" : "Qualité"; }
        public static string ImpactName(Impact i) { return i == Impact.High ? "Fort" : i == Impact.Medium ? "Moyen" : "Faible"; }
    }
}
