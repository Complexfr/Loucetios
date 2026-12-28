using static Loucetios.Core.Lang;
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
            b.AppendLine(T("Loucetios - rapport du {0}", DateTime.Now.ToString("yyyy-MM-dd HH:mm")));
            b.AppendLine().AppendLine("PC");
            foreach (string l in Lines(pc)) b.AppendLine("  " + l);
            if (dcs != null) b.AppendLine().AppendLine(T("DCS {0} ({1}), disque {2}, {3} mods dans Saved Games", dcs.Version, dcs, dcs.DriveKind == "" ? T("de type inconnu") : dcs.DriveKind, dcs.UserMods));
            foreach (var pair in analyses)
            {
                b.AppendLine().AppendLine(T("Profil {0} ({1})", ProfileName(pair.Key), usage == Usage.VR ? "VR" : T("écran"))).AppendLine("  " + pair.Value.Summary);
                foreach (var r in pair.Value.Items) b.AppendLine("  [" + ImpactName(r.Impact) + "] " + r.Label + " : " + r.CurrentText + " -> " + r.ProposedText);
                if (pair.Value.Items.Count == 0) b.AppendLine(T("  Aucun changement proposé."));
            }
            b.AppendLine().AppendLine(T("Constats"));
            foreach (var f in findings) b.AppendLine("  [" + f.Severity + "] " + f.Title);
            if (scanErrors.Count > 0)
            {
                b.AppendLine().AppendLine(T("Éléments non détectés"));
                foreach (string e in scanErrors) b.AppendLine("  " + e);
            }
            return b.ToString();
        }

        public static List<string> Lines(PcInfo pc)
        {
            string none = T("non détecté");
            return new List<string>
            {
                T("Processeur : {0}", pc.CpuName == "" ? none : T("{0} ({1} cœurs, {2} threads)", pc.CpuName, pc.Cores, pc.Threads)),
                T("Carte graphique : {0}", pc.GpuName == "" ? none : pc.GpuName + (pc.VramGb > 0 ? T(", {0} Go", pc.VramGb.ToString("0.#")) : "")),
                T("Pilote : {0}", pc.GpuDriver == "" ? none : pc.GpuDriver + (pc.GpuDriverDate == "" ? "" : T(" du {0}", pc.GpuDriverDate))),
                T("Mémoire vive : {0}", pc.RamGb <= 0 ? none : T("{0} Go {1}{2}", Math.Round(pc.RamGb), pc.RamType, pc.RamMhz > 0 ? T(" à {0} MT/s", pc.RamMhz) : "")),
                T("Écran : {0}", pc.ScreenWidth <= 0 ? none : T("{0} x {1} à {2} Hz", pc.ScreenWidth, pc.ScreenHeight, pc.RefreshHz)),
                T("Windows : {0}", pc.Windows == "" ? none : pc.Windows),
            };
        }

        public static string ProfileName(Profile p) { return p == Profile.Performance ? T("Performances") : p == Profile.Balanced ? T("Équilibré") : T("Qualité"); }
        public static string ImpactName(Impact i) { return i == Impact.High ? T("Fort") : i == Impact.Medium ? T("Moyen") : T("Faible"); }
    }
}
