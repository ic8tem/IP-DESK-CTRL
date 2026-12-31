using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using IpDeskCtrl.Core;
using IpDeskCtrl.Input;

namespace IpDeskCtrl.Screen
{
    /// <summary>
    /// Windows, accesso «di sistema» (UAC, schermata di blocco, programmi da amministratore, Ctrl+Alt+Canc).
    ///
    ///   programma dell'utente ──pipe «IP-DESK-CTRL-servizio»──▶ servizio IP-DESK-CTRL (LocalSystem)
    ///        │                                                     │ avvia, con il proprio token di sistema,
    ///        │                                                     ▼ nella sessione dell'utente
    ///        └──────────pipe privata (solo quell'utente)────▶ processo di supporto «--helper»
    ///                                                        cattura e mouse/tastiera sul desktop attivo,
    ///                                                        compreso il desktop sicuro «Winlogon»
    ///
    /// Il servizio accetta solo richieste dallo stesso eseguibile installato; la pipe del supporto è aperta
    /// solo all'utente che l'ha chiesta e al sistema. Il supporto si chiude quando la sessione finisce.
    /// </summary>
    public static class WinHelper
    {
        public const string ServicePipe = "IP-DESK-CTRL-servizio";
        public const string ServiceName = "IPDeskCtrl";

        // comandi della pipe del supporto: [u8 comando][i32 lunghezza][dati] → risposta [u8 esito][i32 lunghezza][dati]
        public const byte CmdMonitors = 1, CmdCapture = 2, CmdCursor = 3,
                          CmdMove = 10, CmdButton = 11, CmdWheel = 12, CmdKey = 13, CmdText = 14,
                          CmdClipGet = 20, CmdClipSet = 21, CmdClipFiles = 22, CmdClipSetFiles = 23, CmdUserFolder = 24, CmdFitDisplay = 25, CmdClipSeq = 26, CmdClipImgGet = 27, CmdClipImgSet = 28, CmdWindows = 29, CmdMoveWindow = 30, CmdArrangeVirtual = 31, CmdBye = 99;

        public static HelperClient? Current { get; private set; }

        private static Func<string>? _launcher;
        private static long _nextRevive;
        private static int _reviving;

        /// <summary>
        /// Il processo di supporto si è chiuso (di solito perché la sessione di Windows è cambiata: utente scollegato,
        /// cambio utente, desktop remoto): lo si fa ripartire nella sessione attiva, al massimo ogni 3 secondi e in
        /// sottofondo. Prima restava chiuso per tutta la sessione e mouse e tastiera non arrivavano più.
        /// </summary>
        public static void Revive()
        {
            if (_launcher == null || Current is { Alive: true }) return;
            long now = Environment.TickCount64;
            if (now < Interlocked.Read(ref _nextRevive) || Interlocked.Exchange(ref _reviving, 1) == 1) return;
            Interlocked.Exchange(ref _nextRevive, now + 3000);
            var launch = _launcher;
            Task.Run(() =>
            {
                try
                {
                    SessionLog.Write("AIUTO il processo di sistema si è chiuso (cambio di sessione di Windows?): lo faccio ripartire");
                    StartWith(launch);
                }
                finally { Interlocked.Exchange(ref _reviving, 0); }
            });
        }

        /// <summary>Collegamento al processo di supporto (lo fa partire il servizio). null se il servizio non c'è.</summary>
        public static HelperClient? Start() => StartWith(() => AskService("HELPER"));

        /// <summary>request: chi fa partire il processo di supporto e risponde «OK nome-della-pipe».</summary>
        public static HelperClient? StartWith(Func<string> request)
        {
            if (!OperatingSystem.IsWindows()) return null;
            Current?.Dispose();
            Current = null;
            try
            {
                string reply = request();
                if (!reply.StartsWith("OK ")) { SessionLog.Write("AIUTO il servizio risponde: " + reply); return null; }
                string pipe = reply[3..].Trim();
                var c = new NamedPipeClientStream(".", pipe, PipeDirection.InOut, PipeOptions.None);
                c.Connect(15000);
                Current = new HelperClient(c);
                SessionLog.Write("AIUTO processo di sistema collegato: UAC, schermata di blocco e programmi da amministratore sono raggiungibili");
                return Current;
            }
            catch (TimeoutException) { SessionLog.Write("AIUTO servizio non installato o non avviato: accesso normale (niente UAC né schermata di blocco)"); }
            catch (Exception ex) { SessionLog.Write("AIUTO non disponibile: " + ex.Message); }
            return null;
        }

        public static void Stop()
        {
            Interlocked.Exchange(ref _nextRevive, long.MaxValue);   // sessione finita: niente ripartenze
            Current?.Dispose();
            Current = null;
        }

        /// <summary>
        /// (miglioria di Claude) Monitor virtuali fuori dalla fila messi a destra degli altri. Va fatto nella sessione
        /// dell'utente: con il servizio lo fa il processo di supporto, altrimenti questo processo. Riga per il registro.
        /// </summary>
        public static string ArrangeVirtual()
        {
            if (!OperatingSystem.IsWindows()) return "";
            try
            {
                var c = Current;
                if (c != null && c.Alive)
                {
                    var (st, data) = c.Ask(CmdArrangeVirtual);
                    return st == 0 ? Encoding.UTF8.GetString(data) : "";
                }
                return Win32.InSession0 ? "" : DisplayResizer.ArrangeVirtualInRow();
            }
            catch (Exception ex) { return "SCHERMO monitor virtuali non messi in fila: " + ex.Message; }
        }

        /// <summary>Chiede al servizio Ctrl+Alt+Canc (SendSAS: solo un servizio di sistema può farlo).</summary>
        public static void SecureAttention()
        {
            try { SessionLog.Write("AIUTO Ctrl+Alt+Canc: " + AskService("SAS")); } catch (Exception ex) { SessionLog.Write("AIUTO Ctrl+Alt+Canc non riuscito: " + ex.Message); }
        }

        /// <summary>Una richiesta di una riga al servizio, una riga di risposta.</summary>
        public static string AskService(string request, int timeoutMs = 1500)
        {
            using var svc = new NamedPipeClientStream(".", ServicePipe, PipeDirection.InOut, PipeOptions.None);
            svc.Connect(timeoutMs);
            var w = new StreamWriter(svc, new UTF8Encoding(false)) { AutoFlush = true };
            var r = new StreamReader(svc, Encoding.UTF8);
            w.WriteLine(request);
            return r.ReadLine() ?? "";
        }

        /// <summary>Sul PC: con il servizio, schermo e input passano dal processo di sistema; senza, quelli normali.</summary>
        public static void InstallHooks()
        {
            if (!OperatingSystem.IsWindows()) return;
            _launcher = () => AskService("HELPER");
            Platform.PrepareHost = () => Task.Run(() => { Interlocked.Exchange(ref _nextRevive, 0); Start(); return ""; });
            Platform.HostEnded = Stop;
            Platform.FitDisplay = (mon, w, h) =>
            {
                var c = Current;
                if (c == null || !c.Alive) return null;
                var (st, data) = c.Ask(CmdFitDisplay, bw => { bw.Write(mon?.Name ?? ""); bw.Write(mon?.X ?? 0); bw.Write(mon?.Y ?? 0); bw.Write(w); bw.Write(h); });
                return st == 0 ? Encoding.UTF8.GetString(data) : L.T("Risoluzione non cambiata.");
            };
            Platform.Screen = () => Current != null ? new HelperScreen(Current) : new WindowsScreen();
            Platform.Input = () => Current != null ? new HelperInput(Current) : new WindowsInput();
        }

        /// <summary>
        /// Nel servizio (rete del servizio, PC raggiungibile anche prima dell'accesso): il processo di supporto
        /// lo avvia direttamente il servizio nella sessione della console attiva, anche sulla schermata di accesso.
        /// </summary>
        public static void InstallServiceHooks(Func<string> launchHelper)
        {
            if (!OperatingSystem.IsWindows()) return;
            _launcher = launchHelper;
            Platform.PrepareHost = () => Task.Run(() =>
            {
                Interlocked.Exchange(ref _nextRevive, 0);
                StartWith(launchHelper);
                // i file ricevuti vanno in Scaricati/IP-DESK-CTRL dell'utente (non nel profilo di sistema del servizio)
                // (il processo di supporto gira come SYSTEM: la sua risposta era il profilo di sistema, invisibile all'utente)
                string? home = null;
                try { home = Platform.UserHome?.Invoke(); } catch { }
                if (home != null) Platform.ReceiveFolder = Path.Combine(home, "Downloads", "IP-DESK-CTRL");
                else
                {
                    var hc = Current;
                    string got = "";
                    if (hc != null) { var (st, data) = hc.Ask(CmdUserFolder); if (st == 0) got = Encoding.UTF8.GetString(data); }
                    if (got.Length > 0 && !got.Contains("systemprofile", StringComparison.OrdinalIgnoreCase)) Platform.ReceiveFolder = got;
                    else { Platform.ReceiveFolder = null; SessionLog.Write("FILE cartella dell'utente collegato non trovata: i file ricevuti vanno in Pubblica\\Downloads\\IP-DESK-CTRL"); }
                }
                SessionLog.Write("FILE i file ricevuti vanno in " + Platform.Received);
                return Current == null ? "Il processo di sistema non è partito: lo schermo del PC remoto potrebbe non essere visibile." : "";
            });
            Platform.HostEnded = Stop;
            Platform.FitDisplay = (mon, w, h) =>
            {
                var c = Current;
                if (c == null || !c.Alive) return null;
                var (st, data) = c.Ask(CmdFitDisplay, bw => { bw.Write(mon?.Name ?? ""); bw.Write(mon?.X ?? 0); bw.Write(mon?.Y ?? 0); bw.Write(w); bw.Write(h); });
                return st == 0 ? Encoding.UTF8.GetString(data) : L.T("Risoluzione non cambiata.");
            };
            Platform.Screen = () => Current != null ? new HelperScreen(Current) : new WindowsScreen();
            Platform.Input = () => Current != null ? new HelperInput(Current) : new WindowsInput();
            // il servizio gira nella sessione 0, che non ha gli appunti dell'utente: passano dal processo di supporto
            Platform.Clipboard = new HelperClipboard();
            // (miglioria di Claude) le finestre dell'utente le vede solo il processo di supporto nella sua sessione
            Platform.ListWindows = () =>
            {
                var list = new List<WinWindows.Item>();
                var c = Current;
                if (c == null || !c.Alive) return list;
                var (st, data) = c.Ask(CmdWindows);
                if (st != 0 || data.Length < 4) return list;
                var br = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
                int n = br.ReadInt32();
                for (int i = 0; i < n; i++) list.Add(new WinWindows.Item(br.ReadInt64(), br.ReadString(), br.ReadString()));
                return list;
            };
            Platform.MoveWindow = (h, x, y, w, hh) =>
            {
                var c = Current;
                if (c == null || !c.Alive) return false;
                return c.Ask(CmdMoveWindow, bw => { bw.Write(h); bw.Write(x); bw.Write(y); bw.Write(w); bw.Write(hh); }).status == 0;
            };
        }

        /// <summary>
        /// Thread che sta sul desktop che riceve mouse e tastiera. SetThreadDesktop riesce solo su un thread senza
        /// finestre né hook, quindi quando il desktop cambia (Default ⇄ Winlogon per UAC, blocco, Ctrl+Alt+Canc)
        /// si chiude il thread vecchio e se ne apre uno nuovo, con cattura e input nuovi.
        /// </summary>
        private sealed class DeskThread : IDisposable
        {
            private Thread? _thread;
            private System.Collections.Concurrent.BlockingCollection<Action>? _queue;
            private string _name = "";
            private bool _reset;
            public WindowsScreen Screen { get; private set; } = new() { FollowInputDesktop = true };
            public WindowsInput Input { get; private set; } = new();

            private void Check()
            {
                string now = Win32.InputDesktopName();
                if (_thread != null && !_reset && (now.Length == 0 || now.Equals(_name, StringComparison.OrdinalIgnoreCase))) return;
                _reset = false;
                var oldQ = _queue;
                var oldScreen = Screen;
                if (oldQ != null) { oldQ.Add(() => oldScreen.Dispose()); oldQ.CompleteAdding(); }
                _queue = new System.Collections.Concurrent.BlockingCollection<Action>();
                var q = _queue;
                Screen = new WindowsScreen { FollowInputDesktop = true };
                Input = new WindowsInput();
                _name = now;
                _thread = new Thread(() =>
                {
                    Win32.FollowInputDesktop();
                    foreach (var a in q.GetConsumingEnumerable()) a();
                }) { IsBackground = true, Name = "desktop " + now };
                _thread.Start();
            }

            public T Run<T>(Func<T> f)
            {
                Check();
                T result = default!;
                Exception? error = null;
                using var done = new ManualResetEventSlim();
                _queue!.Add(() =>
                {
                    try { Win32.FollowInputDesktop(); result = f(); }
                    catch (Exception ex) { error = ex; }
                    finally { done.Set(); }
                });
                if (!done.Wait(5000)) throw new TimeoutException("Il thread del desktop non risponde");
                if (error != null) throw new InvalidOperationException(error.Message, error);
                return result;
            }

            public void Do(Action a) => Run(() => { a(); return 0; });

            /// <summary>Alla prossima richiesta il thread si rifà nuovo, anche se Windows non dice che il desktop è cambiato.</summary>
            public void Reset() => _reset = true;

            public void Dispose()
            {
                var q = _queue;
                var sc = Screen;
                if (q != null) { q.Add(() => sc.Dispose()); q.CompleteAdding(); }
            }
        }

        // ================================================================== processo di supporto

        /// <summary>
        /// Corpo del processo «--helper &lt;pipe&gt; &lt;SID dell'utente&gt;», avviato dal servizio come SYSTEM nella
        /// sessione dell'utente. Cattura e input girano su un thread che segue il desktop attivo.
        /// </summary>
        private static readonly DisplayResizer _resizer = new();

        public static int RunHelper(string pipe, string userSid)
        {
            Platform.DataFolder = DataPaths.ServiceFolder() ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "IP-DESK-CTRL");
            try
            {
                var ps = new PipeSecurity();
                ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(userSid), PipeAccessRights.ReadWrite, AccessControlType.Allow));
                ps.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), PipeAccessRights.FullControl, AccessControlType.Allow));
                using var server = NamedPipeServerStreamAcl.Create(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.None, 1 << 20, 1 << 20, ps);
                var wait = Task.Run(() => server.WaitForConnection());
                if (!wait.Wait(20000)) return 2;
                if (!SameExecutable(ClientPid(server))) { SessionLog.Write("AIUTO collegamento rifiutato: non viene da IP-DESK-CTRL"); return 3; }

                // cattura, mouse e tastiera girano su un thread a parte, rifatto nuovo a ogni cambio di desktop
                // (UAC, blocco, Ctrl+Alt+Canc): Windows sposta su un altro desktop solo un thread «pulito»
                using var desk = new DeskThread();
                var frame = new Frame();
                var br = new BinaryReader(server);
                var bw = new BinaryWriter(server);
                while (true)
                {
                    byte cmd = br.ReadByte();
                    int len = br.ReadInt32();
                    byte[] data = len > 0 ? br.ReadBytes(len) : Array.Empty<byte>();
                    var r = new BinaryReader(new MemoryStream(data));
                    switch (cmd)
                    {
                        case CmdMonitors:
                        {
                            var ms = new MemoryStream();
                            var w = new BinaryWriter(ms);
                            var list = desk.Run(() => desk.Screen.Monitors());
                            w.Write(list.Count);
                            foreach (var m in list) { w.Write(m.Name); w.Write(m.X); w.Write(m.Y); w.Write(m.W); w.Write(m.H); w.Write(m.Primary); }
                            Reply(bw, 0, ms.ToArray());
                            break;
                        }
                        case CmdCapture:
                        {
                            var area = new MonitorInfo(r.ReadString(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), false);
                            string note = "";
                            bool captured = desk.Run(() => { bool ok = desk.Screen.Capture(area, frame); note = desk.Screen.Note; return ok; });
                            if (!captured && note.Contains("BitBlt"))
                            {
                                // il desktop è cambiato senza che Windows lo dicesse: thread nuovo e si riprova
                                SessionLog.Write("AIUTO " + note + $" · desktop attivo «{Win32.InputDesktopName()}», rifaccio il thread");
                                desk.Reset();
                                captured = desk.Run(() => { bool ok = desk.Screen.Capture(area, frame); note = desk.Screen.Note; return ok; });
                            }
                            if (captured)
                            {
                                bw.Write((byte)0);
                                bw.Write(8 + frame.Data.Length);
                                bw.Write(frame.Width); bw.Write(frame.Height);
                                bw.Write(frame.Data);
                                bw.Flush();
                            }
                            else Reply(bw, 1, Encoding.UTF8.GetBytes(note));
                            break;
                        }
                        case CmdCursor:
                        {
                            var c = desk.Run(() => desk.Screen.Cursor());
                            var ms = new MemoryStream();
                            var w = new BinaryWriter(ms);
                            w.Write(c != null); w.Write(c?.x ?? 0); w.Write(c?.y ?? 0);
                            Reply(bw, 0, ms.ToArray());
                            break;
                        }
                        case CmdMove: { int x = r.ReadInt32(), y = r.ReadInt32(); desk.Do(() => desk.Input.MoveTo(x, y)); break; }
                        case CmdButton: { int b = r.ReadInt32(); bool d = r.ReadBoolean(); desk.Do(() => desk.Input.Button(b, d)); break; }
                        case CmdWheel: { int x = r.ReadInt32(), y = r.ReadInt32(); desk.Do(() => desk.Input.Wheel(x, y)); break; }
                        case CmdKey: { int k = r.ReadInt32(); bool d = r.ReadBoolean(); desk.Do(() => desk.Input.Key(k, d)); break; }
                        case CmdText: { string t = r.ReadString(); desk.Do(() => desk.Input.Text(t)); break; }
                        case CmdClipGet:
                        {
                            string? t = WinClip.GetText();
                            if (t == null) Reply(bw, 1, Array.Empty<byte>());
                            else Reply(bw, 0, Encoding.UTF8.GetBytes(t));
                            break;
                        }
                        case CmdClipSet:
                            Reply(bw, WinClip.SetText(r.ReadString()) ? (byte)0 : (byte)1, Array.Empty<byte>());
                            break;
                        case CmdClipSeq:
                            Reply(bw, 0, BitConverter.GetBytes(WinClip.Sequence()));
                            break;
                        case CmdWindows:
                        {
                            // (miglioria di Claude) finestre dei programmi aperti, per spostarne una su un monitor virtuale
                            var wms = new MemoryStream();
                            var wbw = new BinaryWriter(wms, Encoding.UTF8);
                            var wins = WinWindows.List();
                            wbw.Write(wins.Count);
                            foreach (var it in wins) { wbw.Write(it.Handle); wbw.Write(it.Title); wbw.Write(it.App); }
                            wbw.Flush();
                            Reply(bw, 0, wms.ToArray());
                            break;
                        }
                        case CmdMoveWindow:
                        {
                            long hnd = r.ReadInt64();
                            int mvx = r.ReadInt32(), mvy = r.ReadInt32(), mvw = r.ReadInt32(), mvh = r.ReadInt32();
                            Reply(bw, WinWindows.MoveTo(hnd, mvx, mvy, mvw, mvh) ? (byte)0 : (byte)1, Array.Empty<byte>());
                            break;
                        }
                        case CmdClipImgGet:
                        {
                            var img = WinClip.GetImageBmp();
                            Reply(bw, img == null ? (byte)1 : (byte)0, img ?? Array.Empty<byte>());
                            break;
                        }
                        case CmdClipImgSet:
                        {
                            int n = r.ReadInt32();
                            Reply(bw, WinClip.SetImageBmp(r.ReadBytes(n)) ? (byte)0 : (byte)1, Array.Empty<byte>());
                            break;
                        }
                        case CmdClipFiles:
                        {
                            var files = WinClip.GetFiles();
                            if (files.Count == 0 && WinClip.LastFilesProblem.Length > 0)
                            {
                                Reply(bw, 2, Encoding.UTF8.GetBytes(WinClip.LastFilesProblem));
                                break;
                            }
                            var ms = new MemoryStream();
                            var w = new BinaryWriter(ms);
                            w.Write(files.Count);
                            foreach (var f in files) w.Write(f);
                            Reply(bw, 0, ms.ToArray());
                            break;
                        }
                        case CmdClipSetFiles:
                        {
                            int n = r.ReadInt32();
                            bool move = n < 0;               // numero negativo = da spostare all'incolla
                            n = Math.Abs(n);
                            var list = new List<string>();
                            for (int i = 0; i < n; i++) list.Add(r.ReadString());
                            Reply(bw, WinClip.SetFiles(list, move) ? (byte)0 : (byte)1, Array.Empty<byte>());
                            break;
                        }
                        case CmdUserFolder:
                        {
                            string f = UserDownloads(userSid);
                            Reply(bw, f.Length > 0 ? (byte)0 : (byte)1, Encoding.UTF8.GetBytes(f));
                            break;
                        }
                        case CmdFitDisplay:
                        {
                            // risoluzione adattata alla finestra del visore: qui, nella sessione dell'utente, gli schermi si vedono
                            string name = r.ReadString(); int mx = r.ReadInt32(), my = r.ReadInt32(), fw = r.ReadInt32(), fh = r.ReadInt32();
                            var mon = name.Length > 0 ? new MonitorInfo(name, mx, my, 0, 0, false) : null;
                            string err = _resizer.Fit(mon, fw, fh);
                            Reply(bw, 0, Encoding.UTF8.GetBytes(err));
                            break;
                        }
                        case CmdArrangeVirtual:
                        {
                            // (miglioria di Claude) qui, nella sessione dell'utente, si spostano i monitor virtuali
                            string arranged = "";
                            try { arranged = DisplayResizer.ArrangeVirtualInRow(); } catch (Exception ex) { arranged = "SCHERMO monitor virtuali non messi in fila: " + ex.Message; }
                            Reply(bw, 0, Encoding.UTF8.GetBytes(arranged));
                            break;
                        }
                        case CmdBye: return 0;
                    }
                }
            }
            catch (EndOfStreamException) { return 0; }
            catch (IOException) { return 0; }
            catch (Exception ex)
            {
                ErrorLog.Write("Processo di supporto: " + ex);
                return 1;
            }
        }

        /// <summary>Scaricati/IP-DESK-CTRL dell'utente (dal suo profilo nel registro: il supporto gira come SYSTEM).</summary>
        private static string UserDownloads(string sid)
        {
            try
            {
                using var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\" + sid);
                string? profile = k?.GetValue("ProfileImagePath") as string;
                if (string.IsNullOrEmpty(profile)) return "";
                return Path.Combine(Environment.ExpandEnvironmentVariables(profile), "Downloads", "IP-DESK-CTRL");
            }
            catch { return ""; }
        }

        private static void Reply(BinaryWriter bw, byte status, byte[] data)
        {
            bw.Write(status);
            bw.Write(data.Length);
            bw.Write(data);
            bw.Flush();
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeClientProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe, out uint pid);

        public static int ClientPid(NamedPipeServerStream s) => GetNamedPipeClientProcessId(s.SafePipeHandle, out uint pid) ? (int)pid : -1;

        /// <summary>Il processo dall'altra parte della pipe è questo stesso eseguibile?</summary>
        public static bool SameExecutable(int pid)
        {
            if (pid <= 0) return false;
            try
            {
                using var p = Process.GetProcessById(pid);
                string? other = p.MainModule?.FileName;
                string? mine = Environment.ProcessPath;
                return other != null && mine != null && string.Equals(Path.GetFullPath(other), Path.GetFullPath(mine), StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
    }

    /// <summary>
    /// Appunti di Windows (testo) con le funzioni del sistema, per il processo di supporto: gira come SYSTEM
    /// nella sessione dell'utente, quindi vede gli stessi appunti dei suoi programmi.
    /// </summary>
    [SupportedOSPlatform("windows")]
    internal static class WinClip
    {
        private const uint CF_UNICODETEXT = 13, GMEM_MOVEABLE = 2;
        private static IntPtr _wnd;

        [DllImport("user32.dll", SetLastError = true)] private static extern bool OpenClipboard(IntPtr owner);
        [DllImport("user32.dll")] private static extern bool CloseClipboard();
        [DllImport("user32.dll")] private static extern bool EmptyClipboard();
        [DllImport("user32.dll")] private static extern IntPtr GetClipboardData(uint format);
        [DllImport("user32.dll")] private static extern IntPtr SetClipboardData(uint format, IntPtr mem);
        [DllImport("user32.dll")] private static extern bool IsClipboardFormatAvailable(uint format);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(int exStyle, string cls, string name, int style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr mem);
        [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr mem);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr mem);

        // Il thread principale del processo di supporto cambia desktop (UAC, schermata di blocco) e non può avere
        // finestre: gli appunti si usano da un thread a parte, che possiede la finestra invisibile.
        private static readonly System.Collections.Concurrent.BlockingCollection<Action> _work = new();
        private static Thread? _thread;

        // (miglioria di Claude) immagini negli appunti: CF_DIB ↔ file BMP (intestazione di 14 byte davanti al DIB)
        private const uint CF_DIB = 8;
        [DllImport("user32.dll")] private static extern uint GetClipboardSequenceNumber();
        [DllImport("kernel32.dll")] private static extern UIntPtr GlobalSize(IntPtr mem);

        public static uint Sequence() { try { return GetClipboardSequenceNumber(); } catch { return 0; } }

        /// <summary>L'immagine negli appunti come file BMP; null se non c'è o se c'è anche del testo (allora vale il testo).</summary>
        public static byte[]? GetImageBmp() => OnClipThread(() =>
        {
            if (!IsClipboardFormatAvailable(CF_DIB) || IsClipboardFormatAvailable(CF_UNICODETEXT) || !Open()) return (byte[]?)null;
            try
            {
                IntPtr h = GetClipboardData(CF_DIB);
                if (h == IntPtr.Zero) return null;
                long size = (long)GlobalSize(h).ToUInt64();
                if (size < 40 || size > 64L * 1024 * 1024) return null;
                IntPtr p = GlobalLock(h);
                if (p == IntPtr.Zero) return null;
                try
                {
                    var dib = new byte[size];
                    Marshal.Copy(p, dib, 0, (int)size);
                    int hdr = BitConverter.ToInt32(dib, 0), bits = BitConverter.ToUInt16(dib, 14), comp = BitConverter.ToInt32(dib, 16), used = BitConverter.ToInt32(dib, 32);
                    int colors = used > 0 ? used : bits <= 8 ? 1 << bits : 0;
                    int masks = comp == 3 && hdr == 40 ? 12 : 0;                    // BI_BITFIELDS con intestazione corta: 3 maschere dopo
                    var bmp = new byte[14 + size];
                    bmp[0] = (byte)'B'; bmp[1] = (byte)'M';
                    BitConverter.GetBytes((int)(14 + size)).CopyTo(bmp, 2);
                    BitConverter.GetBytes(14 + hdr + masks + colors * 4).CopyTo(bmp, 10);
                    dib.CopyTo(bmp, 14);
                    return bmp;
                }
                finally { GlobalUnlock(h); }
            }
            finally { CloseClipboard(); }
        });

        /// <summary>Mette negli appunti un file BMP (come CF_DIB).</summary>
        public static bool SetImageBmp(byte[] bmp) => OnClipThread(() =>
        {
            if (bmp.Length < 54 || bmp[0] != 'B' || bmp[1] != 'M' || !Open()) return false;
            try
            {
                EmptyClipboard();
                int n = bmp.Length - 14;
                IntPtr mem = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)n);
                if (mem == IntPtr.Zero) return false;
                IntPtr p = GlobalLock(mem);
                Marshal.Copy(bmp, 14, p, n);
                GlobalUnlock(mem);
                if (SetClipboardData(CF_DIB, mem) == IntPtr.Zero) { GlobalFree(mem); return false; }
                return true;
            }
            finally { CloseClipboard(); }
        });

        private static T OnClipThread<T>(Func<T> f)
        {
            if (_thread == null)
            {
                _thread = new Thread(() => { foreach (var a in _work.GetConsumingEnumerable()) a(); }) { IsBackground = true, Name = "appunti" };
                _thread.SetApartmentState(ApartmentState.STA);
                _thread.Start();
            }
            T result = default!;
            var done = new ManualResetEventSlim();     // non si chiude: il lavoro può finire dopo l'attesa
            _work.Add(() => { try { result = f(); } catch { } finally { done.Set(); } });
            done.Wait(3000);
            return result;
        }

        public static string? GetText() => OnClipThread(GetTextHere);
        public static List<string> GetFiles()
        {
            var r = OnClipThread(GetFilesHere);
            if (r != null) return r;
            LastFilesProblem = "nessuna risposta dagli appunti entro 3 secondi (il programma che ha copiato non consegna i file)";
            return new List<string>();
        }
        public static bool SetFiles(List<string> paths, bool move = false) => OnClipThread(() => SetFilesHere(paths, move));

        private const uint CF_HDROP = 15;
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern uint DragQueryFileW(IntPtr drop, uint index, StringBuilder? file, uint size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterClipboardFormatW(string name);

        [DllImport("user32.dll")] private static extern uint EnumClipboardFormats(uint format);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClipboardFormatNameW(uint format, StringBuilder name, int max);

        /// <summary>
        /// Perché l'ultima lettura dei file negli appunti non ha dato niente pur essendoci segni di file
        /// (CF_HDROP o formati della shell): "" = niente da segnalare.
        /// </summary>
        public static string LastFilesProblem { get; set; } = "";

        private static string Formats()
        {
            var names = new List<string>();
            uint f = 0;
            while ((f = EnumClipboardFormats(f)) != 0 && names.Count < 25)
            {
                var sb = new StringBuilder(128);
                names.Add(GetClipboardFormatNameW(f, sb, 128) > 0 ? sb.ToString() : f switch { 1 => "CF_TEXT", 13 => "CF_UNICODETEXT", 15 => "CF_HDROP", 7 => "CF_OEMTEXT", 16 => "CF_LOCALE", 2 => "CF_BITMAP", 8 => "CF_DIB", 17 => "CF_DIBV5", _ => "#" + f });
            }
            return string.Join(", ", names);
        }

        private static List<string> GetFilesHere()
        {
            var list = new List<string>();
            LastFilesProblem = "";
            bool hdrop = IsClipboardFormatAvailable(CF_HDROP);
            uint shellIds = RegisterClipboardFormatW("Shell IDList Array"), fileNameW = RegisterClipboardFormatW("FileNameW");
            bool shellHint = IsClipboardFormatAvailable(shellIds) || IsClipboardFormatAvailable(fileNameW);
            if (!hdrop && !shellHint) return list;
            if (!Open()) { LastFilesProblem = "appunti occupati da un altro programma (OpenClipboard errore " + Marshal.GetLastWin32Error() + ")"; return list; }
            try
            {
                IntPtr h = hdrop ? GetClipboardData(CF_HDROP) : IntPtr.Zero;
                if (h == IntPtr.Zero && IsClipboardFormatAvailable(fileNameW))
                {
                    // un solo file, senza CF_HDROP: il nome completo in FileNameW
                    IntPtr fn = GetClipboardData(fileNameW);
                    IntPtr p = fn == IntPtr.Zero ? IntPtr.Zero : GlobalLock(fn);
                    if (p != IntPtr.Zero)
                    {
                        string? one = Marshal.PtrToStringUni(p);
                        GlobalUnlock(fn);
                        if (!string.IsNullOrEmpty(one)) { list.Add(one); return list; }
                    }
                }
                if (h == IntPtr.Zero)
                {
                    LastFilesProblem = (hdrop ? $"CF_HDROP annunciato ma non consegnato (errore {Marshal.GetLastWin32Error()})" : "file della shell senza CF_HDROP") + " · formati: " + Formats();
                    return list;
                }
                uint n = DragQueryFileW(h, 0xFFFFFFFF, null, 0);
                for (uint i = 0; i < n; i++)
                {
                    uint len = DragQueryFileW(h, i, null, 0);
                    var sb = new StringBuilder((int)len + 1);
                    DragQueryFileW(h, i, sb, len + 1);
                    list.Add(sb.ToString());
                }
                if (list.Count == 0) LastFilesProblem = "CF_HDROP vuoto · formati: " + Formats();
            }
            catch (Exception ex) { LastFilesProblem = "lettura non riuscita: " + ex.Message; }
            finally { CloseClipboard(); }
            return list;
        }

        /// <summary>File negli appunti come li mette Esplora file (CF_HDROP + «copia»): pronti per Ctrl+V.</summary>
        private static bool SetFilesHere(List<string> paths, bool move)
        {
            if (paths.Count == 0 || !Open()) return false;
            try
            {
                EmptyClipboard();
                string joined = string.Join("\0", paths) + "\0\0";
                int bytes = 20 + joined.Length * 2;
                IntPtr h = GlobalAlloc(GMEM_MOVEABLE | 0x40 /* GMEM_ZEROINIT */, (UIntPtr)bytes);
                if (h == IntPtr.Zero) return false;
                IntPtr p = GlobalLock(h);
                Marshal.WriteInt32(p, 0, 20);        // DROPFILES.pFiles: i nomi cominciano dopo la struttura
                Marshal.WriteInt32(p, 16, 1);        // DROPFILES.fWide: nomi in UTF-16
                Marshal.Copy(joined.ToCharArray(), 0, p + 20, joined.Length);
                GlobalUnlock(h);
                if (SetClipboardData(CF_HDROP, h) == IntPtr.Zero) { GlobalFree(h); return false; }
                uint effect = RegisterClipboardFormatW("Preferred DropEffect");
                IntPtr e = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)4);
                if (e != IntPtr.Zero)
                {
                    IntPtr ep = GlobalLock(e);
                    Marshal.WriteInt32(ep, move ? 2 : 1);   // DROPEFFECT_MOVE (file trascinati: vanno dove li lasci) o COPY
                    GlobalUnlock(e);
                    if (SetClipboardData(effect, e) == IntPtr.Zero) GlobalFree(e);
                }
                return true;
            }
            finally { CloseClipboard(); }
        }
        public static bool SetText(string text) => OnClipThread(() => SetTextHere(text));

        /// <summary>Finestra invisibile (solo messaggi): serve come proprietaria degli appunti per poterli scrivere.</summary>
        private static IntPtr Owner()
        {
            if (_wnd == IntPtr.Zero) _wnd = CreateWindowExW(0, "STATIC", "IP-DESK-CTRL appunti", 0, 0, 0, 0, 0, new IntPtr(-3) /* HWND_MESSAGE */, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            return _wnd;
        }

        private static bool Open()
        {
            var owner = Owner();
            for (int i = 0; i < 10; i++)
            {
                if (OpenClipboard(owner)) return true;
                Thread.Sleep(30);          // un altro programma li sta usando
            }
            return false;
        }

        private static string? GetTextHere()
        {
            if (!IsClipboardFormatAvailable(CF_UNICODETEXT) || !Open()) return null;
            try
            {
                IntPtr h = GetClipboardData(CF_UNICODETEXT);
                if (h == IntPtr.Zero) return null;
                IntPtr p = GlobalLock(h);
                if (p == IntPtr.Zero) return null;
                try { return Marshal.PtrToStringUni(p); }
                finally { GlobalUnlock(h); }
            }
            finally { CloseClipboard(); }
        }

        private static bool SetTextHere(string text)
        {
            if (!Open()) return false;
            try
            {
                EmptyClipboard();
                int bytes = (text.Length + 1) * 2;
                IntPtr h = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)bytes);
                if (h == IntPtr.Zero) return false;
                IntPtr p = GlobalLock(h);
                Marshal.Copy(text.ToCharArray(), 0, p, text.Length);
                Marshal.WriteInt16(p, text.Length * 2, 0);
                GlobalUnlock(h);
                if (SetClipboardData(CF_UNICODETEXT, h) == IntPtr.Zero) { GlobalFree(h); return false; }
                return true;
            }
            finally { CloseClipboard(); }
        }
    }

    /// <summary>
    /// Programma su Windows: testo con Avalonia, file con le funzioni di Windows (CF_HDROP), perché gli appunti
    /// di Avalonia su Windows non leggono e non scrivono in modo affidabile i file copiati in Esplora file.
    /// </summary>
    [SupportedOSPlatform("windows")]
    public sealed class WindowsClipboard : IClipboardBridge
    {
        private readonly IClipboardBridge _text;
        public WindowsClipboard(IClipboardBridge text) { _text = text; }

        public Task<string?> GetTextAsync() => _text.GetTextAsync();
        public Task SetTextAsync(string text) => _text.SetTextAsync(text);
        public Task<List<string>> GetFilesAsync() => Task.Run(() => { try { return WinClip.GetFiles(); } catch { return new List<string>(); } });
        public Task<bool> SetFilesAsync(List<string> paths) => SetFilesAsync(paths, false);
        public Task<bool> SetFilesAsync(List<string> paths, bool move) => Task.Run(() => { try { return paths.Count > 0 && WinClip.SetFiles(paths, move); } catch { return false; } });
        public Task<uint> SequenceAsync() => Task.FromResult(WinClip.Sequence());
        public Task<byte[]?> GetImageAsync() => Task.Run(() => WinClip.GetImageBmp() is byte[] b ? ClipImage.BmpToPng(b) : null);
        public Task<bool> SetImageAsync(byte[] png) => Task.Run(() => ClipImage.PngToBmp(png) is byte[] b && WinClip.SetImageBmp(b));
    }

    /// <summary>Servizio: appunti dell'utente attraverso il processo di supporto (testo e file).</summary>
    public sealed class HelperClipboard : IClipboardBridge
    {
        public Task<string?> GetTextAsync() => Task.Run(() =>
        {
            var c = WinHelper.Current;
            if (c == null) return (string?)null;
            var (st, data) = c.Ask(WinHelper.CmdClipGet);
            return st == 0 ? Encoding.UTF8.GetString(data) : null;
        });

        // (miglioria di Claude) se gli appunti dell'utente sono occupati da un altro programma si riprova; se non va,
        // l'errore finisce nel registro invece di risultare «messo negli appunti»
        public Task SetTextAsync(string text) => Task.Run(() =>
        {
            // (miglioria di Claude) all'inizio della sessione il testo del visore arriva un attimo prima che il processo
            // di supporto sia collegato: lo si aspetta fino a 15 s invece di scartare il testo (4 volte il 27/12)
            for (int w = 0; w < 60 && WinHelper.Current is not { Alive: true }; w++) Thread.Sleep(250);
            byte st = 255;
            for (int i = 0; i < 4; i++)
            {
                var c = WinHelper.Current;
                if (c == null) throw new InvalidOperationException("processo di supporto nella sessione dell'utente non attivo");
                st = c.Ask(WinHelper.CmdClipSet, w => w.Write(text)).status;
                if (st == 0) return;
                Thread.Sleep(150);
            }
            throw new InvalidOperationException(st == 255 ? "processo di supporto non raggiungibile" : "appunti occupati da un altro programma");
        });

        public Task<uint> SequenceAsync() => Task.Run(() =>
        {
            var c = WinHelper.Current;
            if (c == null) return 0u;
            var (st, data) = c.Ask(WinHelper.CmdClipSeq);
            return st == 0 && data.Length >= 4 ? BitConverter.ToUInt32(data, 0) : 0u;
        });

        public Task<byte[]?> GetImageAsync() => Task.Run(() =>
        {
            var c = WinHelper.Current;
            if (c == null) return (byte[]?)null;
            var (st, data) = c.Ask(WinHelper.CmdClipImgGet);
            return st == 0 && data.Length > 54 ? ClipImage.BmpToPng(data) : null;
        });

        public Task<bool> SetImageAsync(byte[] png) => Task.Run(() =>
        {
            var c = WinHelper.Current;
            var bmp = ClipImage.PngToBmp(png);
            if (c == null || bmp == null) return false;
            return c.Ask(WinHelper.CmdClipImgSet, w => { w.Write(bmp.Length); w.Write(bmp); }).status == 0;
        });

        public Task<List<string>> GetFilesAsync() => Task.Run(() =>
        {
            var list = new List<string>();
            var c = WinHelper.Current;
            if (c == null) return list;
            var (st, data) = c.Ask(WinHelper.CmdClipFiles);
            if (st == 2) throw new IOException("processo di sistema: " + Encoding.UTF8.GetString(data));
            if (st != 0 || data.Length < 4) return list;
            var r = new BinaryReader(new MemoryStream(data));
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++) list.Add(r.ReadString());
            return list;
        });

        public Task<bool> SetFilesAsync(List<string> paths) => SetFilesAsync(paths, false);
        public Task<bool> SetFilesAsync(List<string> paths, bool move) => Task.Run(() =>
        {
            var c = WinHelper.Current;
            if (c == null || paths.Count == 0) return false;
            var (st, _) = c.Ask(WinHelper.CmdClipSetFiles, w => { w.Write(move ? -paths.Count : paths.Count); foreach (var p in paths) w.Write(p); });
            return st == 0;
        });
    }

    /// <summary>Lato programma dell'utente: parla con il processo di supporto, una richiesta alla volta.</summary>
    public sealed class HelperClient : IDisposable
    {
        private readonly NamedPipeClientStream _pipe;
        private readonly BinaryReader _r;
        private readonly BinaryWriter _w;
        private readonly object _lock = new();
        public bool Alive { get; private set; } = true;

        // (miglioria di Claude) 31/12/2026: se il processo di supporto resta appeso dentro una richiesta (cattura,
        // appunti, risoluzione…), chi aspettava il lucchetto restava fermo per sempre: i comandi di mouse e tastiera
        // bloccavano la ricezione della sessione (anche l'«arrivederci» di chi comanda) e la chiusura si fermava qui,
        // così «Disconnetti» non chiudeva niente e il riquadro «comandato da» restava (video di IK0NHT, 31/12/2026).
        // Ora nessuno aspetta all'infinito: mouse e tastiera si saltano, la richiesta dopo 20 s dichiara il processo
        // perso (riparte da solo con Revive) e la chiusura non aspetta il saluto.
        private const int SendWaitMs = 2000, AskWaitMs = 20000, ByeWaitMs = 2000;
        private volatile bool _stuck;
        private int _stuckNoted;
        private readonly int _pid;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeServerProcessId(SafeHandle pipe, out uint processId);

        public HelperClient(NamedPipeClientStream pipe)
        {
            _pipe = pipe;
            _r = new BinaryReader(pipe);
            _w = new BinaryWriter(pipe);
            // (miglioria di Claude) il numero del processo di supporto, per chiuderlo se resta appeso (si legge
            // adesso, a pipe ferma: più tardi una lettura appesa bloccherebbe anche questa richiesta)
            if (OperatingSystem.IsWindows())
                try { if (GetNamedPipeServerProcessId(pipe.SafePipeHandle, out uint pid)) _pid = (int)pid; } catch { }
        }

        private static byte[] Payload(Action<BinaryWriter> f)
        {
            var ms = new MemoryStream();
            f(new BinaryWriter(ms));
            return ms.ToArray();
        }

        private void WriteFrame(byte cmd, byte[] p) { _w.Write(cmd); _w.Write(p.Length); _w.Write(p); _w.Flush(); }

        private void NoteStuck(string what)
        {
            if (Interlocked.Exchange(ref _stuckNoted, 1) == 0)
                SessionLog.Write($"AIUTO il processo di sistema non risponde ({what}): non aspetto oltre");
        }

        public void Send(byte cmd, Action<BinaryWriter>? f = null)
        {
            if (!Alive) return;
            byte[] p = f == null ? Array.Empty<byte>() : Payload(f);
            // già visto appeso: i movimenti non aspettano (ognuno fermerebbe la ricezione), tasti e pulsanti poco
            int wait = !_stuck ? SendWaitMs : cmd == WinHelper.CmdMove || cmd == WinHelper.CmdWheel ? 0 : 300;
            if (!Monitor.TryEnter(_lock, wait)) { _stuck = true; NoteStuck("comando " + cmd + " saltato"); return; }
            try
            {
                _stuck = false;
                try { WriteFrame(cmd, p); }
                catch { Alive = false; }
            }
            finally { Monitor.Exit(_lock); }
        }

        /// <summary>Richiesta con risposta: (esito, dati). Esito 255 = processo di supporto perso.</summary>
        public (byte status, byte[] data) Ask(byte cmd, Action<BinaryWriter>? f = null)
        {
            if (!Alive) return (255, Array.Empty<byte>());
            byte[] p = f == null ? Array.Empty<byte>() : Payload(f);
            // un'altra richiesta è ferma da troppo: il processo di supporto è appeso, lo si dà per perso (riparte con Revive)
            if (!Monitor.TryEnter(_lock, AskWaitMs)) { NoteStuck("richiesta " + cmd + " in attesa da 20 s"); Alive = false; return (255, Array.Empty<byte>()); }
            try
            {
                WriteFrame(cmd, p);
                byte st = _r.ReadByte();
                int len = _r.ReadInt32();
                return (st, len > 0 ? _r.ReadBytes(len) : Array.Empty<byte>());
            }
            catch { Alive = false; return (255, Array.Empty<byte>()); }
            finally { Monitor.Exit(_lock); }
        }

        public void Dispose()
        {
            // il saluto solo se il lucchetto si libera presto: con una richiesta appesa non si aspetta
            bool got = Monitor.TryEnter(_lock, ByeWaitMs);
            try
            {
                if (got && Alive) { try { WriteFrame(WinHelper.CmdBye, Array.Empty<byte>()); } catch { } }
            }
            finally { if (got) Monitor.Exit(_lock); }
            Alive = false;
            if (!got) KillStuck();
            try { _pipe.Dispose(); } catch { }
        }

        /// <summary>(miglioria di Claude) Processo di supporto appeso: lo si chiude, così la richiesta ferma finisce.</summary>
        private void KillStuck()
        {
            if (_pid <= 0 || _pid == Environment.ProcessId || !OperatingSystem.IsWindows()) return;
            try
            {
                using var proc = Process.GetProcessById(_pid);
                proc.Kill();
                SessionLog.Write($"AIUTO processo di sistema appeso (pid {_pid}) chiuso: ne parte uno nuovo quando serve");
            }
            catch (Exception ex) { SessionLog.Write($"AIUTO processo di sistema appeso (pid {_pid}) non chiuso: " + ex.Message); }
        }
    }

    /// <summary>Schermo attraverso il processo di supporto (vede anche UAC e la schermata di blocco).</summary>
    public sealed class HelperScreen : IScreenSource
    {
        private HelperClient _orig;
        /// <summary>Il processo di supporto attuale (dopo una ripartenza è un altro).</summary>
        private HelperClient _c
        {
            get
            {
                var cur = WinHelper.Current;
                if (cur != null && cur.Alive && cur != _orig) { _orig = cur; Note = ""; }
                if (!_orig.Alive) WinHelper.Revive();
                return _orig;
            }
        }
        private WindowsScreen? _fallback;
        public string Note { get; private set; } = "";

        public HelperScreen(HelperClient c) { _orig = c; }

        private WindowsScreen Fallback()
        {
            Note = "Il processo di sistema di IP-DESK-CTRL si è chiuso: UAC e schermata di blocco non sono più visibili.";
            return _fallback ??= new WindowsScreen();
        }

        public List<MonitorInfo> Monitors()
        {
            if (!_c.Alive) return Fallback().Monitors();
            var (st, d) = _c.Ask(WinHelper.CmdMonitors);
            if (st != 0) return Fallback().Monitors();
            var r = new BinaryReader(new MemoryStream(d));
            int n = r.ReadInt32();
            var list = new List<MonitorInfo>();
            for (int i = 0; i < n; i++) list.Add(new MonitorInfo(r.ReadString(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadBoolean()));
            return list;
        }

        public bool Capture(MonitorInfo area, Frame into)
        {
            if (!_c.Alive) { var f = Fallback(); bool ok = f.Capture(area, into); if (f.Note.Length > 0) Note = f.Note; return ok; }
            var (st, d) = _c.Ask(WinHelper.CmdCapture, w => { w.Write(area.Name); w.Write(area.X); w.Write(area.Y); w.Write(area.W); w.Write(area.H); });
            if (st != 0)
            {
                Note = st == 255 ? "" : Encoding.UTF8.GetString(d);
                return false;
            }
            int width = BitConverter.ToInt32(d, 0), height = BitConverter.ToInt32(d, 4);
            into.Ensure(width, height);
            Buffer.BlockCopy(d, 8, into.Data, 0, Math.Min(into.Data.Length, d.Length - 8));
            Note = "";
            return true;
        }

        public (int x, int y)? Cursor()
        {
            if (!_c.Alive) return _fallback?.Cursor();
            var (st, d) = _c.Ask(WinHelper.CmdCursor);
            if (st != 0 || d.Length < 9) return null;
            return d[0] != 0 ? (BitConverter.ToInt32(d, 1), BitConverter.ToInt32(d, 5)) : null;
        }

        public void Dispose() => _fallback?.Dispose();
    }

    /// <summary>Mouse e tastiera attraverso il processo di supporto; Ctrl+Alt+Canc lo genera il servizio.</summary>
    public sealed class HelperInput : IInputSink
    {
        private HelperClient _orig;
        private HelperClient _c
        {
            get
            {
                var cur = WinHelper.Current;
                if (cur != null && cur.Alive && cur != _orig) _orig = cur;
                if (!_orig.Alive) WinHelper.Revive();
                return _orig;
            }
        }
        private bool _ctrl, _alt;
        public string Note => _c.Alive ? "" : "Il processo di sistema di IP-DESK-CTRL si è chiuso: mouse e tastiera non arrivano più.";

        public HelperInput(HelperClient c) { _orig = c; }

        public void MoveTo(int x, int y) => _c.Send(WinHelper.CmdMove, w => { w.Write(x); w.Write(y); });
        public void Button(int button, bool down) => _c.Send(WinHelper.CmdButton, w => { w.Write(button); w.Write(down); });
        public void Wheel(int dx, int dy) => _c.Send(WinHelper.CmdWheel, w => { w.Write(dx); w.Write(dy); });

        public void Key(int evdev, bool down)
        {
            if (evdev == KeyMap.LeftCtrl || evdev == KeyMap.RightCtrl) _ctrl = down;
            if (evdev == KeyMap.LeftAlt || evdev == KeyMap.RightAlt) _alt = down;
            // Windows ignora il Ctrl+Alt+Canc simulato: lo chiede il servizio con SendSAS
            if (evdev == KeyMap.Delete && down && _ctrl && _alt) { WinHelper.SecureAttention(); return; }
            _c.Send(WinHelper.CmdKey, w => { w.Write(evdev); w.Write(down); });
        }

        public void Text(string text) => _c.Send(WinHelper.CmdText, w => w.Write(text));

        public void Dispose() { }
    }
}
