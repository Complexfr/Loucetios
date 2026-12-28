using static Loucetios.Core.Lang;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Loucetios.Core;
using Microsoft.Win32;

namespace Loucetios.Windows
{
    /// <summary>Scan en lecture seule. Chaque étape échoue séparément : un élément non lisible n'arrête pas le scan.</summary>
    public sealed class Scanner
    {
        public readonly List<string> Errors = new List<string>();

        void Try(string what, Action action)
        {
            try { action(); }
            catch (Exception e) { Errors.Add(what + " (" + e.GetType().Name + ")"); }
        }

        static IEnumerable<ManagementObject> Wmi(string query, string scope = @"root\cimv2")
        {
            var options = new EnumerationOptions { Timeout = TimeSpan.FromSeconds(10), ReturnImmediately = true };
            using (var s = new ManagementObjectSearcher(new ManagementScope(scope), new ObjectQuery(query), options))
            using (var r = s.Get())
                foreach (ManagementObject o in r) using (o) yield return o;
        }

        static string Text(object o) { return o == null ? "" : Convert.ToString(o).Trim(); }

        static object Reg(RegistryHive hive, string path, string name)
        {
            using (var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64))
            using (var k = root.OpenSubKey(path))
                return k == null ? null : k.GetValue(name);
        }

        public static bool DcsIsRunning()
        {
            foreach (string n in new[] { "DCS", "DCS_server", "DCS_updater" })
            {
                var found = Process.GetProcessesByName(n);
                foreach (var p in found) p.Dispose();
                if (found.Length > 0) return true;
            }
            return false;
        }

        public PcInfo ScanPc(DcsInstall dcs)
        {
            var pc = new PcInfo();
            Try(T("Processeur"), () =>
            {
                foreach (var o in Wmi("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
                {
                    pc.CpuName = Regex.Replace(Text(o["Name"]), @"\s+", " ");
                    pc.Cores += Convert.ToInt32(o["NumberOfCores"]);
                    pc.Threads += Convert.ToInt32(o["NumberOfLogicalProcessors"]);
                }
            });
            Try(T("Mémoire vive"), () =>
            {
                foreach (var o in Wmi("SELECT Capacity, Speed, ConfiguredClockSpeed, SMBIOSMemoryType FROM Win32_PhysicalMemory"))
                {
                    pc.RamGb += Convert.ToUInt64(o["Capacity"]) / 1073741824.0;
                    pc.RamSticks++;
                    if (o["ConfiguredClockSpeed"] != null) pc.RamMhz = Convert.ToInt32(o["ConfiguredClockSpeed"]);
                    if (o["Speed"] != null) pc.RamRatedMhz = Convert.ToInt32(o["Speed"]);
                    int type = o["SMBIOSMemoryType"] == null ? 0 : Convert.ToInt32(o["SMBIOSMemoryType"]);
                    pc.RamType = type == 26 ? "DDR4" : type == 34 ? "DDR5" : type == 24 ? "DDR3" : "";
                }
            });
            Try(T("Fichier d'échange"), () =>
            {
                double mb = 0;
                foreach (var o in Wmi("SELECT AllocatedBaseSize FROM Win32_PageFileUsage")) mb += Convert.ToDouble(o["AllocatedBaseSize"]);
                pc.PagefileGb = mb / 1024;
            });
            Try(T("Écran"), () =>
            {
                foreach (var screen in Screen.AllScreens)
                {
                    var info = Native.Display(screen.DeviceName);
                    if (info == null) continue;
                    info.Primary = screen.Primary;
                    pc.Screens.Add(info);
                }
                if (pc.Screens.Count == 0) throw new InvalidOperationException();
                // Avec plusieurs écrans, retenir celui dont la définition est réglée dans DCS.
                double w = 0, h = 0;
                if (dcs != null)
                {
                    var o = LuaOptions.Load(dcs.OptionsPath);
                    LuaValue.TryNumber(o.Get("graphics.width"), out w);
                    LuaValue.TryNumber(o.Get("graphics.height"), out h);
                }
                var used = pc.Screens.Where(s => s.Width == w && s.Height == h).OrderByDescending(s => s.Hz).FirstOrDefault() ?? pc.Screens.FirstOrDefault(s => s.Primary) ?? pc.Screens[0];
                pc.ScreenWidth = used.Width; pc.ScreenHeight = used.Height; pc.RefreshHz = used.Hz; pc.MaxRefreshHz = used.MaxHz;
            });
            Try("OpenXR", () =>
            {
                const string xr = @"SOFTWARE\Khronos\OpenXR\1";
                string runtime = Text(Reg(RegistryHive.LocalMachine, xr, "ActiveRuntime"));
                if (runtime != "") pc.OpenXrRuntime = Path.GetFileNameWithoutExtension(runtime);
                using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (var k = root.OpenSubKey(xr + @"\ApiLayers\Implicit"))
                    if (k != null)
                        foreach (string file in k.GetValueNames())
                            if (Convert.ToInt32(k.GetValue(file)) == 0) pc.OpenXrLayers.Add(Path.GetFileNameWithoutExtension(file)); // 0 = couche active
            });
            Try("Windows", () =>
            {
                const string k = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
                int build;
                int.TryParse(Text(Reg(RegistryHive.LocalMachine, k, "CurrentBuild")), out build);
                if (build > 0) pc.Windows = "Windows " + (build >= 22000 ? "11 " : "10 ") + Text(Reg(RegistryHive.LocalMachine, k, "DisplayVersion")) + " (" + build + ")";
            });
            Try(T("Batterie"), () =>
            {
                var s = SystemInformation.PowerStatus;
                pc.IsLaptop = (s.BatteryChargeStatus & (BatteryChargeStatus.NoSystemBattery | BatteryChargeStatus.Unknown)) == 0;
                pc.PowerSource = pc.IsLaptop && s.PowerLineStatus == PowerLineStatus.Offline ? "battery" : "ac";
            });
            Try(T("Carte graphique"), () => Gpu(pc, dcs));
            Try(T("Mode d'alimentation"), () => Power(pc));
            Try(T("Intégrité de la mémoire"), () =>
            {
                object v = Reg(RegistryHive.LocalMachine, @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled");
                if (v != null) pc.MemoryIntegrity = Convert.ToInt32(v) == 1;
            });
            Try(T("Logiciels ouverts"), () =>
            {
                var known = new Dictionary<string, string>
                {
                    {"MSIAfterburner","MSI Afterburner"},{"RTSS","RivaTuner"},{"Dragon Center","MSI Dragon Center"},{"MSI Center","MSI Center"},
                    {"OneDrive","OneDrive"},{"GoogleDriveFS","Google Drive"},{"Dropbox","Dropbox"},{"Overwolf","Overwolf"},{"obs64","OBS"}
                };
                foreach (var p in Process.GetProcesses())
                    using (p)
                    {
                        string label;
                        if (known.TryGetValue(p.ProcessName, out label) && !pc.OverlayApps.Contains(label)) pc.OverlayApps.Add(label);
                    }
            });
            return pc;
        }

        sealed class Adapter { public string Name, Driver, Date; public double Vram; }

        void Gpu(PcInfo pc, DcsInstall dcs)
        {
            var found = new List<Adapter>();
            using (var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var cls = root.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
            {
                if (cls == null) throw new InvalidOperationException();
                foreach (string sub in cls.GetSubKeyNames().Where(n => Regex.IsMatch(n, @"^\d{4}$")))
                    using (var k = cls.OpenSubKey(sub))
                    {
                        object mem = k.GetValue("HardwareInformation.qwMemorySize");
                        string name = Text(k.GetValue("DriverDesc"));
                        if (mem == null || name == "") continue; // carte virtuelle ou retirée
                        found.Add(new Adapter { Name = name, Vram = Convert.ToDouble(mem) / 1073741824.0, Driver = Text(k.GetValue("DriverVersion")), Date = Text(k.GetValue("DriverDate")) });
                    }
            }

            // La classe du registre garde les anciennes cartes : ne retenir que celles présentes.
            var present = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Try(T("Cartes graphiques présentes"), () => { foreach (var o in Wmi("SELECT Name FROM Win32_VideoController")) present.Add(Text(o["Name"])); });
            var live = found.Where(a => present.Contains(a.Name)).ToList();
            if (live.Count > 0) found = live;
            if (found.Count == 0) throw new InvalidOperationException();

            string used = dcs == null ? null : LogGpu(dcs);
            var pick = found.FirstOrDefault(a => a.Name == used) ?? found.OrderByDescending(a => a.Vram).First();
            pc.GpuName = pick.Name; pc.VramGb = pick.Vram; pc.GpuDriver = pick.Driver; pc.GpuDriverDate = pick.Date;

            Try(T("Resizable BAR"), () => pc.ResizableBar = LargeBar(pick));

            if (pc.IsLaptop && found.Select(a => a.Name).Distinct().Count() > 1 && dcs != null && dcs.InstallDir != null)
            {
                string pref = Text(Reg(RegistryHive.CurrentUser, @"Software\Microsoft\DirectX\UserGpuPreferences", Exe(dcs.InstallDir)));
                pc.GpuPreferenceHigh = pref.Contains("GpuPreference=2");
            }
        }

        /// <summary>Sans Resizable BAR, la plus grande fenêtre mémoire de la carte est limitée à 256 Mo. Null si illisible.</summary>
        static bool? LargeBar(Adapter card)
        {
            if (card.Vram < 2) return null;
            string id = null;
            foreach (var o in Wmi("SELECT Name, PNPDeviceID FROM Win32_VideoController"))
                if (Text(o["Name"]) == card.Name) id = Text(o["PNPDeviceID"]);
            if (string.IsNullOrEmpty(id)) return null;
            ulong largest = 0;
            foreach (var o in Wmi("ASSOCIATORS OF {Win32_PnPEntity.DeviceID='" + id.Replace(@"\", @"\\") + "'} WHERE ResultClass = Win32_DeviceMemoryAddress"))
                largest = Math.Max(largest, Convert.ToUInt64(o["EndingAddress"]) - Convert.ToUInt64(o["StartingAddress"]) + 1);
            return largest == 0 ? (bool?)null : largest > 268435456;
        }

        static void Power(PcInfo pc)
        {
            Guid scheme = Native.ActiveScheme(), overlay = Guid.Empty;
            try { overlay = Native.Overlay(); } catch (EntryPointNotFoundException) { }
            if (scheme == new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c")) { pc.PowerMode = T("Performances élevées"); pc.PowerModeIsBest = true; }
            else if (scheme == new Guid("e9a42b02-d5df-448d-aa00-03f14749eb61")) { pc.PowerMode = T("Performances optimales"); pc.PowerModeIsBest = true; }
            else if (scheme == new Guid("a1841308-3541-4fab-bc81-f71556f20b4a")) { pc.PowerMode = T("Économie d'énergie"); pc.PowerModeIsBest = false; }
            else if (scheme == new Guid("381b4222-f694-41f0-9685-ff5bb260df2e"))
            {
                pc.PowerModeIsBest = overlay == new Guid("ded574b5-45a0-4f42-8737-46345c09c238");
                pc.PowerMode = pc.PowerModeIsBest == true ? T("Meilleures performances") : T("Équilibré");
            }
            // Mode du fabricant ou personnalisé : ne rien conclure.
        }

        // ---------------------------------------------------------------- DCS

        public static string Exe(string install)
        {
            string bin = Path.Combine(install, "bin", "DCS.exe"), mt = Path.Combine(install, "bin-mt", "DCS.exe");
            return File.Exists(bin) || !File.Exists(mt) ? bin : mt;
        }

        static bool IsInstall(string dir) { return !string.IsNullOrEmpty(dir) && File.Exists(OptionsSchema.PathIn(dir)); }

        public List<DcsInstall> FindDcs()
        {
            var result = new List<DcsInstall>();
            string saved = null;
            Try(T("Dossier Parties enregistrées"), () => saved = Native.SavedGames());
            if (saved == null) saved = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Saved Games");
            if (!Directory.Exists(saved)) return result;
            var installs = InstallDirs();
            foreach (string dir in Directory.GetDirectories(saved, "DCS*"))
            {
                var d = new DcsInstall { ConfigDir = dir };
                if (!File.Exists(d.OptionsPath)) continue;
                string fromLog = LogInstall(d);
                d.InstallDir = IsInstall(fromLog) ? fromLog : installs.FirstOrDefault();
                Try(T("Installation DCS {0}", d), () => Inspect(d));
                result.Add(d);
            }
            // Le profil utilisé le plus récemment en premier.
            return result.OrderByDescending(d => File.GetLastWriteTimeUtc(File.Exists(Log(d)) ? Log(d) : d.OptionsPath)).ToList();
        }

        List<string> InstallDirs()
        {
            var dirs = new List<string>();
            Try(T("Registre DCS"), () =>
            {
                foreach (string n in new[] { "DCS World", "DCS World OpenBeta" })
                    dirs.Add(Text(Reg(RegistryHive.CurrentUser, @"Software\Eagle Dynamics\" + n, "Path")));
            });
            Try(T("Bibliothèques Steam"), () =>
            {
                string steam = Text(Reg(RegistryHive.CurrentUser, @"Software\Valve\Steam", "SteamPath"));
                if (steam == "") return;
                string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                var libs = new List<string> { steam };
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\"")) libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
                foreach (string l in libs) dirs.Add(Path.Combine(l, "steamapps", "common", "DCSWorld"));
            });
            return dirs.Where(IsInstall).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        static string Log(DcsInstall d) { return Path.Combine(d.ConfigDir, "Logs", "dcs.log"); }

        /// <summary>Début du journal, lisible même si DCS l'écrit encore.</summary>
        static string LogHead(DcsInstall d)
        {
            if (!File.Exists(Log(d))) return "";
            using (var s = new FileStream(Log(d), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(s))
            {
                var buffer = new char[300000];
                return new string(buffer, 0, r.ReadBlock(buffer, 0, buffer.Length));
            }
        }

        static string LogGpu(DcsInstall d)
        {
            Match m = Regex.Match(LogHead(d), "gDescription: \"([^\"]+)\"");
            return m.Success ? m.Groups[1].Value.Trim() : null;
        }

        string LogInstall(DcsInstall d)
        {
            string dir = null;
            Try(T("Journal DCS"), () =>
            {
                Match m = Regex.Match(LogHead(d), "Command line: \"([^\"]+?)[\\\\/]bin(-mt)?[\\\\/]+DCS\\.exe\"", RegexOptions.IgnoreCase);
                if (m.Success) dir = m.Groups[1].Value.Replace('/', '\\');
            });
            return dir;
        }

        void Inspect(DcsInstall d)
        {
            Try("autoexec.cfg", () =>
            {
                string auto = Path.Combine(d.ConfigDir, "Config", "autoexec.cfg");
                if (File.Exists(auto))
                    foreach (string line in File.ReadAllLines(auto))
                    {
                        Match m = Regex.Match(line, @"^\s*options\.graphics\.(\w+)\s*=");
                        if (m.Success) d.AutoexecOverrides.Add(m.Groups[1].Value);
                    }
            });
            Try("Scripts", () =>
            {
                string scripts = Path.Combine(d.ConfigDir, "Scripts"), hooks = Path.Combine(scripts, "Hooks"), export = Path.Combine(scripts, "Export.lua");
                if (Directory.Exists(hooks))
                {
                    var files = Directory.GetFiles(hooks, "*.lua").Select(Path.GetFileName).ToList();
                    d.Hooks = files.Count;
                    d.GunnerScripts = files.Any(f => f.Equals("gunner_export_hook.lua", StringComparison.OrdinalIgnoreCase) || f.Equals("UH60GunnerExport.lua", StringComparison.OrdinalIgnoreCase));
                }
                if (File.Exists(export))
foreach (string line in File.ReadAllLines(export).Where(l => !l.TrimStart().StartsWith("--")))
                    {
                        Match m = Regex.Match(line, @"Scripts[\\/]+(?:[\w \-]+[\\/]+)*([\w \-]+)\.lua\b", RegexOptions.IgnoreCase);
                        if (m.Success && !d.ExportScripts.Contains(m.Groups[1].Value)) d.ExportScripts.Add(m.Groups[1].Value);
                    }
                string mods = Path.Combine(d.ConfigDir, "Mods", "aircraft");
                if (Directory.Exists(mods)) d.UserMods = Directory.GetDirectories(mods).Length;
            });
            if (d.InstallDir == null) return;

            string exe = Exe(d.InstallDir);
            Try(T("Version de DCS"), () =>
            {
                string cfg = Path.Combine(d.InstallDir, "autoupdate.cfg");
                Match m = File.Exists(cfg) ? Regex.Match(File.ReadAllText(cfg), "\"version\"\\s*:\\s*\"([\\d.]+)\"") : Match.Empty;
                d.Version = m.Success ? m.Groups[1].Value : Text(FileVersionInfo.GetVersionInfo(exe).FileVersion);
            });
            Try(T("Compatibilité de DCS.exe"), () =>
            {
                foreach (var hive in new[] { RegistryHive.CurrentUser, RegistryHive.LocalMachine })
                {
                    string flags = Text(Reg(hive, @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers", exe));
                    d.RunAsAdmin |= flags.Contains("RUNASADMIN");
                    d.FullscreenOptimizationsDisabled |= flags.Contains("DISABLEDXMAXIMIZEDWINDOWEDMODE");
                }
            });
            Try(T("Cache de shaders"), () =>
            {
                long size = 0;
                DateTime oldest = DateTime.MaxValue;
                foreach (string name in Applier.CacheFolders)
                {
                    var dir = new DirectoryInfo(Path.Combine(d.ConfigDir, name));
                    if (!dir.Exists) continue;
                    foreach (var f in dir.EnumerateFiles("*", SearchOption.AllDirectories))
                    {
                        size += f.Length;
                        if (f.LastWriteTimeUtc < oldest) oldest = f.LastWriteTimeUtc;
                    }
                }
                d.ShaderCacheMb = size / 1048576.0;
                d.ShaderCacheOlderThanGame = size > 0 && oldest < File.GetLastWriteTimeUtc(exe);
            });
            Try(T("Disque de DCS"), () => Drive(d));
        }

        static void Drive(DcsInstall d)
        {
            string root = Path.GetPathRoot(Path.GetFullPath(d.InstallDir));
            d.FreeGb = new DriveInfo(root).AvailableFreeSpace / 1073741824.0;
            int letter = char.ToUpperInvariant(root[0]);
            string disk = null;
            foreach (var o in Wmi("SELECT DiskNumber, DriveLetter FROM MSFT_Partition", @"root\Microsoft\Windows\Storage"))
                if (o["DriveLetter"] != null && Convert.ToInt32(o["DriveLetter"]) == letter) disk = Text(o["DiskNumber"]);
            if (disk == null) return;
            foreach (var o in Wmi("SELECT DeviceId, MediaType FROM MSFT_PhysicalDisk", @"root\Microsoft\Windows\Storage"))
                if (Text(o["DeviceId"]) == disk)
                {
                    int media = Convert.ToInt32(o["MediaType"]);
                    d.DriveKind = media == 3 ? "HDD" : media == 4 ? "SSD" : "";
                }
        }
    }
}
