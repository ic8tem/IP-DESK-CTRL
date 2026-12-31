using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using IpDeskCtrl.Net;
using IpDeskCtrl.Net.Udp;

namespace IpDeskCtrl.Core
{
    /// <summary>Errore da mostrare all'utente così com'è.</summary>
    public sealed class PeerException : Exception { public PeerException(string m) : base(m) { } }

    /// <summary>Richiesta in arrivo, da far accettare all'utente.</summary>
    public sealed record IncomingInfo(string Number, string Alias, string Os, string PcName, string Version, string Fingerprint, bool Known)
    {
        /// <summary>Il PC è già comandato da un altro: questo può solo guardare (0.5.1+). Controller = chi comanda.</summary>
        public bool Observer { get; init; }
        public string Controller { get; init; } = "";
    }
    /// <summary>Why: motivo del rifiuto da mostrare all'altro PC ("" = «richiesta rifiutata»).</summary>
    public sealed record IncomingDecision(bool Accept, bool AllowInput, bool AlwaysAllow, string Why = "");

    /// <summary>
    /// Il «nodo» di questo PC, sempre attivo in entrambi i ruoli, senza che l'utente scelga nulla:
    ///   • come HOST apre una porta (TCP e UDP con lo stesso numero) sul router con UPnP, la verifica
    ///     dall'esterno, lascia indirizzo e porta firmati sul canale MQTT del proprio numero e ascolta;
    ///   • come VISORE cerca il numero sui broker, si collega diretto (internet o rete locale) e, se non ci
    ///     riesce, chiede sul broker il collegamento inverso: è l'host a collegarsi alla porta del visore;
    ///     se anche questo non passa, scambia i candidati UDP sul broker e fa tutto su UDP (perforazione
    ///     del NAT + trasporto affidabile), con lo stesso handshake cifrato.
    /// Ruolo e sicurezza li decide l'handshake di <see cref="SecureLink"/>.
    /// </summary>
    public sealed class Peer : IDisposable
    {
        public Identity Me { get; }
        public AppSettings S { get; }

        private readonly CancellationTokenSource _life = new();
        private PortManager? _pm;
        private TcpListener? _listener, _listener6;
        private long _pcpAt;                 // ultima richiesta PCP per il varco IPv6
        private int _extPort, _localPort;
        private bool _reachable;
        private IPAddress? _publicIp;
        private HostRendezvous? _rdv;
        private Task? _rdvTask;
        private OutboundProbe.Result? _outbound;
        private readonly ConcurrentDictionary<string, TaskCompletionSource<SecureLink>> _waitReverse = new();
        private readonly ConcurrentDictionary<string, (string number, TaskCompletionSource<UdpCandidates> tcs)> _waitUdp = new();
        private readonly ConcurrentDictionary<string, DateTime> _seenRequests = new();
        private readonly ConcurrentDictionary<string, bool> _dialing = new();
        private readonly SemaphoreSlim _portLock = new(1, 1);
        private HostSession? _host;
        private readonly object _hostLock = new();

        public string Status { get; private set; } = L.T("Avvio…");
        public string Detail { get; private set; } = "";
        public bool Ready { get; private set; }
        public int Brokers => _rdv?.ConnectedBrokers ?? 0;
        public bool UpnpOk => _pm?.UpnpAvailable == true;
        public bool Reachable => _reachable;
        public int ExternalPort => _extPort;
        public int LocalPort => _localPort;
        public IPAddress? PublicIp => _publicIp;
        public HostSession? CurrentHost { get { lock (_hostLock) return _host; } }
        /// <summary>
        /// Windows con il servizio: questo programma si collega solo ad altri PC. Indirizzo, richieste in arrivo
        /// e collegamenti verso questo PC li gestisce il servizio (che ha lo stesso numero).
        /// </summary>
        public bool ViewerOnly { get; init; }

        public event Action? StatusChanged;
        public event Action<HostSession>? HostStarted;
        public event Action<HostSession, string>? HostEnded;
        /// <summary>Chiede all'utente se accettare; impostato dall'interfaccia.</summary>
        public Func<IncomingInfo, CancellationToken, Task<IncomingDecision>>? AskAccept;

        public Peer(Identity me, AppSettings s)
        {
            Me = me;
            S = s;
        }

        private void SetStatus(string status, string detail = "")
        {
            Status = status;
            Detail = detail;
            StatusChanged?.Invoke();
        }

        private static void Log(string s) => SessionLog.Write(s);

        // =================================================================== avvio

        public void Start() => _ = Task.Run(() => StartAsync(_life.Token));

        private CancellationTokenSource? _rdvCts;

        /// <summary>Si collega ai broker MQTT dell'elenco (all'avvio e quando l'elenco cambia).</summary>
        private void StartRendezvous(CancellationToken life)
        {
            _rdvCts?.Cancel();
            _rdvCts = CancellationTokenSource.CreateLinkedTokenSource(life);
            var ct = _rdvCts.Token;
            var rdv = new HostRendezvous(Me, S.MqttBrokers) { Log = Log, Publish = !ViewerOnly, AcceptRequests = !ViewerOnly };
            rdv.RequestReceived += r => _ = Task.Run(() => OnRequestAsync(r, life));
            rdv.NoteReceived += n => _ = Task.Run(() => OnNoteAsync(n, life));
            _rdv = rdv;
            _rdvTask = Task.Run(() => rdv.RunAsync(ct));
        }

        /// <summary>Nuovo elenco di broker MQTT: si salva e ci si ricollega subito.</summary>
        /// <summary>Nuove porte scelte dall'utente: si salvano e la porta si riapre subito provando quelle.</summary>
        public void SetManualPorts(int p1, int p2)
        {
            S.ManualPort1 = p1 is > 0 and < 65536 ? p1 : 0;
            S.ManualPort2 = p2 is > 0 and < 65536 && p2 != p1 ? p2 : 0;
            S.Save();
            Log($"PORTE porte scelte dall'utente: {(S.ManualPort1 > 0 ? S.ManualPort1 : "nessuna")}" + (S.ManualPort2 > 0 ? $", {S.ManualPort2}" : ""));
            if (!Ready || ViewerOnly) return;      // con il servizio di Windows le porte le apre il servizio
            var ct = _life.Token;
            _ = Task.Run(async () =>
            {
                await _portLock.WaitAsync(ct);
                try { await OpenPortAsync(null, ct); Announce(); ShowNetworkStatus(); }
                catch { }
                finally { _portLock.Release(); }
            }, ct);
        }

        /// <summary>
        /// Porte scelte dall'utente (inoltro manuale sul router, o porte che il router lascia passare): stessa porta
        /// dentro e fuori. Con UPnP si chiede anche al router di aprirle. Vale la prima raggiungibile da internet.
        /// </summary>
        private async Task<bool> TryManualPortsAsync(bool upnp, CancellationToken ct)
        {
            if (ViewerOnly) return false;
            foreach (int port in new[] { S.ManualPort1, S.ManualPort2 })
            {
                if (port <= 0 || ct.IsCancellationRequested) continue;
                bool mapped = upnp && await _pm!.OpenFixedAsync(Open.Nat.Protocol.Tcp, port, port, "IP-DESK-CTRL");
                if (!Listen(port))
                {
                    Log($"PORTE porta scelta {port}: già usata da un altro programma di questo PC");
                    if (mapped) await _pm!.ClosePortAsync(port);
                    continue;
                }
                if (mapped) await _pm!.OpenFixedAsync(Open.Nat.Protocol.Udp, port, port, "IP-DESK-CTRL (UDP)");
                bool? reach = await ProbeOwnAsync(port, ct);
                if (reach != false)
                {
                    _extPort = port; _localPort = port; _reachable = true;
                    Log($"PORTE uso la porta scelta {port}" + (mapped ? " (aperta anche con UPnP)" : " (inoltro manuale sul router)"));
                    return true;
                }
                Log($"PORTE la porta scelta {port} non è raggiungibile da internet: controlla l'inoltro sul router verso questo PC");
                StopListen();
                if (mapped) await _pm!.ClosePortAsync(port);
            }
            return false;
        }

        public void SetBrokers(List<string> brokers)
        {
            S.MqttBrokers = brokers.Count > 0 ? brokers : AppSettings.DefaultBrokers.ToList();
            S.Save();
            Log("MQTT nuovo elenco di broker: " + string.Join(", ", S.MqttBrokers));
            StartRendezvous(_life.Token);
            if (Ready) Announce();
        }

        private async Task StartAsync(CancellationToken ct)
        {
            try
            {
                SessionLog.Write($"AVVIO IP-DESK-CTRL {AppVersion.Text} · {AppVersion.Os} · numero {Identity.Format(Me.Number)}" + ElevatedNote());
                StartRendezvous(ct);

                SetStatus(L.T("Apro la porta sul router…"));
                await _portLock.WaitAsync(ct);
                try { await OpenPortAsync(null, ct); }
                finally { _portLock.Release(); }
                Ready = true;
                Announce();
                ShowNetworkStatus();

                _ = Task.Run(async () =>
                {
                    _outbound = await OutboundProbe.RunAsync(Log, ct);
                }, ct);
                _ = Task.Run(() => WatchAsync(ct), ct);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                ErrorLog.Write(ex.ToString());
                SetStatus(L.T("Errore di rete: ") + ex.Message);
            }
        }

        private void ShowNetworkStatus()
        {
            string where = _publicIp == null ? L.T("IP pubblico sconosciuto") : $"IP {_publicIp}";
            if (ViewerOnly) { SetStatus(L.T("Pronto: i collegamenti a questo PC li riceve il servizio di Windows"), where); return; }
            if (_extPort == 0) SetStatus(L.T("Pronto solo per collegarti ad altri PC"), L.T("nessuna porta in ascolto"));
            else if (_reachable) SetStatus(L.T("Pronto: raggiungibile da internet"), L.F("{0} · porta {1}", where, _extPort) + (UpnpOk ? L.T(" (UPnP)") : ""));
            else SetStatus(L.T("Pronto (porta non raggiungibile da internet: si useranno il collegamento inverso e la rete locale)"),
                           L.F("{0} · porta {1}", where, _extPort) + (UpnpOk ? L.T(" (UPnP)") : L.T(" · UPnP non disponibile sul router")));
        }

        /// <summary>Ogni 5 minuti controlla l'IP pubblico; se cambia lo ripubblica.</summary>
        private async Task WatchAsync(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                try { await Task.Delay(TimeSpan.FromMinutes(5), ct); } catch { break; }
                try
                {
                    var ip = _pm != null ? await _pm.RefreshExternalIpAsync(ct) : await PortManager.GetPublicIpAsync(ct);
                    if (ip != null && !ip.Equals(_publicIp))
                    {
                        Log($"PORTE IP pubblico cambiato: {_publicIp} → {ip}");
                        _publicIp = ip;
                        Announce();
                        ShowNetworkStatus();
                    }
                }
                catch { }
            }
        }

        // =================================================================== porta

        // (miglioria di Claude) router senza UPnP, NAT-PMP né PCP: la ricerca del router (fino a 21 s), PCP e la prova
        // esterna della porta si ripetevano a ogni tentativo di collegamento (giro 2, porte invertite) e a ogni
        // ricollegamento automatico, con lo stesso esito: per 15 minuti lo si ricorda.
        private DateTime _noRouterUntil, _noPcpUntil, _probeFailUntil;
        private static readonly TimeSpan RouterMemory = TimeSpan.FromMinutes(15);

        /// <summary>
        /// Apre la porta: con UPnP una porta casuale (TCP e UDP con lo stesso numero) verificata dall'esterno
        /// (ifconfig.co, portchecker.io); se non è raggiungibile ne prova un'altra (fino a 6). Senza UPnP usa
        /// una porta locale: funziona con DMZ, inoltro manuale o sulla stessa rete locale.
        /// preferred: porte esterne da provare per prime (rete del visore che lascia uscire solo 443, 80…).
        /// </summary>
        private async Task OpenPortAsync(List<int>? preferred, CancellationToken ct)
        {
            await ClosePortAsync();
            _pm ??= new PortManager { Log = Log };
            if (!_pm.UpnpAvailable)
            {
                if (DateTime.UtcNow >= _noRouterUntil)
                {
                    await _pm.DiscoverAsync(ct);
                    if (!_pm.UpnpAvailable && !ct.IsCancellationRequested) _noRouterUntil = DateTime.UtcNow + RouterMemory;
                }
                else Log("PORTE router senza UPnP né NAT-PMP (cercato da poco): non ripeto la ricerca");
            }
            _publicIp = _pm.ExternalIp ?? await PortManager.GetPublicIpAsync(ct);
            bool upnp = _pm.UpnpAvailable;
            // doppio NAT / CGNAT: il router di casa apre la porta, ma davanti c'è un altro router che la blocca.
            // Provare altre porte non serve (e fa rifiutare le verifiche esterne per troppe richieste): una sola.
            bool doubleNat = upnp && _pm.CgnatSuspected;
            if (doubleNat) Log("PORTE doppio NAT o CGNAT: provo una sola porta; se non è raggiungibile restano rete locale, collegamento inverso e UDP");

            if (preferred is not { Count: > 0 } && await TryManualPortsAsync(upnp, ct)) return;

            if (preferred is { Count: > 0 } && upnp && !doubleNat)
            {
                foreach (int ext in preferred)
                {
                    int inner = _pm.PickLocalPort();
                    if (inner == 0 || !await _pm.OpenFixedAsync(Open.Nat.Protocol.Tcp, ext, inner, "IP-DESK-CTRL")) continue;
                    if (!Listen(inner)) { await _pm.ClosePortAsync(ext); continue; }
                    await _pm.OpenFixedAsync(Open.Nat.Protocol.Udp, ext, inner, "IP-DESK-CTRL (UDP)");
                    bool? reach = await ProbeOwnAsync(ext, ct);
                    if (reach == false) { StopListen(); await _pm.ClosePortAsync(ext); continue; }
                    _extPort = ext; _localPort = inner; _reachable = true;
                    Log($"PORTE porta esterna {ext} (scelta per la rete del visore) → porta {inner} di questo PC");
                    return;
                }
                Log("PORTE nessuna delle porte richieste dal visore è apribile: torno a una porta casuale");
            }
            if (preferred is { Count: > 0 } && await TryManualPortsAsync(upnp, ct)) return;

            int tries = upnp && !doubleNat ? 6 : 1;
            for (int i = 1; i <= tries && !ct.IsCancellationRequested; i++)
            {
                int p = upnp ? await _pm.OpenRandomPortAsync("IP-DESK-CTRL", ct) : _pm.PickLocalPort();
                if (p == 0) break;
                if (!Listen(p)) { if (upnp) await _pm.ClosePortAsync(p); continue; }
                if (upnp) await _pm.OpenUdpAsync(p, "IP-DESK-CTRL (UDP)");
                if (!upnp && i == 1 && await TryPcp4Async(p, ct)) { }
                else if (!upnp) Log($"PORTE router senza UPnP: uso la porta locale {p} (va bene con DMZ, inoltro manuale o sulla rete locale)");
                bool? reach;
                if (!upnp && DateTime.UtcNow < _probeFailUntil)
                {
                    reach = false;      // (miglioria di Claude) prova esterna fallita da poco con lo stesso router: non la ripeto
                    Log($"PORTE porta {p}: prova esterna non ripetuta (non raggiungibile da internet pochi minuti fa)");
                }
                else
                {
                    reach = await ProbeOwnAsync(p, ct);
                    if (!upnp && reach == false && !ct.IsCancellationRequested) _probeFailUntil = DateTime.UtcNow + RouterMemory;
                }
                if (reach != false || i == tries)
                {
                    _extPort = p; _localPort = p; _reachable = reach != false;
                    if (!_reachable) Log($"PORTE la porta {p} non è raggiungibile da internet: la tengo per la rete locale e il collegamento inverso");
                    return;
                }
                Log($"PORTE la porta {p} è aperta sul router ma non raggiungibile da internet: ne provo un'altra ({i}/{tries})");
                StopListen();
                await _pm.ClosePortAsync(p);
            }
            if (_extPort == 0)
            {
                int p = _pm.PickLocalPort();
                if (p > 0 && Listen(p)) { _extPort = p; _localPort = p; _reachable = false; }
            }
        }

        /// <summary>Router senza UPnP né NAT-PMP: ultima prova con PCP (stessa porta fuori e dentro).</summary>
        private async Task<bool> TryPcp4Async(int port, CancellationToken ct)
        {
            if (DateTime.UtcNow < _noPcpUntil) return false;      // (miglioria di Claude) non risponde da poco: non si riprova
            if (!IPAddress.TryParse(LanIp(), out var lan)) return false;
            var gw = Net.Ipv6.Gateway4(lan);
            if (gw == null) return false;
            var r = await Net.Pcp.MapAsync(gw, lan, Net.Pcp.Tcp, port, port, 7200, ct);
            if (r == null) { Log($"PORTE il router ({gw}) non risponde nemmeno a PCP"); if (!ct.IsCancellationRequested) _noPcpUntil = DateTime.UtcNow + RouterMemory; return false; }
            if (!r.Ok) { Log($"PORTE PCP: il router rifiuta la porta ({Net.Pcp.Describe(r.ResultCode)})"); return false; }
            Log($"PORTE porta aperta dal router con PCP: esterna {r.ExternalIp}:{r.ExternalPort} → {port} di questo PC");
            await Net.Pcp.MapAsync(gw, lan, Net.Pcp.Udp, port, port, 7200, ct);
            return r.ExternalPort == port;
        }

        private bool Listen(int port)
        {
            try
            {
                var l = new TcpListener(IPAddress.Any, port);
                l.Start();
                _listener = l;
                _ = Task.Run(() => AcceptLoopAsync(l, _life.Token));
                // anche in IPv6, sulla stessa porta (se il PC ha un indirizzo IPv6 globale)
                if (Net.Ipv6.Global() != null)
                {
                    try
                    {
                        var l6 = new TcpListener(IPAddress.IPv6Any, port);
                        l6.Server.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.IPv6Only, true);
                        l6.Start();
                        _listener6 = l6;
                        _ = Task.Run(() => AcceptLoopAsync(l6, _life.Token));
                        _pcpAt = 0;
                    }
                    catch (Exception ex) { Log($"PORTE ascolto IPv6 sulla porta {port} non riuscito: {ex.Message}"); }
                }
                return true;
            }
            catch (Exception ex)
            {
                Log($"PORTE ascolto sulla porta {port} non riuscito: {ex.Message}");
                return false;
            }
        }

        private void StopListen()
        {
            try { _listener?.Stop(); } catch { }
            try { _listener6?.Stop(); } catch { }
            _listener = null; _listener6 = null;
        }

        private async Task ClosePortAsync()
        {
            StopListen();
            if (_pm != null && _extPort > 0) await _pm.ClosePortAsync(_extPort);
            _extPort = 0; _localPort = 0; _reachable = false;
        }

        // (miglioria di Claude) richieste rifiutate: finiscono nell'annuncio, così il telefono del proprietario lo può avvisare
        private long _refusedTicks;
        private int _refusedCount;

        internal void NoteRefused()
        {
            _refusedTicks = DateTime.UtcNow.Ticks;
            _refusedCount++;
            if (Ready) Announce();
        }

        private void Announce()
        {
            if (_rdv == null) return;
            string lan = LanIp();
            var (mac, bc) = WakeOnLan.LocalInfo(lan);
            var v6 = _listener6 != null ? Net.Ipv6.Global() : null;
            _rdv.SetAnnounce(new Net.Announce(AppVersion.Tag, Me.PublicKey, _publicIp?.ToString() ?? "", _extPort, lan, _localPort,
                UpnpOk, _reachable, DateTime.UtcNow.Ticks, AppVersion.Os, mac, bc, v6?.ToString() ?? "", _refusedTicks, _refusedCount));
            if (v6 != null && _localPort > 0 && Environment.TickCount64 - _pcpAt > 50 * 60_000)
            {
                _pcpAt = Environment.TickCount64;
                int port = _localPort;
                _ = Task.Run(() => OpenIpv6PinholeAsync(v6, port, _life.Token));
            }
        }

        /// <summary>
        /// IPv6: chiede al router (PCP) di lasciar entrare i collegamenti sulla porta del programma, per 2 ore
        /// (rinnovato ogni 50 minuti). Molti router non lo sanno fare: allora restano la perforazione UDP e il resto.
        /// </summary>
        private async Task OpenIpv6PinholeAsync(IPAddress v6, int port, CancellationToken ct)
        {
            var gw = Net.Ipv6.Gateway(v6);
            if (gw == null) { Log($"PORTE IPv6 {v6}: router IPv6 non trovato, niente varco PCP"); return; }
            var r = await Net.Pcp.MapAsync(gw, v6, Net.Pcp.Tcp, port, port, 7200, ct);
            if (r == null) Log($"PORTE IPv6 {v6}: il router ({gw}) non risponde a PCP; vale solo se il suo firewall lascia entrare");
            else if (r.Ok) Log($"PORTE IPv6 varco aperto dal router con PCP: [{v6}]:{port} raggiungibile per {r.Lifetime / 60} minuti");
            else Log($"PORTE IPv6 il router rifiuta il varco PCP ({Net.Pcp.Describe(r.ResultCode)})");
            if (r is { Ok: true }) await Net.Pcp.MapAsync(gw, v6, Net.Pcp.Udp, port, port, 7200, ct);
        }

        /// <summary>IP di rete locale della scheda che porta a internet.</summary>
        public static string LanIp()
        {
            try
            {
                using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                s.Connect("8.8.8.8", 53);   // nessun pacchetto parte: serve solo a scegliere la scheda
                if (s.LocalEndPoint is IPEndPoint ep && !IPAddress.IsLoopback(ep.Address)) return ep.Address.ToString();
            }
            catch { }
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address) && PortManager.IsPrivateOrCgnat(ua.Address))
                            return ua.Address.ToString();
                }
            }
            catch { }
            return "";
        }

        // =================================================================== connessioni in arrivo

        /// <summary>
        /// Su Windows: se il programma gira come amministratore lo si scrive all'avvio. Windows non lascia trascinare
        /// file da Esplora risorse (che gira senza privilegi) dentro un programma avviato come amministratore.
        /// </summary>
        private static string ElevatedNote()
        {
            if (!OperatingSystem.IsWindows()) return "";
            try
            {
                using var id = System.Security.Principal.WindowsIdentity.GetCurrent();
                if (id.IsSystem) return " · servizio (SYSTEM)";
                return new System.Security.Principal.WindowsPrincipal(id).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator)
                    ? " · AVVIATO COME AMMINISTRATORE: Windows blocca il trascinamento dei file da Esplora risorse" : "";
            }
            catch { return ""; }
        }

        private int _accepted;
        private long _probingUntil;

        /// <summary>
        /// Verifica esterna della porta, controllando che a rispondere sia davvero questo programma: se i servizi di
        /// verifica dicono «sì» ma qui non è arrivato nessun collegamento, ha risposto un altro apparecchio
        /// (spesso la pagina del router sulla porta 80 o 443) e la porta in realtà non porta a questo PC.
        /// </summary>
        private async Task<bool?> ProbeOwnAsync(int port, CancellationToken ct)
        {
            int before = Volatile.Read(ref _accepted);
            _probingUntil = Environment.TickCount64 + 30_000;
            bool? r;
            try { r = await PortProbe.TcpReachableAsync(port, Log, ct); }
            finally { _probingUntil = Environment.TickCount64 + 3_000; }
            if (r != true) return r;
            for (int i = 0; i < 10 && Volatile.Read(ref _accepted) == before; i++) await Task.Delay(100, ct);
            if (Volatile.Read(ref _accepted) != before) return true;
            Log($"PORTE la porta {port} risponde, ma non è questo programma (forse la pagina del router): la considero chiusa");
            return false;
        }

        private async Task AcceptLoopAsync(TcpListener l, CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient tcp;
                try { tcp = await l.AcceptTcpClientAsync(ct); }
                catch { break; }
                Interlocked.Increment(ref _accepted);
                _ = Task.Run(async () =>
                {
                    try
                    {
                        var link = await SecureLink.HandshakeAsync(tcp, Me, null, null, ct);
                        if (link.MyRole == LinkRole.Host && ViewerOnly)
                        {
                            Log($"SESSIONE {Identity.Format(link.PeerNumber)} si è collegato al programma invece che al servizio: chiuso");
                            link.Dispose();
                        }
                        else if (link.MyRole == LinkRole.Host) StartHost(link);
                        else if (_waitReverse.TryRemove(link.PeerNumber, out var tcs) && tcs.TrySetResult(link)) { }
                        else
                        {
                            Log($"PORTE collegamento inverso inatteso da {Identity.Format(link.PeerNumber)}: chiuso");
                            link.Dispose();
                        }
                    }
                    catch (Exception ex)
                    {
                        // durante la verifica della porta da internet i servizi di prova si collegano e chiudono subito:
                        // non è un collegamento fallito
                        if (Environment.TickCount64 < _probingUntil) { }
                        else Log($"SESSIONE handshake in arrivo non riuscito ({ex.Message})");
                    }
                }, ct);
            }
        }

        /// <summary>Chi guarda soltanto mentre un altro comanda (0.5.1+).</summary>
        private readonly List<HostSession> _observers = new();
        public const int MaxObservers = 4;
        /// <summary>La sessione principale in corso (null se nessuno comanda questo PC).</summary>
        internal HostSession? MainHost { get { lock (_hostLock) return _host; } }

        public IReadOnlyList<HostSession> Observers { get { lock (_hostLock) return _observers.Where(o => o.IsActive).ToList(); } }
        /// <summary>Qualcuno ha cominciato o smesso di guardare.</summary>
        public event Action? ObserversChanged;

        // (miglioria di Claude) chi è collegato insieme ad altri lo sa: a ognuno si manda l'elenco degli altri
        // (le finestre in più dello stesso visore non contano)
        private void TellOthers()
        {
            List<HostSession> all;
            lock (_hostLock) { all = _observers.Where(o => o.IsActive).ToList(); if (_host?.IsActive == true) all.Insert(0, _host); }
            foreach (var h in all)
            {
                var others = all.Where(o => o.PeerNumber != h.PeerNumber).GroupBy(o => o.PeerNumber).Select(g => g.First()).ToList();
                h.SendOthers(others.Select(o => (o.PeerNumber, o.PeerName)).ToList());
            }
        }

        /// <summary>Chiude tutti i collegamenti in arrivo (chi comanda e chi guarda).</summary>
        public void CloseIncoming(string why)
        {
            List<HostSession> others;
            HostSession? main;
            lock (_hostLock) { others = _observers.ToList(); main = _host; }
            // (miglioria di Claude) 31/12/2026: le sessioni si chiudono insieme e si aspetta al massimo 3 s: prima una
            // chiusura appesa fermava le altre e anche chi aveva premuto «Disconnetti» (la finestra o il servizio).
            // Prima gli altri, poi il principale, così il comando non passa a uno che sta già chiudendo.
            var tasks = others.Select(h => Task.Run(() => h.Close(why))).ToList();
            SpinWait.SpinUntil(() => others.All(h => h.IsClosed), 500);
            if (main is HostSession m) tasks.Add(Task.Run(() => m.Close(why)));
            if (tasks.Count > 0) try { Task.WaitAll(tasks.ToArray(), 3000); } catch { }
        }

        private void StartHost(SecureLink link)
        {
            HostSession? busy;
            int others;
            lock (_hostLock) { busy = _host; others = _observers.Count; }
            bool controlled = busy != null && busy.IsActive;
            // PC già comandato: altri possono entrare insieme e comandarlo anche loro (fino a 4 in più),
            // con le stesse regole del primo (conferma, accesso senza conferma, password)
            // (miglioria di Claude) lo stesso visore che apre un altro monitor in una nuova finestra entra sempre
            bool sameViewer = controlled && busy!.PeerNumber.Length > 0 && busy.PeerNumber == link.PeerNumber;
            bool joining = controlled && (S.AllowObservers || sameViewer) && !Platform.IsMobile && others < MaxObservers;
            var hs = new HostSession(this, link, controlled && !joining) { Observer = joining, ControllerNumber = joining ? busy!.PeerNumber : "" };
            if (joining)
            {
                lock (_hostLock) _observers.Add(hs);
                hs.Activated += () => { ObserversChanged?.Invoke(); TellOthers(); };
                hs.Closed += _ => { lock (_hostLock) _observers.Remove(hs); ObserversChanged?.Invoke(); TellOthers(); };
            }
            else if (!controlled) BecomeMain(hs, alreadyActive: false);
            hs.Run(_life.Token);
        }

        /// <summary>
        /// La sessione principale (quella del riquadro «Questo PC è comandato da…»). Se si chiude mentre altri sono
        /// ancora collegati, il primo di loro diventa la principale e il riquadro resta.
        /// </summary>
        private void BecomeMain(HostSession hs, bool alreadyActive)
        {
            lock (_hostLock) _host = hs;
            if (alreadyActive) HostStarted?.Invoke(hs); else hs.Activated += () => HostStarted?.Invoke(hs);
            hs.Closed += reason =>
            {
                HostSession? next = null;
                lock (_hostLock)
                {
                    if (_host != hs) return;
                    _host = null;
                    next = _observers.FirstOrDefault(o => o.IsActive && !o.IsClosed);
                    if (next != null) _observers.Remove(next);
                }
                HostEnded?.Invoke(hs, reason);
                if (next != null)
                {
                    Log($"SESSIONE {Identity.Format(hs.PeerNumber)} è uscito: resta {Identity.Format(next.PeerNumber)}");
                    BecomeMain(next, alreadyActive: true);
                    ObserversChanged?.Invoke();
                    TellOthers();
                }
            };
        }

        /// <summary>Messaggio di chat da chi comanda questo PC (numero di chi scrive, testo).</summary>
        public event Action<HostSession, string>? HostChat;
        internal void RaiseChat(HostSession hs, string text) => HostChat?.Invoke(hs, text);

        /// <summary>Chi comanda ha iniziato (true) o smesso (false) di registrare la sessione.</summary>
        public event Action<HostSession, bool>? HostRecording;
        internal void RaiseRecording(HostSession hs, bool on) => HostRecording?.Invoke(hs, on);

        /// <summary>Tratti della lavagna da mostrare sopra lo schermo.</summary>
        public event Action<DrawEvent>? HostDraw;
        internal void RaiseDraw(DrawEvent e) => HostDraw?.Invoke(e);

        /// <summary>La sessione in arrivo di quel numero (principale o in più), se c'è.</summary>
        public HostSession? FindIncoming(string number)
        {
            lock (_hostLock)
                return _host?.PeerNumber == number ? _host : _observers.FirstOrDefault(o => o.PeerNumber == number);
        }

        /// <summary>
        /// (miglioria di Claude) Windows si spegne o si riavvia: chi comanda questo PC viene avvisato, così il suo visore
        /// aspetta che il PC torni e si ricollega da solo (prima vedeva solo «programma chiuso sull'altro PC» e restava lì).
        /// </summary>
        public void NotifyGoingDown()
        {
            List<HostSession> all;
            lock (_hostLock) { all = _observers.ToList(); if (_host != null) all.Add(_host); }
            foreach (var h in all) { try { h.PrepareGoingDown(); } catch { } }
        }

        /// <summary>Mouse e tastiera concessi o tolti a tutti quelli collegati a questo PC.</summary>
        public void SetIncomingInput(bool on)
        {
            List<HostSession> all;
            lock (_hostLock) { all = _observers.ToList(); if (_host != null) all.Add(_host); }
            foreach (var h in all) h.SetInputAllowed(on);
        }

        internal Task<IncomingDecision> AskAsync(IncomingInfo info, CancellationToken ct)
        {
            var f = AskAccept;
            return f == null ? Task.FromResult(new IncomingDecision(false, false, false)) : f(info, ct);
        }

        /// <summary>Richiesta di collegamento inverso letta sul broker.</summary>
        private async Task OnRequestAsync(ConnectRequest req, CancellationToken ct)
        {
            string viewer = req.ViewerNumber;
            if (viewer == Me.Number) return;
            string key = viewer + ":" + req.Ticks;
            if (!_seenRequests.TryAdd(key, DateTime.UtcNow)) return;      // arriva da più broker
            foreach (var kv in _seenRequests) if (DateTime.UtcNow - kv.Value > TimeSpan.FromMinutes(10)) _seenRequests.TryRemove(kv.Key, out _);
            if (!_dialing.TryAdd(viewer, true)) return;
            try
            {
                Log($"PORTE {Identity.Format(viewer)} chiede il collegamento inverso (giro {req.Round}): {req.ViewerIp}:{req.ViewerPort} · LAN {req.ViewerLan}"
                    + (req.Restricted ? L.F(" · la sua rete fa uscire solo le porte {0}", string.Join(", ", req.OutboundPorts)) : ""));

                // rete del visore filtrata: riapro la mia porta su una di quelle che escono da lì
                if (req.Restricted && req.OutboundPorts.Count > 0 && UpnpOk && !req.OutboundPorts.Contains(_extPort))
                {
                    await _portLock.WaitAsync(ct);
                    try
                    {
                        if (!req.OutboundPorts.Contains(_extPort)) { await OpenPortAsync(req.OutboundPorts, ct); Announce(); ShowNetworkStatus(); }
                    }
                    finally { _portLock.Release(); }
                }

                var targets = new List<IPEndPoint>();
                if (req.ViewerPort > 0 && IPAddress.TryParse(req.ViewerIp, out var vip)) targets.Add(new IPEndPoint(vip, req.ViewerPort));
                if (IPEndPoint.TryParse(req.ViewerLan, out var lan) && lan.Port > 0)
                {
                    // stessa casa (stesso IP pubblico): prima la rete locale
                    if (_publicIp != null && req.ViewerIp == _publicIp.ToString()) targets.Insert(0, lan); else targets.Add(lan);
                }
                foreach (var ep in targets)
                {
                    if (ct.IsCancellationRequested) return;
                    var tcp = new TcpClient(AddressFamily.InterNetwork);
                    try
                    {
                        using (var t = CancellationTokenSource.CreateLinkedTokenSource(ct))
                        {
                            t.CancelAfter(5000);
                            await tcp.ConnectAsync(ep.Address, ep.Port, t.Token);
                        }
                        var link = await SecureLink.HandshakeAsync(tcp, Me, LinkRole.Host, null, ct);
                        if (link.PeerNumber != viewer) { link.Dispose(); continue; }
                        Log($"PORTE collegamento inverso riuscito verso {Identity.Format(viewer)} ({ep})");
                        StartHost(link);
                        return;
                    }
                    catch (Exception ex)
                    {
                        tcp.Dispose();
                        Log($"PORTE collegamento inverso verso {ep} non riuscito ({ex.Message})");
                    }
                }

                // il visore non raggiunge la mia porta e io non raggiungo la sua: cambio porta
                // (solo al 2° giro: al 3° e al 4° le porte si invertono ed è il visore a cambiare la sua)
                if (req.TriedPort > 0 && req.TriedPort == _extPort && req.Round == 2 && UpnpOk)
                {
                    await _portLock.WaitAsync(ct);
                    try
                    {
                        Log("PORTE il visore non raggiunge questa porta: ne apro un'altra");
                        await OpenPortAsync(null, ct);
                        Announce();
                        ShowNetworkStatus();
                    }
                    finally { _portLock.Release(); }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Log("PORTE richiesta non gestita: " + ex.Message); }
            finally { _dialing.TryRemove(viewer, out _); }
        }

        // =================================================================== messaggi firmati dal broker

        private async Task OnNoteAsync(Note note, CancellationToken ct)
        {
            if (note.SenderNumber == Me.Number) return;
            try
            {
                switch (note.Type)
                {
                    case Note.UdpOffer:
                        if (!ViewerOnly) await OnUdpOfferAsync(note, ct);
                        break;
                    case Note.RelayOffer:
                        if (!ViewerOnly) _ = OnRelayOfferAsync(note, ct);
                        break;
                    case Note.WakeRequest:
                        if (!ViewerOnly) OnWakeRequest(note);
                        break;
                    case Note.UpdateRequest:
                        // un PC con una versione più nuova vuole collegarsi: si aggiorna (al massimo una volta ogni 2 minuti;
                        // installa solo la versione pubblicata su GitHub, con l'impronta verificata come sempre)
                        if (!ViewerOnly && !CanUpdateSelf)
                        {
                            // qui l'aggiornamento non si installa da solo (Flathub, Android…): lo si dice subito, così
                            // l'altro PC non aspetta minuti per niente
                            Log($"AGGIORNAMENTI {Identity.Format(note.SenderNumber)} chiede di aggiornare questo PC, ma qui non si aggiorna da solo");
                            var r = _rdv;
                            if (r != null) _ = r.SendNoteAsync(note.SenderNumber, Note.UpdateRefused, Array.Empty<byte>(), CancellationToken.None);
                        }
                        else if (!ViewerOnly && DateTime.UtcNow - _lastUpdateAsk > TimeSpan.FromMinutes(2))
                        {
                            _lastUpdateAsk = DateTime.UtcNow;
                            Log($"AGGIORNAMENTI {Identity.Format(note.SenderNumber)} chiede di aggiornare questo PC prima di collegarsi");
                            UpdateRequested?.Invoke(note.SenderNumber);
                        }
                        break;
                    case Note.UpdateRefused:
                        _updateRefused[note.SenderNumber] = DateTime.UtcNow;
                        break;
                    case Note.UdpAnswer:
                    {
                        var ans = UdpCandidates.Decode(note.Data);
                        if (ans == null) return;
                        if (_waitUdp.TryGetValue(Convert.ToHexString(ans.Nonce), out var w) && w.number == note.SenderNumber)
                            w.tcs.TrySetResult(ans);
                        break;
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Log("MQTT messaggio non gestito: " + ex.Message); }
        }

        // =================================================================== Wake-on-LAN

        private readonly ConcurrentDictionary<string, Net.Announce> _lastSeen = new();
        private DateTime _lastUpdateAsk = DateTime.MinValue;
        private readonly ConcurrentDictionary<string, DateTime> _updateRefused = new();

        /// <summary>false dove l'aggiornamento non si installa da solo: alla richiesta si risponde subito di no.</summary>
        public bool CanUpdateSelf { get; set; } = true;

        /// <summary>Un visore con una versione più nuova chiede a questo PC di aggiornarsi (numero del visore).</summary>
        public event Action<string>? UpdateRequested;

        /// <summary>
        /// Prima di collegarsi a un PC con una versione più vecchia gli si chiede di aggiornarsi, fino a 3 volte;
        /// ogni volta si aspetta che ricompaia sui broker con la versione nuova. Poi il collegamento parte comunque.
        /// Funziona con i PC che hanno almeno la 0.5.15 (le versioni prima non conoscono la richiesta).
        /// </summary>
        private async Task<Net.Announce> AskUpdateAsync(Net.Announce a, string number, Action<string> progress, CancellationToken ct)
        {
            var rdv = _rdv;
            if (rdv == null || !IsOlder(a.Version)) return a;
            // prima della 0.5.15 la richiesta non si capisce: inutile aspettare minuti
            bool understands = System.Version.TryParse(AppVersion.Parse(a.Version).version, out var rv) && rv >= new System.Version(0, 5, 15);
            _updateRefused.TryRemove(number, out _);
            for (int attempt = 1; attempt <= 3 && !ct.IsCancellationRequested && !_updateRefused.ContainsKey(number); attempt++)
            {
                string old = AppVersion.Parse(a.Version).version;
                progress(L.F("L'altro PC ha la versione {0}: gli chiedo di aggiornarsi alla {1} (tentativo {2} di 3)…", old, AppVersion.Text, attempt));
                int sent = await rdv.SendNoteAsync(number, Note.UpdateRequest, Array.Empty<byte>(), ct);
                Log($"AGGIORNAMENTI {Identity.Format(number)} ha la {old}: richiesta di aggiornamento {attempt}/3 consegnata a {sent} broker");
                var until = DateTime.UtcNow + TimeSpan.FromSeconds(understands ? 150 : 2);
                while (DateTime.UtcNow < until && !ct.IsCancellationRequested && !_updateRefused.ContainsKey(number))
                {
                    await Task.Delay(TimeSpan.FromSeconds(understands ? 6 : 2), ct);
                    var b = await ViewerRendezvous.LookupAsync(number, S.MqttBrokers, null, ct);
                    if (b != null && !IsOlder(b.Version))
                    {
                        Log($"AGGIORNAMENTI {Identity.Format(number)} aggiornato alla {AppVersion.Parse(b.Version).version}");
                        ViewerRendezvous.Versions[number] = b.Version;
                        await Task.Delay(TimeSpan.FromSeconds(5), ct);    // il tempo di aprire la rete dopo il riavvio
                        return (await ViewerRendezvous.LookupAsync(number, S.MqttBrokers, null, ct)) ?? b;
                    }
                }
            }
            if (_updateRefused.ContainsKey(number))
                Log($"AGGIORNAMENTI {Identity.Format(number)} risponde che non può aggiornarsi da solo: mi collego lo stesso");
            else
                Log($"AGGIORNAMENTI {Identity.Format(number)} non si è aggiornato dopo 3 richieste: mi collego lo stesso");
            progress(L.T("L'altro PC non si è aggiornato: mi collego lo stesso con la sua versione."));
            return (await ViewerRendezvous.LookupAsync(number, S.MqttBrokers, null, ct)) ?? a;
        }

        private static bool IsOlder(string? tag)
        {
            var (_, ver) = AppVersion.Parse(tag);
            return System.Version.TryParse(ver, out var other) && System.Version.TryParse(AppVersion.Text, out var mine) && other < mine;
        }

        /// <summary>Ricorda nello storico MAC, broadcast e IP pubblico dell'altro PC (letti dal suo indirizzo sui broker).</summary>
        public void RememberWake(HistoryEntry h)
        {
            if (!_lastSeen.TryGetValue(h.Number, out var a)) return;
            bool changed = false;
            if (a.Mac.Length > 0 && a.Mac != h.Mac) { h.Mac = a.Mac; changed = true; }
            if (a.Broadcast.Length > 0 && a.Broadcast != h.Broadcast) { h.Broadcast = a.Broadcast; changed = true; }
            if (a.PublicIp.Length > 0 && a.PublicIp != h.PublicIp) { h.PublicIp = a.PublicIp; changed = true; }
            if (changed) S.Save();
        }

        /// <summary>
        /// Accende un PC dello storico: dalla stessa rete manda direttamente il pacchetto magico; da fuori chiede
        /// (messaggio firmato sul broker) ai PC accesi della stessa rete — stesso IP pubblico — di mandarlo.
        /// Lo fanno solo se questo PC è «senza conferma» nel loro storico. Restituisce la frase da mostrare.
        /// </summary>
        public async Task<string> WakeAsync(HistoryEntry target, CancellationToken ct)
        {
            if (target.Mac.Length != 12) return L.T("Il MAC di quel PC non è noto: collegati una volta mentre è acceso con questa versione.");
            if (_publicIp != null && target.PublicIp == _publicIp.ToString())
            {
                WakeOnLan.Send(target.Mac, target.Broadcast);
                Log($"WOL pacchetto magico per {Identity.Format(target.Number)} mandato sulla rete locale ({target.Mac})");
                return L.T("Pacchetto di accensione mandato sulla rete locale. Se il PC è predisposto si accende entro un minuto.");
            }
            var rdv = _rdv;
            if (rdv == null || target.PublicIp.Length == 0) return L.T("Non so in che rete si trova quel PC.");
            var others = S.History.Where(h => h.Number != target.Number && h.PublicIp == target.PublicIp).Take(10).ToList();
            if (others.Count == 0) return L.T("Nessun altro PC dello storico è nella stessa rete di quello da accendere: il pacchetto si può mandare solo da lì.");
            var looks = await Task.WhenAll(others.Select(h => ViewerRendezvous.LookupAsync(h.Number, S.MqttBrokers, null, ct)));
            var awake = looks.Where(a => a != null && a.Age < TimeSpan.FromMinutes(8) && a.PublicIp == target.PublicIp).Select(a => a!).ToList();
            if (awake.Count == 0) return L.T("Nessun PC acceso nella stessa rete di quello da accendere.");
            byte[] data = new MsgWriter(0).Str(target.Number).Str(target.Mac).Str(target.Broadcast).Build();
            foreach (var a in awake) await rdv.SendNoteAsync(a.Number, Note.WakeRequest, data, ct);
            Log($"WOL chiesto a {awake.Count} PC della stessa rete di accendere {Identity.Format(target.Number)}");
            return L.F("Chiesto a {0} PC accesi della stessa rete di mandare il pacchetto di accensione ", awake.Count) +
                   L.T("(lo fanno solo se questo PC può entrare lì senza conferma).");
        }

        /// <summary>Un altro PC chiede di accendere un PC di questa rete: solo se è «senza conferma» qui.</summary>
        private void OnWakeRequest(Note note)
        {
            string from = note.SenderNumber;
            var h = S.Find(from);
            if (h == null || !h.AllowUnattended || h.PeerKey != Convert.ToHexString(note.SenderKey) || !S.IsTrusted(from, h.PeerKey))
            {
                Log($"WOL richiesta di {Identity.Format(from)} ignorata: non è autorizzato a entrare senza conferma");
                return;
            }
            var r = new MsgReader(note.Data);
            string number = r.Str(), mac = r.Str(), bc = r.Str();
            bool ok = WakeOnLan.Send(mac, bc);
            Log($"WOL {Identity.Format(from)} chiede di accendere {Identity.Format(number)}: " + (ok ? $"pacchetto mandato ({mac})" : "MAC non valido"));
        }

        // =================================================================== solo UDP

        /// <summary>Socket UDP nuovo (chiave ancora da stabilire), indirizzo pubblico da STUN e candidati.</summary>
        private static async Task<(UdpLink link, string cands, int delta, string cands6)> PrepareUdpAsync(CancellationToken ct)
        {
            var link = new UdpLink(null, 0);
            try
            {
                link.Log += Log;
                var nat = await Stun.DiscoverAsync(link, Stun.DefaultServers, Log, ct);
                var cands = new List<string>();
                if (nat.Public != null) cands.Add(nat.Public.ToString());
                string lan = LanIp();
                if (lan.Length > 0) cands.Add($"{lan}:{link.LocalPort}");
                string c6 = "";
                var g6 = Net.Ipv6.Global();
                if (g6 != null && link.LocalPort6 > 0) c6 = new IPEndPoint(g6, link.LocalPort6).ToString();
                Log($"UDP NAT {nat.Type} · candidati {string.Join(" ", cands)}" + (c6.Length > 0 ? " · IPv6 " + c6 : ""));
                return (link, string.Join(";", cands.Distinct()), nat.PortDelta, c6);
            }
            catch
            {
                link.Dispose();
                throw;
            }
        }

        /// <summary>Chiave AES dei datagrammi dallo scambio ECDH effimero fatto sul broker (messaggi firmati).</summary>
        private static byte[] UdpKeyFrom(ECDiffieHellman eph, byte[] peerEph, byte[] nonce)
        {
            using var other = ECDiffieHellman.Create();
            other.ImportSubjectPublicKeyInfo(peerEph, out _);
            byte[] shared = eph.DeriveKeyFromHash(other.PublicKey, HashAlgorithmName.SHA256);
            byte[] key = Crypto.Hkdf(shared, nonce, "IPDK1 udp-mqtt");
            CryptographicOperations.ZeroMemory(shared);
            return key;
        }

        /// <summary>Lato host: il visore propone il collegamento solo UDP. Si risponde con i propri candidati e si bussa.</summary>
        private async Task OnUdpOfferAsync(Note note, CancellationToken ct)
        {
            string viewer = note.SenderNumber;
            var offer = UdpCandidates.Decode(note.Data);
            var rdv = _rdv;
            if (offer == null || rdv == null) return;
            if (!_seenRequests.TryAdd("udp:" + Convert.ToHexString(offer.Nonce), DateTime.UtcNow)) return;   // arriva da più broker
            Log($"UDP {Identity.Format(viewer)} chiede il collegamento solo UDP · candidati {offer.Candidates}" + (offer.Candidates6.Length > 0 ? " · IPv6 " + offer.Candidates6 : "") + $" · passo NAT {offer.Delta}");
            UdpLink? link = null;
            try
            {
                var (l, cands, delta, c6) = await PrepareUdpAsync(ct);
                link = l;
                using var eph = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
                link.SetKey(UdpKeyFrom(eph, offer.EphemeralKey, offer.Nonce));
                var ans = new UdpCandidates(cands, delta, eph.ExportSubjectPublicKeyInfo(), offer.Nonce, c6);
                int sent = await rdv.SendNoteAsync(viewer, Note.UdpAnswer, ans.Encode(), ct);
                Log($"UDP risposta consegnata a {sent} broker: busso verso il visore");
                if (!await link.PunchAsync(offer.Endpoints(), offer.Delta, TimeSpan.FromSeconds(15), ct))
                {
                    link.Dispose();
                    return;
                }
                var sl = await SecureLink.HandshakeAsync(link, Me, LinkRole.Host, viewer, ct);
                link = null;
                Log($"UDP collegamento solo UDP riuscito con {Identity.Format(viewer)} ({sl.Remote})");
                StartHost(sl);
            }
            catch (Exception ex)
            {
                link?.Dispose();
                if (!ct.IsCancellationRequested) Log($"UDP collegamento solo UDP con {Identity.Format(viewer)} non riuscito ({ex.Message})");
            }
        }

        /// <summary>Lato visore: offerta sul broker, attesa della risposta, perforazione e handshake sul flusso UDP.</summary>
        private async Task<SecureLink?> TryUdpAsync(string number, Action<string> progress, CancellationToken ct)
        {
            var rdv = _rdv;
            if (rdv == null) return null;
            progress(L.T("TCP non passa tra i due PC: provo il collegamento solo UDP (perforazione del NAT)…"));
            UdpLink? link = null;
            string? key = null;
            try
            {
                var (l, cands, delta, c6) = await PrepareUdpAsync(ct);
                link = l;
                using var eph = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
                byte[] nonce = RandomNumberGenerator.GetBytes(16);
                key = Convert.ToHexString(nonce);
                var tcs = new TaskCompletionSource<UdpCandidates>(TaskCreationOptions.RunContinuationsAsynchronously);
                _waitUdp[key] = (number, tcs);
                var offer = new UdpCandidates(cands, delta, eph.ExportSubjectPublicKeyInfo(), nonce, c6);
                int sent = await rdv.SendNoteAsync(number, Note.UdpOffer, offer.Encode(), ct);
                Log($"UDP offerta consegnata a {sent} broker, attendo i candidati dell'altro PC");
                if (await Task.WhenAny(tcs.Task, Task.Delay(TimeSpan.FromSeconds(15), ct)) != tcs.Task)
                {
                    Log("UDP l'altro PC non ha risposto all'offerta");
                    link.Dispose();
                    return null;
                }
                var ans = tcs.Task.Result;
                Log($"UDP candidati dell'altro PC: {ans.Candidates}" + (ans.Candidates6.Length > 0 ? " · IPv6 " + ans.Candidates6 : "") + $" · passo NAT {ans.Delta}");
                link.SetKey(UdpKeyFrom(eph, ans.EphemeralKey, nonce));
                progress(L.T("Perforazione UDP in corso…"));
                if (!await link.PunchAsync(ans.Endpoints(), ans.Delta, TimeSpan.FromSeconds(12), ct))
                {
                    link.Dispose();
                    return null;
                }
                progress(L.T("Canale UDP aperto: handshake cifrato…"));
                var sl = await SecureLink.HandshakeAsync(link, Me, LinkRole.Viewer, number, ct);
                link = null;
                Log($"UDP collegamento solo UDP riuscito verso {Identity.Format(number)} ({sl.Remote})");
                return sl;
            }
            catch (CryptographicException ex)
            {
                link?.Dispose();
                throw new PeerException(L.T("Collegamento rifiutato per motivi di sicurezza: ") + ex.Message);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                link?.Dispose();
                Log("UDP collegamento solo UDP non riuscito: " + ex.Message);
                return null;
            }
            catch
            {
                link?.Dispose();
                throw;
            }
            finally
            {
                if (key != null) _waitUdp.TryRemove(key, out _);
            }
        }

        // =================================================================== relè sul broker MQTT (ultima strada)

        /// <summary>Lato host: il visore non passa in nessun modo e propone il relè sul broker.</summary>
        private async Task OnRelayOfferAsync(Note note, CancellationToken ct)
        {
            string viewer = note.SenderNumber;
            string[] parts = System.Text.Encoding.UTF8.GetString(note.Data).Split('|', 2);
            if (parts.Length != 2 || parts[0].Length != 32) return;
            if (!_seenRequests.TryAdd("relay:" + parts[0], DateTime.UtcNow)) return;     // arriva da più broker
            Log($"RELÈ {Identity.Format(viewer)} chiede il collegamento attraverso il broker {parts[1]}");
            MqttRelayStream? st = null;
            try
            {
                st = await MqttRelayStream.OpenAsync(new[] { parts[1] }, parts[0], false, ct);
                var tr = new SecureLink.Transport(st, st, new IPEndPoint(IPAddress.Any, 0), null, null);
                var sl = await SecureLink.HandshakeAsync(tr, Me, LinkRole.Host, viewer, ct);
                st = null;
                Log($"RELÈ collegamento attraverso il broker riuscito con {Identity.Format(viewer)}: sarà lento, l'immagine si alleggerisce");
                StartHost(sl);
            }
            catch (Exception ex)
            {
                st?.Dispose();
                if (!ct.IsCancellationRequested) Log($"RELÈ collegamento con {Identity.Format(viewer)} non riuscito ({ex.Message})");
            }
        }

        /// <summary>Lato visore: relè sul broker MQTT quando non passa né TCP né UDP.</summary>
        private async Task<SecureLink?> TryRelayAsync(string number, Action<string> progress, CancellationToken ct)
        {
            var rdv = _rdv;
            if (rdv == null || S.MqttBrokers.Count == 0) return null;
            progress(L.T("Nessuna strada diretta: provo a passare dal broker MQTT (relè, lento ma funziona quasi sempre)…"));
            MqttRelayStream? st = null;
            try
            {
                string session = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                st = await MqttRelayStream.OpenAsync(S.MqttBrokers, session, true, ct);
                int sent = await rdv.SendNoteAsync(number, Note.RelayOffer, System.Text.Encoding.UTF8.GetBytes(session + "|" + st.Broker), ct);
                Log($"RELÈ proposta consegnata a {sent} broker, relè su {st.Broker}");
                var tr = new SecureLink.Transport(st, st, new IPEndPoint(IPAddress.Any, 0), null, null);
                var sl = await SecureLink.HandshakeAsync(tr, Me, LinkRole.Viewer, number, ct);
                st = null;
                Log($"RELÈ collegamento attraverso il broker riuscito verso {Identity.Format(number)}");
                return sl;
            }
            catch (CryptographicException ex)
            {
                st?.Dispose();
                throw new PeerException(L.T("Collegamento rifiutato per motivi di sicurezza: ") + ex.Message);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                st?.Dispose();
                Log("RELÈ collegamento attraverso il broker non riuscito: " + ex.Message);
                return null;
            }
            catch
            {
                st?.Dispose();
                throw;
            }
        }

        // =================================================================== collegamento verso un altro PC

        /// <summary>
        /// Collegamento al numero indicato. progress riceve le frasi da mostrare.
        /// Ordine: indirizzo dai broker → diretto TCP (internet, poi rete locale) → collegamento inverso TCP
        /// (fino a 2 giri) → solo UDP (candidati scambiati sul broker, perforazione, trasporto affidabile).
        /// </summary>
        public async Task<SecureLink> ConnectAsync(string number, Action<string> progress, CancellationToken ct)
        {
            number = Identity.Clean(number);
            if (!Identity.IsValidNumber(number)) throw new PeerException(L.T("Il numero deve avere 10 cifre."));
            if (number == Me.Number) throw new PeerException(L.T("Questo è il numero di questo PC."));
            for (int w = 0; !Ready && w < 60 && !ct.IsCancellationRequested; w++)
            {
                if (w == 0) progress(L.T("Preparo la rete di questo PC…"));
                await Task.Delay(500, ct);
            }

            progress(L.T("Cerco ") + Identity.Format(number) + L.T(" sui broker MQTT…"));
            var a = await ViewerRendezvous.LookupAsync(number, S.MqttBrokers, Log, ct);
            if (a != null) { _lastSeen[number] = a; ViewerRendezvous.Versions[number] = a.Version; }
            if (a == null)
                throw new PeerException(L.F("Il numero {0} non risulta in linea: il programma su quel PC è chiuso o non raggiunge internet, oppure il numero è sbagliato.", Identity.Format(number)));
            var (proto, ver) = AppVersion.Parse(a.Version);
            if (proto != AppVersion.Protocol)
                throw new PeerException(L.F("L'altro PC usa la versione {0} (protocollo {1}), questo la {2} (protocollo {3}): aggiorna tutti e due.", ver, proto, AppVersion.Text, AppVersion.Protocol));
            // controllo preliminare delle versioni: stesso protocollo ma versione diversa = si collega con meno funzioni
            string verNote = AppVersion.Compare(a.Version);
            if (verNote.Length > 0) { progress(verNote); Log("VERSIONI " + verNote); }
            if (a.Age > TimeSpan.FromMinutes(8))
                progress(L.F("Ultimo segnale dell'altro PC: {0}. Potrebbe essere spento; provo lo stesso…", ViewerRendezvous.Age(a.Age)));

            a = await AskUpdateAsync(a, number, progress, ct);

            var link = await TryDirectAsync(a, number, progress, ct);
            if (link != null) return link;

            // collegamento inverso: chiedo all'altro PC di collegarsi a me
            var tcs = new TaskCompletionSource<SecureLink>(TaskCreationOptions.RunContinuationsAsynchronously);
            _waitReverse[number] = tcs;
            Task<SecureLink?>? udpTask = null;          // strada solo UDP, in parallelo fin dal primo giro
            CancellationTokenSource? udpCts = null;
            bool udpWon = false;
            Task UdpOrNever() => udpTask is { IsCompleted: false } ? udpTask : Task.Delay(Timeout.Infinite, ct);
            bool UdpDone(out SecureLink? l)
            {
                l = udpTask is { IsCompletedSuccessfully: true } ? udpTask.Result : null;
                if (l != null) udpWon = true;
                return l != null;
            }
            try
            {
                // Due giri soli, con la strada solo UDP in parallelo fin dall'inizio:
                //   giro 1: si chiede all'altro PC di collegarsi alla porta di questo (collegamento inverso);
                //   giro 2: questo PC apre una porta nuova tra quelle che escono quasi da ogni rete (443, 8443, 80,
                //           8080) e lo richiede di nuovo; intanto l'altro PC può aver cambiato la sua porta.
                // Nei registri dei PC con il router chiuso basta quasi sempre il primo giro (o l'UDP).
                const int rounds = 2;
                for (int round = 1; round <= rounds && !ct.IsCancellationRequested; round++)
                {
                    if (udpTask == null)
                    {
                        // la strada solo UDP parte subito, in parallelo al collegamento inverso: vince la prima che riesce
                        udpCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        udpTask = TryUdpAsync(number, msg => Log("UDP " + msg), udpCts.Token);
                    }
                    if (round == 1)
                        progress(L.F("Collegamento diretto non riuscito: chiedo all'altro PC di collegarsi a questo (giro {0} di {1})…", round, rounds));
                    else
                    {
                        progress(L.F("Giro {0} di {1}, porte invertite: apro una nuova porta su questo PC e chiedo di nuovo all'altro di collegarsi…", round, rounds));
                        await _portLock.WaitAsync(ct);
                        try
                        {
                            int old = _extPort;
                            await OpenPortAsync(new List<int> { 443, 8443, 80, 8080 }, ct);
                            Announce();
                            ShowNetworkStatus();
                            Log($"PORTE giro {round} (invertito): porta di questo PC {old} → {_extPort}" + (UpnpOk ? " (UPnP)" : " (router senza UPnP: vale solo con inoltro manuale o DMZ)"));
                        }
                        finally { _portLock.Release(); }
                    }
                    var o = _outbound;
                    var req = new ConnectRequest(Me.PublicKey, _publicIp?.ToString() ?? "", _extPort,
                        LanIp().Length > 0 && _localPort > 0 ? $"{LanIp()}:{_localPort}" : "", a.Port,
                        o is { Known: true, Restricted: true }, o?.Allowed ?? new List<int>(), DateTime.UtcNow.Ticks, round);
                    int sent = await ViewerRendezvous.SendRequestAsync(number, req, Me, S.MqttBrokers, ct);
                    Log($"PORTE giro {round}: richiesta di collegamento inverso consegnata a {sent} broker");

                    var wait = Task.Delay(TimeSpan.FromSeconds(20), ct);
                    var recheck = Task.Delay(TimeSpan.FromSeconds(9), ct);
                    var first = await Task.WhenAny(tcs.Task, recheck, UdpOrNever());
                    if (first == tcs.Task) return tcs.Task.Result;
                    if (UdpDone(out var u1)) return u1!;
                    // l'altro PC potrebbe aver cambiato porta per noi
                    var a2 = await ViewerRendezvous.LookupAsync(number, S.MqttBrokers, null, ct);
                    if (a2 != null && (a2.Port != a.Port || a2.PublicIp != a.PublicIp))
                    {
                        a = a2;
                        progress(L.F("L'altro PC ha aperto la porta {0}: riprovo il collegamento diretto…", a.Port));
                        link = await TryDirectAsync(a, number, progress, ct);
                        if (link != null) return link;
                    }
                    var second = await Task.WhenAny(tcs.Task, wait, UdpOrNever());
                    if (second == tcs.Task) return tcs.Task.Result;
                    if (UdpDone(out var u2)) return u2!;
                }
                // finiti i giri: si aspetta la prova UDP già partita (o la si fa ora)
                if (!ct.IsCancellationRequested)
                {
                    progress(L.T("TCP non passa tra i due PC: attendo il collegamento solo UDP…"));
                    link = udpTask != null ? await SafeUdp(udpTask) : await TryUdpAsync(number, progress, ct);
                    if (link != null) { udpWon = true; return link; }
                    link = await TryRelayAsync(number, progress, ct);
                    if (link != null) return link;
                }
            }
            catch (OperationCanceledException) { throw; }
            finally
            {
                // ha vinto un'altra strada: la prova UDP in parallelo si ferma, e un suo canale arrivato tardi si chiude
                if (udpTask != null && !udpWon)
                {
                    udpCts?.Cancel();
                    _ = udpTask.ContinueWith(t => { if (t.IsCompletedSuccessfully) t.Result?.Dispose(); });
                }
                _waitReverse.TryRemove(number, out _);
                // un collegamento inverso arrivato all'ultimo momento non resta appeso
                if (tcs.Task.IsCompletedSuccessfully && (ct.IsCancellationRequested || udpWon)) tcs.Task.Result.Dispose();
            }
            if (ct.IsCancellationRequested) throw new OperationCanceledException();
            // (miglioria di Claude) il PC remoto tace da più di 7 minuti (di solito ripubblica l'indirizzo ogni 3): non è un
            // problema di router o di porte, il PC è spento, bloccato o senza internet. Il consiglio su UPnP sviava.
            if (a.Age > TimeSpan.FromMinutes(7))
                throw new PeerException(L.F("Il PC remoto non risponde: il suo ultimo segnale sui broker è di {0} fa (di solito si fa sentire ogni 3 minuti). Probabilmente è spento, bloccato o senza internet.",
                    a.Age.TotalMinutes < 120 ? $"{(int)a.Age.TotalMinutes} min" : $"{(int)a.Age.TotalHours} h"));
            throw new PeerException(L.T("Nessuna strada tra i due PC: né il collegamento diretto, né quello inverso, né quello solo UDP, né il relè sui server MQTT sono riusciti. ") +
                                    L.T("Attiva UPnP sul router di almeno uno dei due PC (meglio su entrambi), oppure inoltra a mano la porta sul router. ") +
                                    L.T("Con IP condiviso dell'operatore (CGNAT) su entrambi i lati il collegamento diretto non è possibile.") +
                                    // (miglioria di Claude) consiglio pratico per il telefono in rete mobile
                                    L.T(" Dal telefono in rete mobile: prova collegandolo al Wi-Fi."));
        }

        private static async Task<SecureLink?> SafeUdp(Task<SecureLink?> t)
        {
            try { return await t; } catch { return null; }
        }

        private async Task<SecureLink?> TryDirectAsync(Net.Announce a, string number, Action<string> progress, CancellationToken ct)
        {
            var targets = new List<(IPEndPoint ep, string what)>();
            // IPv6 per primo: niente NAT, se il firewall dell'altro router lascia passare è la strada migliore
            if (IPAddress.TryParse(a.Ipv6, out var v6) && Net.Ipv6.IsGlobal(v6) && a.LanPort > 0 && Net.Ipv6.Global() != null)
                targets.Add((new IPEndPoint(v6, a.LanPort), "IPv6"));
            if (IPAddress.TryParse(a.PublicIp, out var pip) && a.Port > 0) targets.Add((new IPEndPoint(pip, a.Port), "internet"));
            if (IPAddress.TryParse(a.LanIp, out var lip) && a.LanPort > 0)
            {
                var lan = (new IPEndPoint(lip, a.LanPort), L.T("rete locale"));
                // stesso IP pubblico: molti router non lasciano rientrare dall'indirizzo pubblico di casa
                if (_publicIp != null && a.PublicIp == _publicIp.ToString()) targets.Insert(0, lan); else targets.Add(lan);
            }
            foreach (var (ep, what) in targets)
            {
                ct.ThrowIfCancellationRequested();
                progress(L.F("Mi collego a {0} via {1} ({2})…", Identity.Format(number), what, ep));
                var tcp = new TcpClient(ep.AddressFamily);
                try
                {
                    using (var t = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        t.CancelAfter(ep.AddressFamily == AddressFamily.InterNetworkV6 ? 3000 : 6000);
                        await tcp.ConnectAsync(ep.Address, ep.Port, t.Token);
                    }
                    var link = await SecureLink.HandshakeAsync(tcp, Me, LinkRole.Viewer, number, ct);
                    Log($"PORTE collegamento diretto riuscito verso {Identity.Format(number)} via {what} ({ep})");
                    return link;
                }
                catch (System.Security.Cryptography.CryptographicException ex)
                {
                    tcp.Dispose();
                    throw new PeerException(L.T("Collegamento rifiutato per motivi di sicurezza: ") + ex.Message);
                }
                catch (Exception ex) when (!ct.IsCancellationRequested)
                {
                    tcp.Dispose();
                    Log($"PORTE {ep} ({what}) non raggiungibile: {ex.Message}");
                }
            }
            return null;
        }

        // =================================================================== chiusura

        public void Dispose()
        {
            // (miglioria di Claude) programma chiuso da Windows che si spegne, si riavvia o chiude la sessione: si avvisa prima
            try
            {
                if (OperatingSystem.IsWindows() && CurrentHost != null && IpDeskCtrl.Screen.Win32.GetSystemMetrics(IpDeskCtrl.Screen.Win32.SM_SHUTTINGDOWN) != 0)
                {
                    NotifyGoingDown();
                    Thread.Sleep(300);
                }
            }
            catch { }
            try { CurrentHost?.Close(L.T("programma chiuso sull'altro PC")); } catch { }
            _life.Cancel();
            StopListen();
            try { _rdvTask?.Wait(3000); } catch { }     // toglie l'indirizzo dai broker
            try
            {
                var pm = _pm;
                if (pm != null) Task.Run(() => pm.CloseAllAsync()).Wait(4000);
            }
            catch { }
        }
    }
}
