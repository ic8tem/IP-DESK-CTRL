using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace IpDeskCtrl.Core
{
    /// <summary>
    /// (miglioria di Claude) Stampa remota nei due versi.
    /// Qua → là: il documento arriva come file e il PC remoto lo stampa con il programma associato (Windows, verbo «print»)
    /// o con CUPS (lp, macOS e Linux).
    /// Là → qua (solo Windows): sul PC remoto compare la stampante «IP-DESK-CTRL» (driver Microsoft Print to PDF su una
    /// porta che è un file); ogni stampa diventa un PDF che va al PC che comanda e lì si stampa.
    /// </summary>
    public static class Printing
    {
        public const string PrinterName = "IP-DESK-CTRL";

        /// <summary>Stampa un file con la stampante predefinita di questo PC. "" = mandato alla stampa, altrimenti il motivo.</summary>
        public static string Print(string path)
        {
            if (Platform.PrintFile != null) return Platform.PrintFile(path);
            try
            {
                if (OperatingSystem.IsWindows())
                {
                    var psi = new ProcessStartInfo(path) { UseShellExecute = true, Verb = "print", CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
                    try { Process.Start(psi); return ""; }
                    catch (System.ComponentModel.Win32Exception)
                    {
                        // nessun programma sa stampare questo tipo di file da solo: lo si apre, si stampa da lì
                        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                        return L.T("nessun programma stampa da solo questo tipo di file: l'ho aperto, stampalo da lì");
                    }
                }
                if (OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
                {
                    var psi = new ProcessStartInfo("lp") { RedirectStandardError = true, RedirectStandardOutput = true, UseShellExecute = false };
                    psi.ArgumentList.Add(path);
                    using var p = Process.Start(psi);
                    if (p == null) return L.T("stampa non disponibile (manca lp)");
                    string err = p.StandardError.ReadToEnd();
                    p.WaitForExit(30_000);
                    return p.ExitCode == 0 ? "" : (err.Trim().Length > 0 ? err.Trim() : L.T("la stampa non è partita"));
                }
                return L.T("stampa non disponibile su questo dispositivo");
            }
            catch (Exception ex) { return ex.Message; }
        }

        // ================================================================== stampante «IP-DESK-CTRL» (Windows)

        private static readonly object Lock = new();
        private static readonly List<Action<string>> _sinks = new();
        private static FileSystemWatcher? _watch;
        private static int _busy;

        private static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "IP-DESK-CTRL", "stampe");
        private static string PortFile => Path.Combine(Folder, "stampa.pdf");

        /// <summary>
        /// Una sessione vuole ricevere le stampe del PC remoto: alla prima si crea la stampante. "" = pronta.
        /// Il PDF di ogni stampa arriva a <paramref name="sink"/> (all'ultima sessione che l'ha chiesta).
        /// </summary>
        public static string Acquire(Action<string> sink)
        {
            if (!OperatingSystem.IsWindows()) return L.T("la stampante IP-DESK-CTRL c'è solo su Windows");
            lock (Lock)
            {
                _sinks.Add(sink);
                if (_sinks.Count > 1) return "";
            }
            string err = "";
            try
            {
                Directory.CreateDirectory(Folder);
                err = Ps($"$p='{Esc(PortFile)}'; if(-not (Get-PrinterPort -Name $p -ErrorAction SilentlyContinue)){{Add-PrinterPort -Name $p}}; " +
                         $"if(-not (Get-Printer -Name '{PrinterName}' -ErrorAction SilentlyContinue)){{Add-Printer -Name '{PrinterName}' -DriverName 'Microsoft Print To PDF' -PortName $p}}; " +
                         $"if(-not (Get-Printer -Name '{PrinterName}' -ErrorAction SilentlyContinue)){{exit 3}}");
                if (err.Length == 0)
                {
                    lock (Lock)
                    {
                        _watch ??= new FileSystemWatcher(Folder, "stampa.pdf") { NotifyFilter = NotifyFilters.Size | NotifyFilters.LastWrite | NotifyFilters.FileName };
                        _watch.Changed -= OnChanged; _watch.Created -= OnChanged;
                        _watch.Changed += OnChanged; _watch.Created += OnChanged;
                        _watch.EnableRaisingEvents = true;
                    }
                    SessionLog.Write("STAMPA stampante «IP-DESK-CTRL» pronta: le stampe vanno al PC che comanda");
                }
            }
            catch (Exception ex) { err = ex.Message; }
            if (err.Length > 0)
            {
                SessionLog.Write("STAMPA stampante «IP-DESK-CTRL» non creata: " + err);
                lock (Lock) _sinks.Remove(sink);
            }
            return err;
        }

        public static void Release(Action<string> sink)
        {
            if (!OperatingSystem.IsWindows()) return;
            lock (Lock)
            {
                if (!_sinks.Remove(sink) || _sinks.Count > 0) return;
                if (_watch != null) { _watch.EnableRaisingEvents = false; _watch.Dispose(); _watch = null; }
            }
            // la stampante sparisce con l'ultima sessione: le stampe non restano a metà strada
            _ = Task.Run(() =>
            {
                string err = Ps($"Remove-Printer -Name '{PrinterName}' -ErrorAction SilentlyContinue; Start-Sleep -Seconds 2; " +
                                $"Remove-PrinterPort -Name '{Esc(PortFile)}' -ErrorAction SilentlyContinue");
                SessionLog.Write("STAMPA stampante «IP-DESK-CTRL» tolta" + (err.Length > 0 ? ": " + err : ""));
            });
        }

        private static void OnChanged(object? s, FileSystemEventArgs e)
        {
            if (Interlocked.Exchange(ref _busy, 1) == 1) return;
            _ = Task.Run(async () =>
            {
                try
                {
                    // il driver scrive il PDF a pezzi: si aspetta che il file sia chiuso e non cresca più
                    long lastLen = -1;
                    for (int i = 0; i < 600; i++)
                    {
                        await Task.Delay(500);
                        long len;
                        try
                        {
                            using (var f = new FileStream(PortFile, FileMode.Open, FileAccess.Read, FileShare.None)) len = f.Length;
                        }
                        catch (IOException) { continue; }
                        catch (FileNotFoundException) { return; }
                        if (len > 0 && len == lastLen) break;
                        lastLen = len;
                    }
                    string target = Path.Combine(Folder, $"stampa-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
                    File.Move(PortFile, target, true);
                    Action<string>? sink;
                    lock (Lock) sink = _sinks.LastOrDefault();
                    SessionLog.Write($"STAMPA arrivata ({new FileInfo(target).Length / 1024} kB): " + (sink != null ? "va al PC che comanda" : "nessuno la riceve"));
                    sink?.Invoke(target);
                }
                catch (Exception ex) { SessionLog.Write("STAMPA: " + ex.Message); }
                finally { Interlocked.Exchange(ref _busy, 0); }
            });
        }

        private static string Esc(string s) => s.Replace("'", "''");

        /// <summary>PowerShell nascosto: "" = fatto, altrimenti l'errore.</summary>
        private static string Ps(string script)
        {
            try
            {
                string enc = Convert.ToBase64String(Encoding.Unicode.GetBytes("$ErrorActionPreference='Stop'; " + script));
                var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + enc)
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
                using var p = Process.Start(psi);
                if (p == null) return "PowerShell non partito";
                var errTask = p.StandardError.ReadToEndAsync();
                p.StandardOutput.ReadToEnd();
                if (!p.WaitForExit(60_000)) { try { p.Kill(); } catch { } return "PowerShell non risponde"; }
                string err = errTask.Result.Trim();
                if (p.ExitCode == 0) return "";
                if (p.ExitCode == 3) return L.T("la stampante non si crea (serve il servizio di Windows o i diritti di amministratore)");
                return err.Length > 0 ? err.Split('\n')[0].Trim() : "codice " + p.ExitCode;
            }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
