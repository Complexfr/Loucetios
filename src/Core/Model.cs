using System.Collections.Generic;

namespace Loucetios.Core
{
    public enum Profile { Performance, Balanced, Quality }
    public enum Usage { Screen, VR }
    public enum Impact { Low, Medium, High }
    public enum Severity { Ok, Info, Advice, Important }

    /// <summary>Résultat du scan. Une valeur nulle ou à 0 signifie « non détectée ».</summary>
    public sealed class PcInfo
    {
        public string CpuName = "";
        public int Cores, Threads;
        public string GpuName = "";
        public double VramGb;
        public bool IsLaptop;
        public double RamGb;
        public int RamSticks;
        public int RamMhz;
        public string RamType = "";
        public int ScreenWidth, ScreenHeight, RefreshHz, MaxRefreshHz;
        public string Windows = "";
        public string GpuDriver = "", GpuDriverDate = "";

        public string PowerSource = "", PowerMode = "";
        public bool? PowerModeIsBest;
        public bool? MemoryIntegrity;
        public bool? ResizableBar;
        public bool? GpuPreferenceHigh;
        public double PagefileGb = -1;
        public List<string> OverlayApps = new List<string>();
        public int RamRatedMhz;
        public string OpenXrRuntime = "";
        public List<string> OpenXrLayers = new List<string>();
        public List<ScreenInfo> Screens = new List<ScreenInfo>();
    }

    public sealed class ScreenInfo { public int Width, Height, Hz, MaxHz; public bool Primary; }

    public sealed class DcsInstall
    {
        public string InstallDir;
        public string ConfigDir;          // ...\Saved Games\DCS
        public string Version = "";
        public string DriveKind = "";     // SSD, HDD ou vide
        public double FreeGb = -1;
        public bool RunAsAdmin, FullscreenOptimizationsDisabled;
        public double ShaderCacheMb;
        public bool ShaderCacheOlderThanGame;
        public bool GunnerScripts;
        public List<string> ExportScripts = new List<string>();
        public int Hooks, UserMods;
        public List<string> AutoexecOverrides = new List<string>();

        public bool IsSteam { get { return InstallDir != null && InstallDir.IndexOf("steamapps", System.StringComparison.OrdinalIgnoreCase) >= 0; } }
        public string OptionsPath { get { return System.IO.Path.Combine(ConfigDir, "Config", "options.lua"); } }
        public string AutoexecPath { get { return Autoexec.PathIn(ConfigDir); } }
        public override string ToString() { return System.IO.Path.GetFileName(ConfigDir); }
    }

    public sealed class Recommendation
    {
        public string Key, Label, Current, Proposed, Reason;
        public Impact Impact;
        public bool Selected = true;
        public string CurrentText { get { return Labels.Value(Key, Current); } }
        public string ProposedText { get { return Labels.Value(Key, Proposed); } }
    }

    public sealed class Finding
    {
        public Severity Severity;
        public string Title, Detail;
        public string ActionLabel, ActionUri;
    }
}
