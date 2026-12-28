using static Loucetios.Core.Lang;
using System.Collections.Generic;

namespace Loucetios.Core
{
    public static class Labels
    {
        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            {"graphics.Upscaling","Mise à l'échelle (upscaling)"},{"graphics.AA","Anti-aliasing"},{"graphics.DLSS_PerfQuality","Qualité DLSS"},
            {"graphics.Scaling","Échelle de rendu FSR/NIS"},{"graphics.SSAO","Occlusion ambiante (SSAO)"},{"graphics.SSLR","Réflexions écran (SSLR)"},
            {"graphics.SSS","Ombres de contact (SSS)"},{"graphics.clouds","Nuages"},{"graphics.water","Eau"},{"graphics.shadows","Ombres"},
            {"graphics.flatTerrainShadows","Ombres des objets du terrain"},{"graphics.secondaryShadows","Ombres secondaires"},
            {"graphics.BlurFlatShadows","Flou des ombres plates"},{"graphics.visibRange","Distance de visibilité"},
            {"graphics.forestDistanceFactor","Distance des forêts"},{"graphics.clutterMaxDistance","Herbe et petits objets"},
            {"graphics.chimneySmokeDensity","Fumée des cheminées"},{"graphics.civTraffic","Trafic civil"},{"graphics.heatBlr","Flou de chaleur"},
            {"graphics.motionBlur","Flou de mouvement"},{"graphics.DOF","Profondeur de champ"},{"graphics.LensEffects","Effets d'objectif"},
            {"graphics.volumetricLights","Lumières volumétriques"},{"graphics.rainDroplets","Gouttes de pluie"},
            {"graphics.cockpitGI","Illumination globale du cockpit"},{"graphics.textures","Textures"},{"graphics.terrainTextures","Textures du terrain"},
            {"graphics.preloadRadius","Rayon de préchargement"},{"graphics.anisotropy","Filtrage anisotrope"},{"graphics.sync","Synchro verticale (VSync)"},
            {"graphics.maxFPS","Limite d'images par seconde"},{"views.cockpit.mirrors","Rétroviseurs"},
            {"views.cockpit.avionicsMFDEveryFrame","Écrans du cockpit à chaque image"},{"views.cockpit.avionics","Résolution des écrans du cockpit"},
            {"plugins.Tacview.tacviewDataCaptureMode","Tacview : précision d'enregistrement"},
            {"autoexec.disable_write_track","Hors menu : ne plus enregistrer de replay (.trk)"},{"autoexec.objects","Hors menu : objets affichés jusqu'à 60 km au lieu de 80"},
            {"VR.pixel_density","Densité de pixels VR"},{"VR.bloom","Bloom VR"},{"VR.openxr_quadView","Quad Views (rendu fovéal)"},{"VR.enableHMDMask","Masque du casque VR"},
        };

        static readonly Dictionary<string, string> Values = new Dictionary<string, string>
        {
            {"graphics.DLSS_PerfQuality","1=Qualité;2=Équilibré;3=Performance;4=Ultra performance"},
            {"graphics.SSAO","0=Désactivé;1=Bas;2=Haut"},{"graphics.clouds","0=Bas;1=Standard;2=Haut;3=Ultra"},
            {"graphics.water","0=Bas;1=Moyen;2=Haut"},{"graphics.shadows","0=Désactivé;1=Plates;2=Bas;3=Moyen;4=Haut"},
            {"graphics.flatTerrainShadows","0=Par défaut;1=Plates;2=Désactivé"},{"graphics.heatBlr","0=Désactivé;1=Bas;2=Haut"},
            {"graphics.motionBlur","0=Désactivé;1=Bas;2=Haut"},{"graphics.DOF","0=Désactivé;1=Bokeh;2=Simple"},
            {"graphics.LensEffects","0=Aucun;1=Saleté;2=Reflets;3=Saleté + reflets"},{"graphics.rainDroplets","0=Désactivé;1=Bas;2=Haut"},
            {"graphics.textures","0=Bas;1=Moyen;2=Haut"},{"graphics.terrainTextures","min=Bas;max=Haut"},
            {"graphics.anisotropy","0=Désactivé;1=2x;2=4x;3=8x;4=16x"},{"views.cockpit.avionics","0=256;1=512;3=1024"},
            {"graphics.civTraffic","=Désactivé;low=Bas;medium=Moyen;high=Haut"},
            {"graphics.visibRange","Low=Basse;Medium=Moyenne;High=Haute;Ultra=Ultra;Extreme=Extrême"},
            {"plugins.Tacview.tacviewDataCaptureMode","1=Précis;8=Équilibré;16=Rapide"},
            {"graphics.Upscaling","OFF=Désactivé"},{"graphics.AA","OFF=Désactivé"},
        };

        static readonly HashSet<string> OnOff = new HashSet<string>
        {
            "graphics.SSLR","graphics.SSS","graphics.secondaryShadows","graphics.BlurFlatShadows","graphics.volumetricLights","graphics.cockpitGI"
        };

        public static string Name(string key) { string n; return Names.TryGetValue(key, out n) ? T(n) : key; }

        public static string Value(string key, string literal)
        {
            string text = LuaValue.ToText(literal), map;
            if (text == "true") return T("Activé");
            if (text == "false") return T("Désactivé");
            double d;
            if (OnOff.Contains(key)) return LuaValue.TryNumber(text, out d) && d > 0 ? T("Activé") : T("Désactivé");
            if (Values.TryGetValue(key, out map))
                foreach (string pair in map.Split(';'))
                {
                    int eq = pair.IndexOf('=');
                    if (LuaValue.Same(pair.Substring(0, eq), text)) return T(pair.Substring(eq + 1));
                }
            if (key == "graphics.preloadRadius" && LuaValue.TryNumber(text, out d)) return T("{0} km", (d / 1000).ToString("0"));
            if (key == "graphics.clutterMaxDistance") return LuaValue.Same(text, "0") ? T("Désactivé") : Ltr(text + " m");
            if (LuaValue.TryNumber(text, out d)) return d.ToString("0.##");
            return text;
        }
    }
}
