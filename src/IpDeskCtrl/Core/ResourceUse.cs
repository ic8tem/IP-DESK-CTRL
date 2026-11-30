using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace IpDeskCtrl.Core
{
    /// <summary>
    /// Processore e memoria usati dal programma, per il registro (una riga al minuto): processore in % di tutto
    /// il PC dall'ultima misura, memoria occupata (working set) e memoria gestita da .NET. A parte si contano
    /// gli altri processi del programma (su Windows il processo di supporto che cattura lo schermo nella sessione
    /// dell'utente) e ffmpeg, che codifica il video: sono loro a fare la maggior parte del lavoro.
    /// </summary>
    public static class ResourceUse
    {
        private static long _lastAt;
        // pid → tempo di processore alla misura precedente (questo processo, i suoi gemelli e ffmpeg)
        private static Dictionary<int, TimeSpan> _last = new();
        private static readonly object Lock = new();

        public static string Sample()
        {
            try
            {
                using var me = Process.GetCurrentProcess();
                long now = Stopwatch.GetTimestamp();
                var cur = new Dictionary<int, TimeSpan>();
                TimeSpan dMe = TimeSpan.Zero, dOther = TimeSpan.Zero, dFf = TimeSpan.Zero;
                long otherMem = 0, ffMem = 0;
                int others = 0;
                double wall;
                lock (Lock)
                {
                    wall = _lastAt == 0 ? 0 : (now - _lastAt) / (double)Stopwatch.Frequency;
                    TimeSpan Delta(int pid, TimeSpan t) { cur[pid] = t; return _last.TryGetValue(pid, out var was) && t >= was ? t - was : (wall > 0 && _last.Count > 0 ? t : TimeSpan.Zero); }
                    dMe = Delta(me.Id, me.TotalProcessorTime);
                    foreach (var p in Process.GetProcessesByName(me.ProcessName))
                        using (p)
                        {
                            if (p.Id == me.Id) continue;
                            try { dOther += Delta(p.Id, p.TotalProcessorTime); otherMem += p.WorkingSet64; others++; } catch { }
                        }
                    foreach (var p in Process.GetProcessesByName("ffmpeg"))
                        using (p) { try { dFf += Delta(p.Id, p.TotalProcessorTime); ffMem += p.WorkingSet64; } catch { } }
                    _last = cur; _lastAt = now;
                }
                double Pct(TimeSpan d) => wall > 0 ? d.TotalSeconds / wall / Environment.ProcessorCount * 100 : 0;
                double pMe = Pct(dMe), pOther = Pct(dOther), pFf = Pct(dFf);
                string s = $"processore {pMe + pOther + pFf:F1}% in tutto (questo processo {pMe:F1}%";
                if (others > 0) s += $", altri processi del programma {pOther:F1}%";
                if (ffMem > 0) s += $", ffmpeg {pFf:F1}%";
                s += $") · memoria {me.WorkingSet64 / 1048576} MB (gestita {GC.GetTotalMemory(false) / 1048576} MB)";
                if (others > 0) s += $" · altri processi {otherMem / 1048576} MB";
                if (ffMem > 0) s += $" · ffmpeg {ffMem / 1048576} MB";
                return s;
            }
            catch { return ""; }
        }
    }
}
