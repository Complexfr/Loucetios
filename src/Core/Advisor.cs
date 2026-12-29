using static Loucetios.Core.Lang;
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
                add(Severity.Important, T("Écran réglé à {0} Hz au lieu de {1} Hz", pc.RefreshHz, pc.MaxRefreshHz), T("Votre écran accepte une fréquence plus élevée à cette définition."), T("Ouvrir l'affichage"), "ms-settings:display-advanced");
            if (pc.PowerSource == "battery")
                add(Severity.Important, T("PC portable sur batterie"), T("Les performances sont réduites. Branchez le secteur avant de voler."), null, null);
            if (pc.PowerModeIsBest == false)
                add(Severity.Advice, T("Mode d'alimentation : {0}", pc.PowerMode), T("Choisissez « Meilleures performances » pendant vos vols."), T("Ouvrir l'alimentation"), "ms-settings:powersleep");
            if (pc.GpuPreferenceHigh == false)
                add(Severity.Advice, T("Deux cartes graphiques détectées"), T("Ajoutez DCS.exe dans les paramètres graphiques et choisissez « Performances élevées » pour imposer la carte dédiée."), T("Ouvrir les graphiques"), "ms-settings:display-advancedgraphics");

            if (pc.ResizableBar == false)
                add(Severity.Advice, T("Resizable BAR (Smart Access Memory) semble désactivé"), T("Activez « Above 4G Decoding » et « Re-Size BAR » dans le BIOS. Gain moyen de 3 % sur 36 jeux chez TechSpot, résultats partagés dans DCS."), null, null);

            // Mémoire
            if (pc.RamGb > 0 && pc.RamGb < 31)
                add(Severity.Important, T("{0} Go de mémoire vive", Math.Round(pc.RamGb)), T("32 Go sont conseillés pour DCS, 64 Go pour les grosses missions multijoueur."), null, null);
            if (pc.RamSticks == 1)
                add(Severity.Advice, T("Une seule barrette de mémoire"), T("Deux barrettes activent le double canal, ce qui aide le processeur."), null, null);
            // Windows arrondit ces vitesses : 2666 ou 2667 pour les mêmes barrettes.
            bool below = pc.RamMhz > 0 && pc.RamRatedMhz > pc.RamMhz + 10;
            bool baseSpeed = (pc.RamType == "DDR4" && pc.RamMhz > 0 && pc.RamMhz <= 2667) || (pc.RamType == "DDR5" && pc.RamMhz > 0 && pc.RamMhz <= 4800);
            if (baseSpeed && !below)
                add(Severity.Advice, T("Mémoire {0} à {1} MT/s", pc.RamType, pc.RamMhz), T("C'est une vitesse de base. Si vos barrettes sont vendues plus rapides, activez XMP ou EXPO dans le BIOS."), null, null);
            if (below)
                add(Severity.Advice, T("Mémoire à {0} MT/s pour {1} annoncés", pc.RamMhz, pc.RamRatedMhz), T("Activez XMP ou EXPO dans le BIOS."), null, null);
            if (pc.PagefileGb == 0)
                add(Severity.Important, T("Fichier d'échange désactivé"), T("DCS peut planter quand la mémoire est pleine. Remettez la gestion automatique."), T("Ouvrir les réglages"), "SystemPropertiesPerformance.exe");
            else if (pc.PagefileGb > 0 && pc.RamGb > 0 && pc.RamGb < 60 && pc.PagefileGb < 16)
                add(Severity.Advice, T("Fichier d'échange de {0} Go", pc.PagefileGb.ToString("0.#")), T("Avec moins de 64 Go de mémoire vive, le guide de dépannage du forum DCS conseille 32 Go sur le disque le plus rapide."), T("Ouvrir les réglages"), "SystemPropertiesPerformance.exe");

            // Installation de DCS
            if (dcs != null)
            {
                if (dcs.DriveKind == "HDD")
                    add(Severity.Important, T("DCS est installé sur un disque dur mécanique"), T("Déplacez le jeu sur un SSD : les textures et le terrain sont chargés en plein vol."), null, null);
                if (dcs.FreeGb >= 0 && dcs.FreeGb < 30)
                    add(Severity.Important, T("Il reste {0} Go sur le disque de DCS", dcs.FreeGb.ToString("0")), T("Gardez au moins 30 Go libres."), T("Ouvrir le stockage"), "ms-settings:storagesense");
                if (dcs.RunAsAdmin)
                    add(Severity.Advice, T("DCS.exe est lancé en administrateur"), T("Décochez cette case dans Propriétés > Compatibilité de DCS.exe."), null, null);
                if (dcs.FullscreenOptimizationsDisabled)
                    add(Severity.Advice, T("Optimisations plein écran désactivées pour DCS"), T("Décochez cette case dans Propriétés > Compatibilité de DCS.exe."), null, null);
                if (dcs.ShaderCacheOlderThanGame)
                    add(Severity.Advice, T("Cache de shaders antérieur à la dernière mise à jour de DCS"), T("{0} Mo. Le vider peut supprimer des saccades. Le premier chargement suivant sera plus long.", dcs.ShaderCacheMb.ToString("0")), null, null);
                if (dcs.GunnerScripts)
                    add(Severity.Advice, T("Scripts d'export de mitrailleur (OH-6 ou UH-60) présents"), T("Le guide de dépannage du forum DCS conseille de les retirer si vous n'utilisez pas ces mods."), null, null);
                if (dcs.AutoexecOverrides.Count > 0)
                    add(Severity.Advice, T("autoexec.cfg remplace des options graphiques"), T("{0}. Ces valeurs passent avant le menu de DCS et avant Loucetios.", string.Join(", ", dcs.AutoexecOverrides.ToArray())), null, null);
                if (dcs.ExportScripts.Count >= 3)
                    add(Severity.Important, T("{0} scripts d'export actifs", dcs.ExportScripts.Count), T("{0}. Ils ralentissent DCS pendant le vol, surtout en multijoueur. Dans chaque logiciel concerné, coupez l'export DCS que vous n'utilisez pas, puis comparez.", string.Join(", ", dcs.ExportScripts.ToArray())), null, null);
                else if (dcs.ExportScripts.Count > 0)
                    add(Severity.Info, T("Scripts d'export actifs : {0}", string.Join(", ", dcs.ExportScripts.ToArray())), T("Ils ralentissent DCS pendant le vol. En cas de saccades, testez sans."), null, null);
            }

            // Pilote et génération d'images
            DateTime driver;
            if (DateTime.TryParse(pc.GpuDriverDate, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out driver) && driver < DateTime.Now.AddMonths(-9))
                add(Severity.Advice, T("Pilote graphique du {0}", driver.ToString("dd/MM/yyyy")), T("Il a plus de neuf mois. Installez la dernière version depuis le site du fabricant."), null, null);
            string generation = FrameGeneration(pc.GpuName);
            if (generation != null)
                add(Severity.Info, T("Génération d'images possible avec {0}", generation), T("Le pilote ajoute des images intermédiaires : l'image paraît plus fluide, mais DCS ne calcule pas plus vite et la latence augmente. À essayer au-dessus de 50 images/s. Des défauts autour du cockpit sont possibles."), null, null);
            if (pc.OpenXrRuntime != "")
                add(Severity.Info, T("OpenXR actif : {0}", pc.OpenXrRuntime), pc.OpenXrLayers.Count == 0 ? T("Aucune couche OpenXR ajoutée.") : T("Couches ajoutées : {0}. En VR, désactivez celles que vous n'utilisez pas.", string.Join(", ", pc.OpenXrLayers.ToArray())), null, null);

            // Logiciels
            if (pc.OverlayApps.Count > 0)
                add(Severity.Info, T("Logiciels ouverts : {0}", string.Join(", ", pc.OverlayApps.ToArray())), T("En cas de saccades, fermez-les pour comparer."), null, null);
            if (pc.MemoryIntegrity == true)
                add(Severity.Info, T("Intégrité de la mémoire Windows activée"), T("La couper a fait gagner environ 5 % en moyenne et 10 % dans Flight Simulator chez Tom's Hardware, mais réduit la protection contre les logiciels malveillants. Loucetios conseille de la garder. Sans rapport avec la vérification d'intégrité de DCS."), null, null);

            list.Sort((a, b) => b.Severity.CompareTo(a.Severity));
            if (list.Count == 0) add(Severity.Ok, T("Rien à signaler"), T("Aucun problème connu détecté sur ce PC."), null, null);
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
