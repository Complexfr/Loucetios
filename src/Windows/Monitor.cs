using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Loucetios.Core;

namespace Loucetios.Windows
{
    /// <summary>
    /// Relève la charge du PC pendant que DCS tourne, avec les compteurs de performances de Windows.
    /// Ne lit jamais la mémoire de DCS et ne s'y accroche pas.
    /// </summary>
    public sealed class Monitor : IDisposable
    {
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhOpenQueryW(string source, IntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr query, string path, IntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref int size, out int count, IntPtr buffer);
        [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr query);

        [StructLayout(LayoutKind.Sequential)] struct Value { public uint Status; public double Number; }
        [StructLayout(LayoutKind.Sequential)] struct Item { public IntPtr Name; public Value Value; }

        [StructLayout(LayoutKind.Sequential)] struct Luid { public uint Low; public int High; }
        [StructLayout(LayoutKind.Sequential)] struct AdapterInfo { public uint Handle; public Luid Luid; public uint Sources; public int Precise; }
        [StructLayout(LayoutKind.Sequential)] struct EnumAdapters { public uint Count; public IntPtr Adapters; }
        [StructLayout(LayoutKind.Sequential)] struct QueryInfo { public uint Handle; public int Type; public IntPtr Data; public uint Size; }
        [StructLayout(LayoutKind.Sequential)] struct CloseInfo { public uint Handle; }
        [StructLayout(LayoutKind.Sequential)]
        struct PerfData
        {
            public uint Index;
            public ulong MemoryFrequency, MaxMemoryFrequency, MaxMemoryFrequencyOc, MemoryBandwidth, PcieBandwidth;
            public uint FanRpm, Power, Temperature; // température en dixièmes de degré
            public byte PowerState;
        }
        [DllImport("gdi32.dll")] static extern int D3DKMTEnumAdapters2(ref EnumAdapters e);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref QueryInfo q);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref CloseInfo c);

        const uint FormatDouble = 0x200, MoreData = 0x800007D2;
        const int AdapterPerfData = 62;

        readonly string _dir;
        readonly Timer _timer;
        readonly object _lock = new object();
        IntPtr _query, _engines, _memory, _free;
        string _file;
        TimeSpan _lastCpu;
        int _lastThread;
        DateTime _lastTime;
        bool _busy;

        public Sample Last { get; private set; }

        public Monitor(string dir)
        {
            _dir = dir;
            _timer = new Timer(_ => Tick(), null, 0, 2000);
        }

        void Tick()
        {
            lock (_lock) { if (_busy) return; _busy = true; }
            try
            {
                Process dcs = null;
                foreach (var p in Process.GetProcessesByName("DCS"))
                    if (dcs == null || p.WorkingSet64 > dcs.WorkingSet64) { if (dcs != null) dcs.Dispose(); dcs = p; } else p.Dispose();
                if (dcs == null) { Stop(); return; }
                using (dcs) Read(dcs);
            }
            catch (Exception) { /* DCS vient de se fermer, ou un compteur manque : la mesure suivante réessaie */ }
            finally { lock (_lock) _busy = false; }
        }

        void Stop()
        {
            Last = null; _file = null; _lastThread = 0;
            if (_query != IntPtr.Zero) { PdhCloseQuery(_query); _query = IntPtr.Zero; }
        }

        void Read(Process dcs)
        {
            if (_query == IntPtr.Zero)
            {
                if (PdhOpenQueryW(null, IntPtr.Zero, out _query) != 0) { _query = IntPtr.Zero; return; }
                PdhAddEnglishCounterW(_query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out _engines);
                PdhAddEnglishCounterW(_query, @"\GPU Adapter Memory(*)\Dedicated Usage", IntPtr.Zero, out _memory);
                PdhAddEnglishCounterW(_query, @"\Memory\Available MBytes", IntPtr.Zero, out _free);
                PdhCollectQueryData(_query); // un taux demande deux relevés
                return;
            }
            PdhCollectQueryData(_query);
            var s = new Sample { Time = DateTime.Now, DcsRamMb = dcs.WorkingSet64 / 1048576.0 };

            // La carte utilisée par DCS est celle où il occupe le plus un moteur 3D.
            var engines = Values(_engines).Where(v => v.Key.EndsWith("engtype_3D", StringComparison.Ordinal)).ToList();
            var mine = engines.Where(v => v.Key.StartsWith("pid_" + dcs.Id + "_", StringComparison.Ordinal)).OrderByDescending(v => v.Value).ToList();
            if (mine.Count > 0)
            {
                string engine = mine[0].Key.Substring(mine[0].Key.IndexOf("_luid_", StringComparison.Ordinal));
                s.Gpu = Math.Min(100, engines.Where(v => v.Key.EndsWith(engine, StringComparison.Ordinal)).Sum(v => v.Value));
                string card = engine.Substring(1, engine.IndexOf("_phys", StringComparison.Ordinal) - 1);
                var memory = Values(_memory).Where(v => v.Key.StartsWith(card, StringComparison.OrdinalIgnoreCase)).ToList();
                if (memory.Count > 0) s.VramMb = memory.Sum(v => v.Value) / 1048576;
                s.GpuTemp = Temperature(card);
            }
            var free = Values(_free);
            if (free.Count > 0) s.FreeRamMb = free[0].Value;
            s.MainThread = BusiestThread(dcs);

            Last = s;
            if (_file == null) { Directory.CreateDirectory(_dir); _file = Path.Combine(_dir, "suivi-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".tsv"); }
            File.AppendAllText(_file, s.ToLine() + "\n", new UTF8Encoding(false));
        }

        /// <summary>Part d'un cœur utilisée par le fil le plus chargé de DCS, en %.</summary>
        double BusiestThread(Process dcs)
        {
            ProcessThread top = null;
            foreach (ProcessThread t in dcs.Threads)
            {
                try { if (top == null || t.TotalProcessorTime > top.TotalProcessorTime) top = t; } catch (Exception) { }
            }
            if (top == null) return -1;
            TimeSpan cpu = top.TotalProcessorTime;
            DateTime now = DateTime.UtcNow;
            double load = _lastThread == top.Id ? 100 * (cpu - _lastCpu).TotalSeconds / Math.Max(0.1, (now - _lastTime).TotalSeconds) : -1;
            _lastThread = top.Id; _lastCpu = cpu; _lastTime = now;
            return load < 0 ? -1 : Math.Min(100, load);
        }

        static List<KeyValuePair<string, double>> Values(IntPtr counter)
        {
            var list = new List<KeyValuePair<string, double>>();
            int size = 0, count;
            if (counter == IntPtr.Zero || PdhGetFormattedCounterArrayW(counter, FormatDouble, ref size, out count, IntPtr.Zero) != MoreData || size == 0) return list;
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                if (PdhGetFormattedCounterArrayW(counter, FormatDouble, ref size, out count, buffer) != 0) return list;
                int step = Marshal.SizeOf(typeof(Item));
                for (int i = 0; i < count; i++)
                {
                    var item = (Item)Marshal.PtrToStructure(new IntPtr(buffer.ToInt64() + i * step), typeof(Item));
                    if (item.Value.Status <= 1) list.Add(new KeyValuePair<string, double>(Marshal.PtrToStringUni(item.Name), item.Value.Number));
                }
            }
            finally { Marshal.FreeHGlobal(buffer); }
            return list;
        }

        /// <summary>Température lue comme le fait le Gestionnaire des tâches. -1 si le pilote ne la donne pas.</summary>
        static double Temperature(string card)
        {
            var e = new EnumAdapters();
            if (D3DKMTEnumAdapters2(ref e) != 0 || e.Count == 0) return -1;
            int step = Marshal.SizeOf(typeof(AdapterInfo)), size = Marshal.SizeOf(typeof(PerfData));
            IntPtr list = Marshal.AllocHGlobal((int)e.Count * step), data = Marshal.AllocHGlobal(size);
            double result = -1;
            try
            {
                e.Adapters = list;
                if (D3DKMTEnumAdapters2(ref e) != 0) return -1;
                for (int i = 0; i < e.Count; i++)
                {
                    var a = (AdapterInfo)Marshal.PtrToStructure(new IntPtr(list.ToInt64() + i * step), typeof(AdapterInfo));
                    if (string.Equals(card, "luid_0x" + a.Luid.High.ToString("X8") + "_0x" + a.Luid.Low.ToString("X8"), StringComparison.OrdinalIgnoreCase))
                    {
                        Marshal.StructureToPtr(new PerfData(), data, false);
                        var q = new QueryInfo { Handle = a.Handle, Type = AdapterPerfData, Data = data, Size = (uint)size };
                        if (D3DKMTQueryAdapterInfo(ref q) == 0)
                        {
                            double t = ((PerfData)Marshal.PtrToStructure(data, typeof(PerfData))).Temperature / 10.0;
                            if (t > 0 && t < 150) result = t;
                        }
                    }
                    var c = new CloseInfo { Handle = a.Handle };
                    D3DKMTCloseAdapter(ref c);
                }
            }
            finally { Marshal.FreeHGlobal(list); Marshal.FreeHGlobal(data); }
            return result;
        }

        public void Dispose()
        {
            using (var done = new ManualResetEvent(false)) if (_timer.Dispose(done)) done.WaitOne(3000);
            Stop();
        }
    }
}
