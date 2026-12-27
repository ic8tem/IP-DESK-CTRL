using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IpDeskCtrl.Core;
using IpDeskCtrl.Screen;

namespace IpDeskCtrl.Desktop
{
    /// <summary>
    /// Servizio di Windows «IPDeskCtrl» (LocalSystem), installato dal setup se l'utente lo sceglie.
    /// Tiene la rete del PC (vedi <see cref="ServiceNet"/>: numero, porta, MQTT, collegamenti in arrivo, anche
    /// prima dell'accesso) e risponde sulla pipe locale al programma IP-DESK-CTRL degli utenti:
    ///   HELPER     → avvia il processo di supporto come SYSTEM nella sessione di chi chiede (vede UAC e blocco);
    ///   SAS        → Ctrl+Alt+Canc (SendSAS, permesso solo ai servizi);
    ///   IDENTITY   → chiave PUBBLICA del PC («NEED» se il servizio non ne ha ancora una); SETKEY → la riceve
    ///                (una volta sola); SIGN → firma per conto del programma (la chiave privata non esce mai);
    ///   ATTACH     → collegamento permanente del programma: domande di consenso, sessioni in arrivo;
    ///   REBOOT     → riavvio del PC (chiesto da un visore autorizzato).
    /// Accetta solo richieste dallo stesso eseguibile installato.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public sealed class WinService : ServiceBase
    {
        private readonly CancellationTokenSource _cts = new();

        public WinService() { ServiceName = WinHelper.ServiceName; CanStop = true; CanShutdown = true; }

        public static void RunAsService()
        {
            Platform.DataFolder = DataPaths.ServiceFolder() ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "IP-DESK-CTRL");
            DataPaths.Migrate(service: true);       // ProgramData → cartella del programma
            Run(new WinService());
        }

        protected override void OnStart(string[] args)
        {
            SessionLog.Write($"SERVIZIO avviato ({AppVersion.Text})");
            string? previous = TakeRunMarker();          // (miglioria di Claude) la volta scorsa si è fermato regolarmente?
            _ = Task.Run(LogLastCrash);
            if (previous != null) _ = Task.Run(() => LogUncleanStop(previous));
            _ = Task.Run(() =>
            {
                try { ServiceNet.Start(_cts.Token); }
                catch (Exception ex) { ErrorLog.Write("Servizio, avvio della rete: " + ex); }
            });
            new Thread(() => Loop(_cts.Token)) { IsBackground = true, Name = "pipe del servizio" }.Start();
            _ = Task.Run(AfterUpdate);
        }

        private static string MarkerPath => Path.Combine(Platform.DataFolder ?? AppSettings.Folder, "aggiornamento.marker");

        /// <summary>
        /// Aggiornamento fatto dal servizio: il nuovo servizio riapre IP-DESK-CTRL nella sessione dell'utente che
        /// l'aveva chiesto (con --dopo-aggiornamento, così riprende i collegamenti).
        /// </summary>
        private void AfterUpdate()
        {
            try
            {
                if (!File.Exists(MarkerPath)) return;
                var p = File.ReadAllText(MarkerPath).Split('|');
                File.Delete(MarkerPath);
                if (p.Length < 2 || !uint.TryParse(p[0], out uint session) || !long.TryParse(p[1], out long ticks)) return;
                if (DateTime.UtcNow.Ticks - ticks > TimeSpan.FromMinutes(15).Ticks) return;
                Thread.Sleep(3000);
                string exe = Environment.ProcessPath!;
                Launch.AsUserInSession(session, $"\"{exe}\" {Updater.AfterUpdateArg}");
                SessionLog.Write($"SERVIZIO aggiornato a {AppVersion.Text}: IP-DESK-CTRL riaperto nella sessione {session}");
            }
            catch (Exception ex) { ErrorLog.Write("Servizio, riapertura dopo l'aggiornamento: " + ex.Message); }
        }

        /// <summary>
        /// Installa un aggiornamento chiesto dal programma. Il file si copia nella cartella del servizio e si accetta
        /// solo se è un installatore della release di GitHub con la stessa impronta SHA-256 dichiarata da GitHub.
        /// </summary>
        private static string Update(string args, int pid)
        {
            int sp = args.IndexOf(' ');
            if (sp <= 0) return "ERR richiesta non valida";
            string sha = args[..sp].Trim().ToLowerInvariant(), file = args[(sp + 1)..].Trim();
            return Install(file, sha, SessionOf(pid));
        }

        /// <summary>
        /// Il visore di un altro PC ha chiesto di aggiornarsi: il servizio scarica da solo l'installatore da GitHub
        /// e lo avvia, anche se al PC non c'è nessuno. session = sessione dove riaprire il programma (o null).
        /// </summary>
        internal static async Task<string> SelfUpdateAsync(uint? session)
        {
            var rel = await UpdateCheck.LatestAsync(CancellationToken.None);
            if (rel == null || !UpdateCheck.IsNewer(rel.Version, AppVersion.Text)) return "ERR nessuna versione più nuova su GitHub";
            string want = Updater.AssetName(rel.Version, Updater.Kind.WindowsSetup);
            var asset = rel.Assets.FirstOrDefault(a => a.Name.Equals(want, StringComparison.OrdinalIgnoreCase));
            if (asset == null) return "ERR installatore " + want + " non trovato";
            SessionLog.Write($"SERVIZIO aggiornamento chiesto dall'altro PC: scarico la {rel.Version}");
            var (path, hex, err) = await Updater.DownloadAsync(asset, (_, _) => { }, CancellationToken.None);
            if (err.Length > 0) return "ERR " + err;
            return Install(path, hex, session);
        }

        private static string Install(string file, string sha, uint? session)
        {
            string name = Path.GetFileName(file);
            if (!name.StartsWith("IP-DESK-CTRL-", StringComparison.OrdinalIgnoreCase) || !name.EndsWith("-setup.exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(file))
                return "ERR file non valido";
            string dir = Path.Combine(Platform.DataFolder ?? AppSettings.Folder, "aggiornamento");
            Directory.CreateDirectory(dir);
            string copy = Path.Combine(dir, name);
            File.Copy(file, copy, true);
            string hex;
            using (var f = File.OpenRead(copy)) using (var h = System.Security.Cryptography.SHA256.Create()) hex = Convert.ToHexString(h.ComputeHash(f)).ToLowerInvariant();
            if (hex != sha) return "ERR impronta diversa";
            var rel = UpdateCheck.LatestAsync(CancellationToken.None).GetAwaiter().GetResult();
            var asset = rel?.Assets.FirstOrDefault(a => a.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (asset == null || !asset.Digest.Equals("sha256:" + hex, StringComparison.OrdinalIgnoreCase))
                return "ERR il file non è l'installatore pubblicato su GitHub";
            if (session != null) File.WriteAllText(MarkerPath, $"{session}|{DateTime.UtcNow.Ticks}");
            try { ServiceNet.PrepareUpdate(); Thread.Sleep(300); } catch { }
            Process.Start(new ProcessStartInfo(copy, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /AGGIORNA-SERVIZIO") { UseShellExecute = false, WorkingDirectory = dir });
            SessionLog.Write($"SERVIZIO aggiornamento a {rel!.Version} avviato ({name})");
            return "OK";
        }

        /// <summary>
        /// Se il servizio si è chiuso da solo, .NET o Windows lo scrivono nel Visualizzatore eventi (Applicazione), non
        /// nel nostro registro: all'avvio si cercano lì gli arresti di IP-DESK-CTRL degli ultimi 15 minuti e si
        /// copiano in sessioni.log come «ERRORE», così non serve aprire il Visualizzatore eventi.
        /// </summary>
        private static void LogLastCrash()
        {
            try
            {
                string q = "*[System[(Provider[@Name='.NET Runtime'] or Provider[@Name='Application Error']) and " +
                           "(Level=1 or Level=2) and TimeCreated[timediff(@SystemTime) <= 900000]]]";
                var psi = new System.Diagnostics.ProcessStartInfo("wevtutil.exe", $"qe Application /q:\"{q}\" /f:text /rd:true /c:6")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                using var p = System.Diagnostics.Process.Start(psi);
                if (p == null) return;
                string all = p.StandardOutput.ReadToEnd();
                p.WaitForExit(10_000);
                foreach (var ev in all.Split("Event[", StringSplitOptions.RemoveEmptyEntries))
                {
                    if (ev.IndexOf("IP-DESK-CTRL", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    string text = string.Join("\n", ev.Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).Take(40));
                    ErrorLog.Write("dal Visualizzatore eventi di Windows (arresto di IP-DESK-CTRL):\n" + text);
                }
            }
            catch { }
        }

        protected override void OnStop()
        {
            _cts.Cancel();
            DropRunMarker();
            SessionLog.Write("SERVIZIO fermato");
        }

        // ------------------------------------------------------------------ (miglioria di Claude) spegnimenti improvvisi

        private static string RunMarkerPath => Path.Combine(Platform.DataFolder ?? AppSettings.Folder, "servizio-acceso.marker");

        /// <summary>Segno «servizio acceso»: se all'avvio c'è ancora, la volta scorsa non si è fermato regolarmente.</summary>
        private static string? TakeRunMarker()
        {
            string? previous = null;
            try
            {
                if (File.Exists(RunMarkerPath)) previous = File.ReadAllText(RunMarkerPath).Trim();
                File.WriteAllText(RunMarkerPath, DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss") + "Z");
            }
            catch { }
            return previous;
        }

        private static void DropRunMarker() { try { File.Delete(RunMarkerPath); } catch { } }

        /// <summary>
        /// Il servizio non si era fermato (nessun «SERVIZIO fermato»): il PC si è spento di colpo, si è bloccato o ha
        /// avuto una schermata blu. Lo dice Windows nel registro Sistema (Kernel-Power 41, EventLog 6008, BugCheck 1001):
        /// lo si copia qui, così nel registro di IP-DESK-CTRL si vede subito cosa è successo (mini PC di IW2DNI, 27/12).
        /// </summary>
        private static void LogUncleanStop(string previousStart)
        {
            SessionLog.Write($"SERVIZIO la volta scorsa (acceso dal {previousStart}) non si è fermato regolarmente: il PC si è spento di colpo, si è bloccato o il servizio è stato chiuso");
            var checks = new (string provider, int id, string what)[]
            {
                ("Microsoft-Windows-Kernel-Power", 41, "riavvio senza spegnimento regolare (blocco, mancanza di corrente o tasto di accensione)"),
                ("EventLog", 6008, "spegnimento imprevisto"),
                ("Microsoft-Windows-WER-SystemErrorReporting", 1001, "schermata blu"),
            };
            bool any = false;
            foreach (var (provider, id, what) in checks)
            {
                try
                {
                    string q = $"*[System[Provider[@Name='{provider}'] and EventID={id} and TimeCreated[timediff(@SystemTime) <= 259200000]]]";
                    var psi = new ProcessStartInfo("wevtutil.exe", $"qe System /q:\"{q}\" /f:text /rd:true /c:1")
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true };
                    using var p = Process.Start(psi);
                    if (p == null) continue;
                    string ev = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(10_000);
                    if (ev.Trim().Length == 0) continue;
                    var lines = ev.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
                    var date = System.Text.RegularExpressions.Regex.Match(ev, @"\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}");
                    int d = lines.FindIndex(l => l.StartsWith("Description", StringComparison.OrdinalIgnoreCase));
                    var desc = d >= 0 ? lines.Skip(d + 1) : lines.Skip(Math.Max(0, lines.Count - 3));
                    string text = string.Join(" ", desc);
                    if (text.Length > 300) text = text[..300] + "…";
                    SessionLog.Write($"SERVIZIO Windows segnala {what} ({provider} {id}{(date.Success ? ", " + date.Value.Replace('T', ' ') : "")}): {text}");
                    any = true;
                }
                catch { }
            }
            if (!any) SessionLog.Write("SERVIZIO nel registro di Windows non c'è un blocco né una schermata blu degli ultimi 3 giorni: forse il servizio è stato chiuso a mano o da un altro programma");
        }

        /// <summary>
        /// Spegnimento o riavvio del PC: Windows non chiama OnStop, quindi prima nel registro c'era «SERVIZIO avviato»
        /// senza «fermato» e sembrava un arresto improvviso.
        /// </summary>
        protected override void OnShutdown()
        {
            // (miglioria di Claude) prima di chiudere si avvisa chi comanda: il suo visore aspetta e rientra da solo
            try { ServiceNet.PrepareShutdown(); Thread.Sleep(300); } catch { }
            _cts.Cancel();
            DropRunMarker();
            SessionLog.Write("SERVIZIO fermato: il PC si spegne o si riavvia");
        }

        private void Loop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                NamedPipeServerStream? server = null;
                try
                {
                    var ps = new PipeSecurity();
                    ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null), PipeAccessRights.ReadWrite, AccessControlType.Allow));
                    ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
                    server = NamedPipeServerStreamAcl.Create(WinHelper.ServicePipe, PipeDirection.InOut, 16, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 4096, 4096, ps);
                    server.WaitForConnectionAsync(ct).Wait(ct);
                    var s = server;
                    server = null;
                    _ = Task.Run(() => Serve(s));
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    ErrorLog.Write("Servizio, pipe: " + ex);
                    Thread.Sleep(1000);
                }
                finally { server?.Dispose(); }
            }
        }

        private static void Serve(NamedPipeServerStream s)
        {
            using (s)
            {
                try
                {
                    var r = new StreamReader(s, Encoding.UTF8);
                    var w = new StreamWriter(s, new UTF8Encoding(false)) { AutoFlush = true };
                    string req = (r.ReadLine() ?? "").Trim();
                    int pid = WinHelper.ClientPid(s);
                    if (!WinHelper.SameExecutable(pid))
                    {
                        SessionLog.Write($"SERVIZIO richiesta «{(req.Length > 20 ? req[..20] + "…" : req)}» rifiutata: il processo {pid} non è IP-DESK-CTRL");
                        w.WriteLine("ERR solo IP-DESK-CTRL può usare il servizio");
                        return;
                    }
                    switch (req)
                    {
                        case "HELPER":
                        {
                            string pipe = "IP-DESK-CTRL-aiuto-" + Guid.NewGuid().ToString("N");
                            string sid = UserSid(pid);
                            uint session = SessionOf(pid);
                            string exe = Environment.ProcessPath!;
                            Launch.AsSystemInSession(session, $"\"{exe}\" --helper {pipe} {sid}");
                            SessionLog.Write($"SERVIZIO processo di supporto avviato nella sessione {session} per {sid}");
                            w.WriteLine("OK " + pipe);
                            break;
                        }
                        case "SAS":
                            SendSAS(false);
                            w.WriteLine("OK");
                            break;
                        case "PING":
                            w.WriteLine($"OK {AppVersion.Protocol} {ServiceNet.Me?.Number ?? "-"}");
                            break;
                        case "IDENTITY":
                            // solo la chiave pubblica: la privata non esce mai dal servizio
                            w.WriteLine(ServiceNet.Me != null ? "OK " + Convert.ToHexString(ServiceNet.Me.PublicKey) : "NEED");
                            break;
                        case "ATTACH":
                            ServiceNet.ServeAttached(s, r, w, SessionOf(pid));
                            break;
                        case var g when g.StartsWith("SIGN "):
                        {
                            var me = ServiceNet.Me;
                            byte[] data;
                            try { data = Convert.FromHexString(g[5..].Trim()); } catch { w.WriteLine("ERR dati non validi"); break; }
                            if (me == null) w.WriteLine("ERR il servizio non ha ancora una chiave");
                            else if (data.Length == 0 || data.Length > 65536) w.WriteLine("ERR dimensione non valida");
                            else w.WriteLine("OK " + Convert.ToHexString(me.Sign(data)));
                            break;
                        }
                        case var u when u.StartsWith("UPDATE "):
                            // il servizio sta già aggiornando da solo (richiesta di un altro PC): niente doppioni
                            w.WriteLine(ServiceNet.SelfUpdating ? "OK aggiornamento già in corso nel servizio" : Update(u[7..], pid));
                            break;
                        case var k when k.StartsWith("SETKEY "):
                            w.WriteLine(ServiceNet.SetKey(k[7..].Trim()));
                            break;
                        default:
                            if (!ServiceCommands.Handle(req.Split(' '), w.WriteLine)) w.WriteLine("ERR richiesta sconosciuta");
                            break;
                    }
                }
                catch (Exception ex)
                {
                    ErrorLog.Write("Servizio, richiesta: " + ex);
                    try { new StreamWriter(s) { AutoFlush = true }.WriteLine("ERR " + ex.Message); } catch { }
                }
            }
        }

        [DllImport("sas.dll")] private static extern void SendSAS([MarshalAs(UnmanagedType.Bool)] bool asUser);
        [DllImport("kernel32.dll")] private static extern bool ProcessIdToSessionId(uint pid, out uint session);
        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);

        private static uint SessionOf(int pid) => ProcessIdToSessionId((uint)pid, out uint s) ? s : throw new Win32Exception();

        private static string UserSid(int pid)
        {
            using var p = Process.GetProcessById(pid);
            if (!OpenProcessToken(p.Handle, 0x0008 /* TOKEN_QUERY */, out IntPtr tok)) throw new Win32Exception();
            try
            {
                using var id = new WindowsIdentity(tok);
                return id.User!.Value;
            }
            finally { CloseHandle(tok); }
        }
    }

    /// <summary>Comandi del servizio che non riguardano la rete (riavvio del PC…). true = gestito.</summary>
    [SupportedOSPlatform("windows")]
    internal static class ServiceCommands
    {
        public static bool Handle(string[] p, Action<string> reply)
        {
            switch (p[0])
            {
                case "REBOOT":
                {
                    string err = RebootNow();
                    reply(err.Length == 0 ? "OK" : "ERR " + err);
                    return true;
                }
                default:
                    return false;
            }
        }

        /// <summary>Riavvio fatto dal servizio (ha sempre il diritto di spegnere il PC).</summary>
        public static string RebootNow()
        {
            SessionLog.Write("SERVIZIO riavvio del PC chiesto da remoto");
            return Power.Run("shutdown", "/r /f /t 5 /c \"IP-DESK-CTRL: riavvio chiesto da remoto\"");
        }
    }

    /// <summary>Avvio di un processo con il token di sistema del servizio, ma nella sessione dell'utente.</summary>
    [SupportedOSPlatform("windows")]
    internal static class Launch
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb;
            public string? lpReserved, lpDesktop, lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2;
            public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool DuplicateTokenEx(IntPtr existing, uint access, IntPtr attrs, int impersonation, int type, out IntPtr newToken);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool SetTokenInformation(IntPtr token, int cls, ref uint value, int length);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcessAsUser(IntPtr token, string? app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit,
            uint flags, IntPtr env, string? dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
        [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("wtsapi32.dll", SetLastError = true)] private static extern bool WTSQueryUserToken(uint session, out IntPtr token);
        [DllImport("userenv.dll", SetLastError = true)] private static extern bool CreateEnvironmentBlock(out IntPtr env, IntPtr token, bool inherit);
        [DllImport("userenv.dll", SetLastError = true)] private static extern bool DestroyEnvironmentBlock(IntPtr env);

        /// <summary>
        /// (miglioria di Claude) Stampa remota con il servizio: il documento si stampa come l'utente della console
        /// (la sua stampante predefinita, il suo programma associato), non come SYSTEM. "" = mandato.
        /// </summary>
        public static string PrintAsConsoleUser(string path)
        {
            try
            {
                string p = path.Replace("'", "''");
                string script = $"$p='{p}'; try {{ Start-Process -FilePath $p -Verb Print -WindowStyle Hidden }} catch {{ Start-Process -FilePath $p }}";
                string enc = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
                AsUserInSession(WTSGetActiveConsoleSessionId(), "powershell.exe -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -EncodedCommand " + enc);
                return "";
            }
            catch (Exception ex) { return ex.Message; }
        }

        /// <summary>Avvia un programma come l'utente collegato a quella sessione (non come SYSTEM).</summary>
        public static void AsUserInSession(uint session, string commandLine)
        {
            IntPtr tok = IntPtr.Zero, env = IntPtr.Zero;
            // dopo l'aggiornamento l'utente potrebbe non essere ancora pronto: si riprova per un minuto
            for (int i = 0; i < 30 && !WTSQueryUserToken(session, out tok); i++) Thread.Sleep(2000);
            if (tok == IntPtr.Zero) throw new Win32Exception();
            try
            {
                CreateEnvironmentBlock(out env, tok, false);
                var si = new STARTUPINFO { cb = Marshal.SizeOf<STARTUPINFO>(), lpDesktop = @"winsta0\default" };
                var cmd = new StringBuilder(commandLine);
                if (!CreateProcessAsUser(tok, null, cmd, IntPtr.Zero, IntPtr.Zero, false, 0x00000400 /* UNICODE_ENVIRONMENT */,
                        env, Path.GetDirectoryName(Environment.ProcessPath), ref si, out var pi))
                    throw new Win32Exception();
                CloseHandle(pi.hThread);
                CloseHandle(pi.hProcess);
            }
            finally
            {
                if (env != IntPtr.Zero) DestroyEnvironmentBlock(env);
                CloseHandle(tok);
            }
        }

        [DllImport("kernel32.dll")] private static extern uint WTSGetActiveConsoleSessionId();
        [DllImport("userenv.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool GetUserProfileDirectoryW(IntPtr token, StringBuilder? dir, ref int size);

        /// <summary>
        /// Gestione file del visore: il servizio (SYSTEM) lavora con i permessi dell'utente collegato alla console,
        /// così non si legge né si scrive niente che quell'utente non potrebbe. Nessun utente collegato = niente file.
        /// </summary>
        public static (int, byte[]) RunAsConsoleUser(Func<(int, byte[])> work)
        {
            uint session = WTSGetActiveConsoleSessionId();
            if (session == 0xFFFFFFFF || !WTSQueryUserToken(session, out IntPtr tok)) return (403, System.Text.Encoding.UTF8.GetBytes("nessun utente collegato"));
            using var h = new Microsoft.Win32.SafeHandles.SafeAccessTokenHandle(tok);
            return System.Security.Principal.WindowsIdentity.RunImpersonated(h, work);
        }

        public static string? ConsoleUserHome()
        {
            uint session = WTSGetActiveConsoleSessionId();
            if (session == 0xFFFFFFFF) { HomeProblem("nessuna sessione della console"); return null; }
            if (WTSQueryUserToken(session, out IntPtr tok))
            {
                try
                {
                    // 1) cartella del profilo dal token dell'utente
                    int size = 260;
                    var sb = new StringBuilder(size + 1);
                    if (GetUserProfileDirectoryW(tok, sb, ref size) && sb.Length > 0) return sb.ToString();
                    if (size > 260) { sb = new StringBuilder(size + 1); if (GetUserProfileDirectoryW(tok, sb, ref size) && sb.Length > 0) return sb.ToString(); }
                    // 2) dal SID dell'utente, nel registro (ProfileList)
                    using var id = new WindowsIdentity(tok);
                    string? sid = id.User?.Value;
                    if (sid != null)
                    {
                        using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\" + sid);
                        if (k?.GetValue("ProfileImagePath") is string pi && pi.Length > 0) return Environment.ExpandEnvironmentVariables(pi);
                    }
                    HomeProblem("profilo dell'utente non trovato (errore " + Marshal.GetLastWin32Error() + ")");
                }
                catch (Exception ex) { HomeProblem(ex.Message); }
                finally { CloseHandle(tok); }
            }
            else HomeProblem("utente della console non raggiungibile (WTSQueryUserToken, errore " + Marshal.GetLastWin32Error() + ")");
            // 3) dal nome dell'utente della sessione: C:\Users\nome
            try
            {
                if (WTSQuerySessionInformationW(IntPtr.Zero, session, 5 /* WTSUserName */, out IntPtr buf, out _))
                {
                    string? name = Marshal.PtrToStringUni(buf);
                    WTSFreeMemory(buf);
                    if (!string.IsNullOrEmpty(name))
                    {
                        string users = Path.GetDirectoryName(Environment.GetEnvironmentVariable("PUBLIC") ?? @"C:\Users\Public") ?? @"C:\Users";
                        string guess = Path.Combine(users, name);
                        if (Directory.Exists(guess)) return guess;
                    }
                }
            }
            catch { }
            return null;
        }

        private static string _homeLogged = "";
        private static void HomeProblem(string why)
        {
            if (why == _homeLogged) return;
            _homeLogged = why;
            SessionLog.Write("FILE cartella dell'utente collegato a Windows: " + why);
        }

        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WTSQuerySessionInformationW(IntPtr server, uint session, int infoClass, out IntPtr buffer, out int bytes);
        [DllImport("wtsapi32.dll")] private static extern void WTSFreeMemory(IntPtr memory);
        [DllImport("wtsapi32.dll", SetLastError = true)]
        private static extern bool WTSEnumerateSessionsW(IntPtr server, int reserved, int version, out IntPtr sessions, out int count);
        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool WTSConnectSessionW(uint logonId, uint targetLogonId, string password, bool wait);

        [StructLayout(LayoutKind.Sequential)]
        private struct WTS_SESSION_INFO { public uint SessionId; public IntPtr WinStationName; public int State; }

        private const int WTSDisconnected = 4;

        private static string SessionUser(uint session)
        {
            try
            {
                if (!WTSQuerySessionInformationW(IntPtr.Zero, session, 5 /* WTSUserName */, out IntPtr buf, out _)) return "";
                string name = Marshal.PtrToStringUni(buf) ?? "";
                WTSFreeMemory(buf);
                return name;
            }
            catch { return ""; }
        }

        /// <summary>
        /// (miglioria di Claude) Desktop remoto di Windows (RDP, anche con Tailscale): quando chi lo usava chiude la
        /// finestra, la sua sessione di Windows resta «scollegata» e sullo schermo del PC c'è la schermata di accesso;
        /// IP-DESK-CTRL vedeva un PC bloccato o uno schermo nero (registri di IK7IMK: «WinDisc», «BitBlt errore 6»).
        /// Se sullo schermo del PC non c'è nessun utente e c'è una sola sessione scollegata, la si riporta sullo schermo
        /// del PC, come fa «tscon N /dest:console»: lo può fare solo il servizio (SYSTEM) e non chiede la password.
        /// Il desktop torna visibile anche sul monitor del PC. Restituisce la riga per il registro ("" = niente da fare).
        /// </summary>
        public static string ReattachDisconnectedSession()
        {
            uint console = WTSGetActiveConsoleSessionId();
            if (console == 0xFFFFFFFF || SessionUser(console).Length > 0) return "";
            if (!WTSEnumerateSessionsW(IntPtr.Zero, 0, 1, out IntPtr list, out int count)) return "";
            var found = new System.Collections.Generic.List<(uint id, string user)>();
            try
            {
                int size = Marshal.SizeOf<WTS_SESSION_INFO>();
                for (int i = 0; i < count; i++)
                {
                    var info = Marshal.PtrToStructure<WTS_SESSION_INFO>(list + i * size);
                    if (info.SessionId == 0 || info.SessionId == console || info.State != WTSDisconnected) continue;
                    string user = SessionUser(info.SessionId);
                    if (user.Length > 0) found.Add((info.SessionId, user));
                }
            }
            finally { WTSFreeMemory(list); }
            if (found.Count == 0) return "";
            if (found.Count > 1)
                return $"SERVIZIO {found.Count} sessioni di Windows scollegate ({string.Join(", ", found.Select(f => f.user))}): non ne riporto nessuna sullo schermo del PC, accedi dalla schermata di accesso";
            var (id, name) = found[0];
            if (!WTSConnectSessionW(id, console, "", true))
                return $"SERVIZIO la sessione {id} di {name} è scollegata (Desktop remoto di Windows?) ma non si riporta sullo schermo del PC (errore {Marshal.GetLastWin32Error()})";
            Thread.Sleep(2000);      // il tempo per Windows di spostare la sessione sulla console
            return $"SERVIZIO la sessione {id} di {name} era scollegata (Desktop remoto di Windows): riportata sullo schermo del PC per chi si collega";
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(IntPtr token, int cls, out IntPtr info, int length, out int returned);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(IntPtr token, int cls, out int info, int length, out int returned);

        /// <summary>Programmi che chi comanda può avviare come amministratore (nient'altro: niente percorsi arbitrari).</summary>
        private static string? AdminCommand(string what)
        {
            string sys = Environment.SystemDirectory;
            return what switch
            {
                "cmd" => Path.Combine(sys, "cmd.exe"),
                "powershell" => Path.Combine(sys, @"WindowsPowerShell\v1.0\powershell.exe"),
                "taskmgr" => Path.Combine(sys, "Taskmgr.exe"),
                "regedit" => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "regedit.exe"),
                "services" => $"\"{Path.Combine(sys, "mmc.exe")}\" services.msc",
                "compmgmt" => $"\"{Path.Combine(sys, "mmc.exe")}\" compmgmt.msc",
                "devmgmt" => $"\"{Path.Combine(sys, "mmc.exe")}\" devmgmt.msc",
                _ => null,
            };
        }

        /// <summary>
        /// «Avvia come amministratore» senza UAC: programma della lista, nella sessione della console, con il token
        /// elevato collegato a quello dell'utente. Solo se l'utente è amministratore (token diviso dalla UAC):
        /// un utente normale non ha un token elevato e non si va mai oltre i suoi diritti. "" = avviato.
        /// </summary>
        public static string AsElevatedUser(string what)
        {
            string? cmdLine = AdminCommand(what);
            if (cmdLine == null) return "programma non previsto";
            if (!cmdLine.StartsWith('"')) cmdLine = "\"" + cmdLine + "\"";
            uint session = WTSGetActiveConsoleSessionId();
            if (session == 0xFFFFFFFF || !WTSQueryUserToken(session, out IntPtr tok)) return "nessun utente collegato a Windows";
            IntPtr elevated = IntPtr.Zero, env = IntPtr.Zero;
            try
            {
                // 18 = TokenElevationType: 3 = limitato (utente amministratore con la UAC), 1 = utente normale o UAC spenta
                if (!GetTokenInformation(tok, 18, out int type, 4, out _)) return "tipo di account non leggibile";
                if (type != 3) return "l'utente collegato non è amministratore (o la UAC è spenta)";
                // 19 = TokenLinkedToken: il token elevato dello stesso utente (primario, dato che il servizio ha SeTcbPrivilege)
                if (!GetTokenInformation(tok, 19, out elevated, IntPtr.Size, out _) || elevated == IntPtr.Zero) return "token da amministratore non disponibile";
                CreateEnvironmentBlock(out env, elevated, false);
                var si = new STARTUPINFO { cb = Marshal.SizeOf<STARTUPINFO>(), lpDesktop = @"winsta0\default" };
                var cmd = new StringBuilder(cmdLine);
                string? home = ConsoleUserHome();
                if (!CreateProcessAsUser(elevated, null, cmd, IntPtr.Zero, IntPtr.Zero, false, 0x00000010 /* CREATE_NEW_CONSOLE */ | 0x00000400 /* UNICODE_ENVIRONMENT */,
                        env, home ?? Environment.SystemDirectory, ref si, out var pi))
                    return new Win32Exception().Message;
                CloseHandle(pi.hThread);
                CloseHandle(pi.hProcess);
                return "";
            }
            finally
            {
                if (env != IntPtr.Zero) DestroyEnvironmentBlock(env);
                if (elevated != IntPtr.Zero) CloseHandle(elevated);
                CloseHandle(tok);
            }
        }

        public static void AsSystemInSession(uint session, string commandLine)
        {
            const uint TOKEN_ALL = 0xF01FF;
            if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ALL, out IntPtr tok)) throw new Win32Exception();
            IntPtr dup = IntPtr.Zero;
            try
            {
                if (!DuplicateTokenEx(tok, 0x02000000 /* MAXIMUM_ALLOWED */, IntPtr.Zero, 2 /* SecurityImpersonation */, 1 /* TokenPrimary */, out dup))
                    throw new Win32Exception();
                if (!SetTokenInformation(dup, 12 /* TokenSessionId */, ref session, 4)) throw new Win32Exception();
                var si = new STARTUPINFO { cb = Marshal.SizeOf<STARTUPINFO>(), lpDesktop = @"winsta0\default" };
                var cmd = new StringBuilder(commandLine);
                if (!CreateProcessAsUser(dup, null, cmd, IntPtr.Zero, IntPtr.Zero, false, 0x08000000 /* CREATE_NO_WINDOW */ | 0x00000400 /* UNICODE_ENVIRONMENT */,
                        IntPtr.Zero, Path.GetDirectoryName(Environment.ProcessPath), ref si, out var pi))
                    throw new Win32Exception();
                CloseHandle(pi.hThread);
                CloseHandle(pi.hProcess);
            }
            finally
            {
                if (dup != IntPtr.Zero) CloseHandle(dup);
                CloseHandle(tok);
            }
        }
    }
}
