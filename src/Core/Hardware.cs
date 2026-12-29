using System;
using System.Text.RegularExpressions;

namespace Loucetios.Core
{
    /// <summary>
    /// Estimation de la puissance à partir du nom du matériel.
    /// Carte graphique : indice relatif approximatif, RTX 3060 = 100. Ce n'est pas une mesure dans DCS.
    /// </summary>
    public static class Hardware
    {
        // Du plus précis au plus général : la première expression qui correspond gagne.
        static readonly string[] Gpus =
        {
            @"RTX\s*5090=500", @"RTX\s*5080=335", @"RTX\s*5070\s*Ti=290", @"RTX\s*5070=225", @"RTX\s*5060\s*Ti=165", @"RTX\s*5060=140", @"RTX\s*5050=100",
            @"RTX\s*4090=385", @"RTX\s*4080=300", @"RTX\s*4070\s*Ti=235", @"RTX\s*4070\s*S=218", @"RTX\s*4070=189", @"RTX\s*4060\s*Ti=145", @"RTX\s*4060=118", @"RTX\s*4050=85",
            @"RTX\s*3090=215", @"RTX\s*3080\s*Ti=212", @"RTX\s*3080=190", @"RTX\s*3070\s*Ti=160", @"RTX\s*3070=150", @"RTX\s*3060\s*Ti=132", @"RTX\s*3060=100", @"RTX\s*3050=70",
            @"RTX\s*2080\s*Ti=135", @"RTX\s*2080\s*S=117", @"RTX\s*2080=110", @"RTX\s*2070\s*S=103", @"RTX\s*2070=90", @"RTX\s*2060=78",
            @"GTX\s*1660\s*(Ti|S)=70", @"GTX\s*1660=62", @"GTX\s*1650=45", @"GTX\s*1080\s*Ti=105", @"GTX\s*1080=82", @"GTX\s*1070\s*Ti=76", @"GTX\s*1070=67", @"GTX\s*1060=50", @"GTX\s*1050=28",
            @"GTX\s*980\s*Ti=65", @"GTX\s*980=52", @"GTX\s*970=45", @"GTX\s*9[56]0=28",
            @"RX\s*9070\s*XT=295", @"RX\s*9070=265", @"RX\s*9060\s*XT=165", @"RX\s*9060=140",
            @"RX\s*7900\s*XTX=300", @"RX\s*7900\s*XT=255", @"RX\s*7900=220", @"RX\s*7800\s*XT=205", @"RX\s*7700\s*XT=172", @"RX\s*7700=160", @"RX\s*7600\s*XT=118", @"RX\s*7600=113",
            @"RX\s*6950\s*XT=230", @"RX\s*6900\s*XT=215", @"RX\s*6800\s*XT=200", @"RX\s*6800=170", @"RX\s*6750\s*XT=142", @"RX\s*6700\s*XT=135", @"RX\s*6700=118",
            @"RX\s*6650\s*XT=110", @"RX\s*6600\s*XT=108", @"RX\s*6600=90", @"RX\s*6500=40", @"RX\s*6400=30",
            @"RX\s*5700\s*XT=98", @"RX\s*5700=87", @"RX\s*5600=78", @"RX\s*5500=55", @"Radeon\s*VII=97", @"Vega\s*64=72", @"Vega\s*56=65", @"RX\s*590=55", @"RX\s*[45]80=50", @"RX\s*[45]70=43",
            @"Arc.*B580=125", @"Arc.*B570=108", @"Arc.*A770=105", @"Arc.*A750=95", @"Arc.*A580=85", @"Arc.*A380=35",
        };

        public static int GpuScore(PcInfo pc, out bool estimated)
        {
            estimated = false;
            string name = Regex.Replace(pc.GpuName ?? "", @"\((TM|R)\)", "", RegexOptions.IgnoreCase);
            foreach (string row in Gpus)
            {
                int eq = row.LastIndexOf('=');
                if (!Regex.IsMatch(name, @"\b" + row.Substring(0, eq), RegexOptions.IgnoreCase)) continue;
                double score = int.Parse(row.Substring(eq + 1));
                // À nom égal, une puce de portable est moins puissante.
                bool mobile = Regex.IsMatch(name, @"Laptop|Mobile|Max-Q|\d{4}[MS]\b", RegexOptions.IgnoreCase);
                return (int)(mobile ? score * 0.75 : score);
            }
            estimated = true;
            if (pc.VramGb >= 20) return 250;
            if (pc.VramGb >= 15) return 180;
            if (pc.VramGb >= 11) return 130;
            if (pc.VramGb >= 7.5) return 90;
            if (pc.VramGb >= 5.5) return 60;
            return 25;
        }

        public static bool SupportsDlss(string gpu) { return Regex.IsMatch(gpu ?? "", @"\bRTX\b", RegexOptions.IgnoreCase); }

        /// <summary>0 = limité, 1 = moyen, 2 = rapide, 3 = très rapide (cache 3D récent).</summary>
        public static int CpuClass(PcInfo pc, out bool estimated)
        {
            string n = Regex.Replace(pc.CpuName ?? "", @"\((TM|R)\)", "", RegexOptions.IgnoreCase);
            estimated = false;
            int c = -1;
            Match m;
            if ((m = Regex.Match(n, @"Ryzen.*?\b(\d)(\d{3})(\w*)", RegexOptions.IgnoreCase)).Success)
            {
                int gen = m.Groups[1].Value[0] - '0';
                bool x3d = m.Groups[3].Value.ToUpperInvariant().Contains("X3D");
                c = gen >= 7 ? 2 : gen == 5 ? 1 : 0;
                if (x3d) c++;
            }
            else if (Regex.IsMatch(n, @"Core Ultra|\bCore [3579] \d{3}|Ryzen AI", RegexOptions.IgnoreCase)) c = 2;
            else if ((m = Regex.Match(n, @"\bi[3579]-(\d{4,5})", RegexOptions.IgnoreCase)).Success)
            {
                int model = int.Parse(m.Groups[1].Value);
                // i7-1355U : 13e génération. i7-9700 : 9e.
                int gen = model >= 10000 ? model / 1000 : model / 1000 == 1 ? model / 100 : model / 1000;
                c = gen >= 12 ? 2 : gen >= 10 ? 1 : 0;
            }
            if (c < 0) { estimated = true; c = 1; }
            if (pc.Cores > 0 && pc.Cores <= 4) c = 0;
            return Math.Min(3, c);
        }
    }
}
