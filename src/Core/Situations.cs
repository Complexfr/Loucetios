using System;
using System.Collections.Generic;

namespace Loucetios.Core
{
    /// <summary>Presets prêts à l'emploi, calculés pour le PC du joueur.</summary>
    public static class Situations
    {
        public static readonly string[] Names = { "Solo", "Multijoueur", "VR", "Carte lourde" };

        public static Analysis Analyse(string name, PcInfo pc, LuaOptions options, OptionsSchema schema)
        {
            switch (name)
            {
                case "Solo": return Engine.Analyse(pc, options, schema, Profile.Balanced, Usage.Screen);
                // Un serveur chargé ou un terrain dense demande surtout du processeur : viser un cran plus bas.
                case "Multijoueur": return Engine.Analyse(pc, options, schema, Profile.Balanced, Usage.Screen, null, 0, 1);
                case "Carte lourde": return Engine.Analyse(pc, options, schema, Profile.Performance, Usage.Screen, null, 0, 1);
                case "VR": return Engine.Analyse(pc, options, schema, Profile.Performance, Usage.VR);
                default: throw new ArgumentException(name);
            }
        }
    }
}
