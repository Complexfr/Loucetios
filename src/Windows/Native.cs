using System;
using System.Runtime.InteropServices;

namespace Loucetios.Windows
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern bool EnumDisplaySettingsW(string device, int mode, ref DEVMODE dm);
        [DllImport("powrprof.dll")] static extern uint PowerGetEffectiveOverlayScheme(out Guid scheme);
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        [DllImport("shell32.dll")] static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out IntPtr path);

        /// <summary>Définition et fréquence actuelles d'un écran, et fréquence maximale à cette définition.</summary>
        public static Loucetios.Core.ScreenInfo Display(string device)
        {
            var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
            if (!EnumDisplaySettingsW(device, -1, ref dm)) return null;
            var s = new Loucetios.Core.ScreenInfo { Width = dm.dmPelsWidth, Height = dm.dmPelsHeight, Hz = dm.dmDisplayFrequency, MaxHz = dm.dmDisplayFrequency };
            for (int i = 0; EnumDisplaySettingsW(device, i, ref dm); i++)
                if (dm.dmPelsWidth == s.Width && dm.dmPelsHeight == s.Height) s.MaxHz = Math.Max(s.MaxHz, dm.dmDisplayFrequency);
            return s;
        }

        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);

        /// <summary>Empêche la mise en veille du PC et de l'écran tant que le fil appelant ne l'a pas de nouveau permise.</summary>
        public static void StayAwake(bool on) { SetThreadExecutionState(on ? 0x80000003 : 0x80000000); }

        public static Guid ActiveScheme()
        {
            IntPtr p;
            if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return Guid.Empty;
            try { return (Guid)Marshal.PtrToStructure(p, typeof(Guid)); } finally { LocalFree(p); }
        }

        public static Guid Overlay() { Guid g; return PowerGetEffectiveOverlayScheme(out g) == 0 ? g : Guid.Empty; }

        [DllImport("powrprof.dll")] static extern uint PowerSetActiveOverlayScheme(Guid scheme);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, [MarshalAs(UnmanagedType.LPStruct)] Guid scheme);

        public static void SetOverlay(Guid g) { uint e = PowerSetActiveOverlayScheme(g); if (e != 0) throw new System.ComponentModel.Win32Exception((int)e); }
        public static void SetScheme(Guid g) { uint e = PowerSetActiveScheme(IntPtr.Zero, g); if (e != 0) throw new System.ComponentModel.Win32Exception((int)e); }

        public static string SavedGames()
        {
            IntPtr p;
            if (SHGetKnownFolderPath(new Guid("4C5C32FF-BB9D-43b0-B5B4-2D72E54EAAA4"), 0, IntPtr.Zero, out p) != 0) return null;
            try { return Marshal.PtrToStringUni(p); } finally { Marshal.FreeCoTaskMem(p); }
        }
    }
}
