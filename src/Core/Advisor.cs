using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Loucetios.Core
{
    /// <summary>Constats sur le PC et sur DCS. Loucetios les signale mais ne modifie pas Windows.</summary>
    public static class Advisor
    {
        public static List<Finding> Check(PcInfo pc, DcsInstall dcs)
        {
            var list = new List<Finding>();
            Action<Severity, string, string, string, string> add = (s, t, d, l, u) =>
                list.Add(new Finding { Severity = s, Title = t, Detail = d, ActionLabel = l, ActionUri = u });

            // Affichage et alimentation
            if (pc.RefreshHz > 0 && pc.MaxRefreshHz >= pc.RefreshHz + 10)
                add(Severity.Important, "Écran réglé à " + pc.RefreshHz + " Hz au lieu de " + pc.MaxRefreshHz + " Hz", "Votre écran accepte une fréquence plus élevée à cette définition.", "Ouvrir l'affichage", "ms-settings:display-advanced");
            if (pc.PowerSource == "battery")
                add(Severity.Important, "PC portable sur batterie", "Les performances sont réduites. Branchez le secteur avant de voler.", null, null);
            if (pc.PowerModeIsBest == false)
                add(Severity.Advice, "Mode d'alimentation : " + pc.PowerMode, "Choisissez « Meilleures performances » pendant vos vols.", "Ouvrir l'alimentation", "ms-settings:powersleep");
            if (pc.GpuPreferenceHigh == false)
                add(Severity.Advice, "Deux cartes graphiques détectées", "Ajoutez DCS.exe dans les paramètres graphiques et choisissez « Performances élevées » pour imposer la carte dédiée.", "Ouvrir les graphiques", "ms-settings:display-advancedgraphics");

            if (pc.ResizableBar == false)
                add(Severity.Advice, "Resizable BAR (Smart Access Memory) semble désactivé", "Activez « Above 4G Decoding » et « Re-Size BAR » dans le BIOS. Gain moyen de 3 % sur 36 jeux chez TechSpot, résultats partagés dans DCS.", null, null);

            // Mémoire
            if (pc.RamGb > 0 && pc.RamGb < 31)
                add(Severity.Important, Math.Round(pc.RamGb) + " Go de mémoire vive", "32 Go sont conseillés pour DCS, 64 Go pour les grosses missions multijoueur.", null, null);
            if (pc.RamSticks == 1)
                add(Severity.Advice, "Une seule barrette de mémoire", "Deux barrettes activent le double canal, ce qui aide le processeur.", null, null);
            bool baseSpeed = (pc.RamType == "DDR4" && pc.RamMhz > 0 && pc.RamMhz <= 2666) || (pc.RamType == "DDR5" && pc.RamMhz > 0 && pc.RamMhz <= 4800);
            if (baseSpeed)
                add(Severity.Advice, "Mémoire " + pc.RamType + " à " + pc.RamMhz + " MT/s", "C'est une vitesse de base. Si vos barrettes sont vendues plus rapides, activez XMP ou EXPO dans le BIOS.", null, null);
            if (pc.RamRatedMhz > pc.RamMhz && pc.RamMhz > 0)
                add(Severity.Advice, "Mémoire à " + pc.RamMhz + " MT/s pour " + pc.RamRatedMhz + " annoncés", "Activez XMP ou EXPO dans le BIOS.", null, null);
            if (pc.PagefileGb == 0)
                add(Severity.Important, "Fichier d'échange désactivé", "DCS peut planter quand la mémoire est pleine. Remettez la gestion automatique.", "Ouvrir les réglages", "SystemPropertiesPerformance.exe");
            else if (pc.PagefileGb > 0 && pc.RamGb > 0 && pc.RamGb < 60 && pc.PagefileGb < 16)
                add(Severity.Advice, "Fichier d'échange de " + pc.PagefileGb.ToString("0.#") + " Go", "Avec moins de 64 Go de mémoire vive, le guide de dépannage du forum DCS conseille 32 Go sur le disque le plus rapide.", "Ouvrir les réglages", "SystemPropertiesPerformance.exe");

            // Installation de DCS
            if (dcs != null)
            {
                if (dcs.DriveKind == "HDD")
                    add(Severity.Important, "DCS est installé sur un disque dur mécanique", "Déplacez le jeu sur un SSD : les textures et le terrain sont chargés en plein vol.", null, null);
                if (dcs.FreeGb >= 0 && dcs.FreeGb < 30)
                    add(Severity.Important, "Il reste " + dcs.FreeGb.ToString("0") + " Go sur le disque de DCS", "Gardez au moins 30 Go libres.", "Ouvrir le stockage", "ms-settings:storagesense");
                if (dcs.RunAsAdmin)
                    add(Severity.Advice, "DCS.exe est lancé en administrateur", "Décochez cette case dans Propriétés > Compatibilité de DCS.exe.", null, null);
                if (dcs.FullscreenOptimizationsDisabled)
                    add(Severity.Advice, "Optimisations plein écran désactivées pour DCS", "Décochez cette case dans Propriétés > Compatibilité de DCS.exe.", null, null);
                if (dcs.ShaderCacheOlderThanGame)
                    add(Severity.Advice, "Cache de shaders antérieur à la dernière mise à jour de DCS", dcs.ShaderCacheMb.ToString("0") + " Mo. Le vider peut supprimer des saccades. Le premier chargement suivant sera plus long.", null, null);
                if (dcs.GunnerScripts)
                    add(Severity.Advice, "Scripts d'export de mitrailleur (OH-6 ou UH-60) présents", "Le guide de dépannage du forum DCS conseille de les retirer si vous n'utilisez pas ces mods.", null, null);
                if (dcs.AutoexecOverrides.Count > 0)
                    add(Severity.Advice, "autoexec.cfg remplace des options graphiques", string.Join(", ", dcs.AutoexecOverrides.ToArray()) + ". Ces valeurs passent avant le menu de DCS et avant Loucetios.", null, null);
                if (dcs.ExportScripts.Count >= 3)
                    add(Severity.Important, dcs.ExportScripts.Count + " scripts d'export actifs", string.Join(", ", dcs.ExportScripts.ToArray()) + ". Ils ralentissent DCS pendant le vol, surtout en multijoueur. Dans chaque logiciel concerné, coupez l'export DCS que vous n'utilisez pas, puis comparez.", null, null);
                else if (dcs.ExportScripts.Count > 0)
                    add(Severity.Info, "Scripts d'export actifs : " + string.Join(", ", dcs.ExportScripts.ToArray()), "Ils ralentissent DCS pendant le vol. En cas de saccades, testez sans.", null, null);
            }

            // Pilote et génération d'images
            DateTime driver;
            if (DateTime.TryParse(pc.GpuDriverDate, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out driver) && driver < DateTime.Now.AddMonths(-9))
                add(Severity.Advice, "Pilote graphique du " + driver.ToString("dd/MM/yyyy"), "Il a plus de neuf mois. Installez la dernière version depuis le site du fabricant.", null, null);
            string generation = FrameGeneration(pc.GpuName);
            if (generation != null)
                add(Severity.Info, "Génération d'images possible avec " + generation, "Le pilote ajoute des images intermédiaires : l'image paraît plus fluide, mais DCS ne calcule pas plus vite et la latence augmente. À essayer au-dessus de 50 images/s. Des défauts autour du cockpit sont possibles.", null, null);
            if (pc.OpenXrRuntime != "")
                add(Severity.Info, "OpenXR actif : " + pc.OpenXrRuntime, pc.OpenXrLayers.Count == 0 ? "Aucune couche OpenXR ajoutée." : "Couches ajoutées : " + string.Join(", ", pc.OpenXrLayers.ToArray()) + ". En VR, désactivez celles que vous n'utilisez pas.", null, null);

            // Logiciels
            if (pc.OverlayApps.Count > 0)
                add(Severity.Info, "Logiciels ouverts : " + string.Join(", ", pc.OverlayApps.ToArray()), "En cas de saccades, fermez-les pour comparer.", null, null);
            if (pc.MemoryIntegrity == true)
                add(Severity.Info, "Intégrité de la mémoire Windows activée", "La couper a fait gagner environ 5 % en moyenne et 10 % dans Flight Simulator chez Tom's Hardware, mais réduit la protection contre les logiciels malveillants. Loucetios conseille de la garder. Sans rapport avec la vérification d'intégrité de DCS.", null, null);

            list.Sort((a, b) => b.Severity.CompareTo(a.Severity));
            if (list.Count == 0) add(Severity.Ok, "Rien à signaler", "Aucun problème connu détecté sur ce PC.", null, null);
            return list;
        }

        /// <summary>Technologie du pilote compatible DirectX 11, ou null.</summary>
        public static string FrameGeneration(string gpu)
        {
            gpu = gpu ?? "";
            if (Regex.IsMatch(gpu, @"RX\s*[679]\d{3}\b", RegexOptions.IgnoreCase)) return "AMD Fluid Motion Frames";
            return Regex.IsMatch(gpu, @"RTX\s*[45]0[5-9]0\b", RegexOptions.IgnoreCase) ? "NVIDIA Smooth Motion" : null;
        }
    }
}
