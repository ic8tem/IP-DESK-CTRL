using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace IpDeskCtrl.Screen
{
    /// <summary>
    /// (miglioria di Claude) Monitor virtuali con il driver open source «Virtual Display Driver» (MttVDD, licenza MIT,
    /// github.com/VirtualDrivers/Virtual-Display-Driver). Il numero di monitor sta in C:\VirtualDisplayDriver\vdd_settings.xml
    /// e si cambia con il comando «SETDISPLAYCOUNT n» sul canale \\.\pipe\MTTVirtualDisplayPipe: il driver aggiorna il file
    /// e si riavvia da solo. Solo Windows 10/11; serve il driver installato (dall'installatore di IP-DESK-CTRL o a parte).
    /// </summary>
    public static class VirtualDisplays
    {
        public const string PipeName = "MTTVirtualDisplayPipe";
        public const int Max = 8;
        private static string Settings => Path.Combine(Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\", "VirtualDisplayDriver", "vdd_settings.xml");

        /// <summary>Cartella con il driver portato dall'installatore di IP-DESK-CTRL (vdd\VirtualDisplayDriver\MttVDD.inf, nefconw.exe).</summary>
        private static string Bundle => Path.Combine(AppContext.BaseDirectory, "vdd");
        private static string Inf => Path.Combine(Bundle, "VirtualDisplayDriver", "MttVDD.inf");
        private static string NefCon => Path.Combine(Bundle, "nefconw.exe");
        private static bool Bundled => File.Exists(Inf) && File.Exists(NefCon);

        /// <summary>Monitor virtuali impostati; 0 = driver pronto ma nessun monitor; -1 = driver non presente o non raggiungibile.</summary>
        public static int Count()
        {
            if (!OperatingSystem.IsWindows()) return -1;
            try
            {
                if (!PipeExists()) return Bundled ? 0 : -1;
                if (!File.Exists(Settings)) return 1;
                var m = Regex.Match(File.ReadAllText(Settings), @"<monitors>\s*<count>\s*(\d+)\s*</count>", RegexOptions.IgnoreCase);
                return m.Success ? int.Parse(m.Groups[1].Value) : 1;
            }
            catch { return -1; }
        }

        private static bool PipeExists()
        {
            try { return File.Exists(@"\\.\pipe\" + PipeName) || Array.Exists(Directory.GetFiles(@"\\.\pipe\"), p => p.EndsWith(PipeName, StringComparison.OrdinalIgnoreCase)); }
            catch { return false; }
        }

        private static string Run(string exe, string args)
        {
            var psi = new System.Diagnostics.ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using var p = System.Diagnostics.Process.Start(psi)!;
            string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
            p.WaitForExit(60000);
            return p.ExitCode == 0 ? "" : $"{Path.GetFileName(exe)} ha risposto {p.ExitCode}: {o.Trim().Replace('\n', ' ')}";
        }

        /// <summary>Imposta il numero di monitor virtuali (0..8): "" se fatto, altrimenti il motivo.</summary>
        public static string SetCount(int n)
        {
            if (!OperatingSystem.IsWindows()) return "solo su Windows";
            n = Math.Clamp(n, 0, Max);
            try
            {
                bool present = PipeExists();
                if (n == 0)
                {
                    // nessun monitor virtuale: si toglie il dispositivo (il driver resta pronto per la prossima volta)
                    if (!present) return "";
                    return Run(Path.Combine(Environment.SystemDirectory, "pnputil.exe"), @"/remove-device /deviceid ""Root\MttVDD""");
                }
                if (!present)
                {
                    if (!Bundled) return "driver dei monitor virtuali non installato";
                    // primo monitor: si crea il dispositivo (con il numero voluto già nel file delle impostazioni)
                    string dir = Path.GetDirectoryName(Settings)!;
                    Directory.CreateDirectory(dir);
                    string src = Path.Combine(Bundle, "VirtualDisplayDriver", "vdd_settings.xml");
                    if (!File.Exists(Settings) && File.Exists(src)) File.Copy(src, Settings);
                    if (File.Exists(Settings))
                        File.WriteAllText(Settings, Regex.Replace(File.ReadAllText(Settings), @"(<monitors>\s*<count>)\s*\d+\s*(</count>)", "${1}" + n + "${2}", RegexOptions.IgnoreCase));
                    string why = Run(NefCon, $"install \"{Inf}\" \"Root\\MttVDD\"");
                    if (why.Length > 0 || n == 1) return why;
                    for (int i = 0; i < 15 && !PipeExists(); i++) Thread.Sleep(1000);   // il driver parte: poi il numero giusto
                    if (Count() == n) return "";
                }

                using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut);
                pipe.Connect(3000);
                byte[] cmd = Encoding.Unicode.GetBytes("SETDISPLAYCOUNT " + n);
                pipe.Write(cmd, 0, cmd.Length);
                pipe.Flush();
                Thread.Sleep(300);
                return "";
            }
            catch (TimeoutException) { return "il driver dei monitor virtuali non risponde"; }
            catch (UnauthorizedAccessException) { return "servono i diritti di amministratore (installa il servizio di IP-DESK-CTRL)"; }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
