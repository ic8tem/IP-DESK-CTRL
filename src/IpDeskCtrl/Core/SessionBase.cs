using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using IpDeskCtrl.Net;
using IpDeskCtrl.Net.Udp;

namespace IpDeskCtrl.Core
{
    /// <summary>
    /// Parte comune delle due sessioni: canale TCP cifrato, ricezione, ping e collegamento UDP
    /// (perforazione del NAT come in IP-TRX-CTRL: STUN, scambio dei candidati sul canale cifrato,
    /// «bussate» reciproche; si usa UDP solo quando entrambi confermano di ricevere).
    /// </summary>
    public abstract partial class SessionBase
    {
        protected readonly Peer P;
        public SecureLink Link { get; }
        protected CancellationTokenSource Cts = new();
        private int _closed;

        private UdpLink? _udp;
        private bool _udpMine, _udpPeer;
        private List<IPEndPoint>? _peerCands;
        private int _peerDelta;
        private readonly SemaphoreSlim _udpLock = new(1, 1);

        public string PeerNumber => Link.PeerNumber;
        public string PeerOs { get; protected set; } = "";
        public string PeerName { get; protected set; } = "";
        public string PeerVersion { get; protected set; } = "";
        public DateTime Started { get; } = DateTime.UtcNow;
        public double RttMs { get; private set; } = double.NaN;
        public bool UdpActive => _udpMine && _udpPeer && _udp?.Remote != null;
        /// <summary>Strada del collegamento come la mostra la plancia: «TCP», «UDP + TCP» o «solo UDP».</summary>
        public string Route => Link.IsRelay ? "relè MQTT" : Link.IsUdp ? "solo UDP" : UdpActive ? "UDP + TCP" : "TCP";
        public bool IsClosed => _closed != 0;

        public event Action<string>? Closed;

        /// <summary>Il collegamento è caduto (rete, timeout) senza che l'altro PC lo chiudesse: si può ricollegare da solo.</summary>
        public bool Dropped { get; private set; }

        protected SessionBase(Peer p, SecureLink link)
        {
            P = p;
            Link = link;
            if (link.UdpTransport != null)
            {
                // collegamento «solo UDP»: audio e mouse usano lo stesso socket, già perforato da entrambi i lati
                var shared = link.UdpTransport;
                shared.DatagramReceived += OnDatagram;
                shared.AudioReceived += OnUdpAudio;
                _udp = shared;
                _udpMine = _udpPeer = true;
                UdpLog("collegamento solo UDP: audio e mouse sullo stesso socket");
            }
        }

        protected UdpLink? Udp => UdpActive ? _udp : null;

        protected async Task SendAsync(byte[] msg)
        {
            try { await Link.SendAsync(msg, Cts.Token); }
            catch (Exception) when (!IsClosed) { Dropped = true; Close(L.T("collegamento interrotto")); }
            catch { }
        }

        protected void Send(byte[] msg) => _ = SendAsync(msg);

        /// <summary>Ultimo messaggio arrivato dall'altro PC (qualsiasi tipo).</summary>
        public DateTime LastReceivedAt { get; private set; } = DateTime.UtcNow;

        /// <summary>
        /// La rete di questo dispositivo è cambiata: si manda un ping e, se entro qualche secondo dall'altro PC non arriva
        /// più niente, il collegamento si considera caduto (così parte subito il ricollegamento invece di aspettare i timeout).
        /// </summary>
        public async Task CheckAfterNetworkChangeAsync()
        {
            if (IsClosed) return;
            var since = DateTime.UtcNow;
            Send(new MsgWriter(Msg.Ping).I64(DateTime.UtcNow.Ticks).Build());
            try { await Task.Delay(4000, Cts.Token); } catch { return; }
            if (IsClosed || LastReceivedAt > since) return;
            Dropped = true;
            Close(L.T("la rete di questo dispositivo è cambiata"));
        }

        /// <summary>Ciclo di ricezione; finisce quando il collegamento si chiude.</summary>
        protected async Task ReceiveLoopAsync()
        {
            string reason = L.T("collegamento chiuso dall'altro PC");
            bool bye = false;
            try
            {
                while (!Cts.IsCancellationRequested)
                {
                    byte[]? m = await Link.ReceiveAsync(Cts.Token);
                    if (m == null || m.Length == 0) break;
                    LastReceivedAt = DateTime.UtcNow;
                    var r = new MsgReader(m);
                    switch (r.Type)
                    {
                        case Msg.Ping: Send(new MsgWriter(Msg.Pong).I64(r.I64()).Build()); break;
                        case Msg.Pong: RttMs = (DateTime.UtcNow.Ticks - r.I64()) / 10000.0; break;
                        case Msg.Bye: reason = r.Str(); bye = true; Cts.Cancel(); break;
                        case Msg.UdpOffer: { string c = r.Str(); int d = r.I32(); _ = Task.Run(() => OnUdpOfferAsync(c, d)); break; }
                        case Msg.UdpOn: _udpPeer = r.U8() == 1; UdpLog(string.Format("l'altro PC {0} su UDP", (_udpPeer ? "riceve" : "non riceve"))); break;
                        case Msg.Clipboard: OnRemoteClipboard(r.Str()); break;
                        case Msg.ClipImage: { bool z = r.U8() == 1; OnRemoteClipImage(r.Rest(), z); break; }
                        case Msg.FileOffer:
                        case Msg.FileChunk:
                        case Msg.FileDone:
                        case Msg.FileCancel:
                        case Msg.FileOffer2:
                        case Msg.FileResumeAt:
                            await OnFileMessageAsync(r);
                            break;
                        default: Handle(r); break;
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) when (!IsClosed) { reason = L.T("collegamento interrotto (") + ex.Message + ")"; Dropped = true; }
            catch { }
            // flusso finito senza «arrivederci»: l'altro PC è sparito (crash, rete), non ha chiuso lui
            if (!bye && !IsClosed && !Cts.IsCancellationRequested) Dropped = true;
            Close(reason);
        }

        protected abstract void Handle(MsgReader r);

        protected async Task PingLoopAsync()
        {
            while (!Cts.IsCancellationRequested)
            {
                await SendAsync(new MsgWriter(Msg.Ping).I64(DateTime.UtcNow.Ticks).Build());
                try { await Task.Delay(2000, Cts.Token); } catch { break; }
            }
        }

        public void Close(string reason)
        {
            if (Interlocked.Exchange(ref _closed, 1) == 1) return;
            try
            {
                using var t = new CancellationTokenSource(1000);
                Link.SendAsync(new MsgWriter(Msg.Bye).Str(reason).Build(), t.Token).Wait(1000);
            }
            catch { }
            CloseReason = reason;
            Cts.Cancel();
            AbortTransfers();
            // (miglioria di Claude) 31/12/2026: la pulizia (schermo, video, input, processo di supporto…) poteva restare
            // appesa e allora la sessione non finiva mai: niente riga «SESSIONE fine», il riquadro «comandato da» restava
            // e «Disconnetti» non chiudeva più niente (video di IK0NHT). Dopo 8 s la sessione si chiude lo stesso;
            // la pulizia, se si sblocca, finisce per conto suo.
            int finished = 0;
            void Finish()
            {
                if (Interlocked.Exchange(ref finished, 1) == 1) return;
                var u = Interlocked.Exchange(ref _udp, null);
                if (u != null && u != Link.UdpTransport) { try { u.Dispose(); } catch { } }    // quello del collegamento «solo UDP» lo chiude Link
                try { Link.Dispose(); } catch { }
                SessionLog.Write($"SESSIONE fine con {Identity.Format(PeerNumber)}: {reason}");
                Closed?.Invoke(reason);
            }
            using (new System.Threading.Timer(_ =>
            {
                if (Volatile.Read(ref finished) == 1) return;
                SessionLog.Write($"SESSIONE chiusura con {Identity.Format(PeerNumber)}: la pulizia non è finita in {CloseWaitSeconds} s, chiudo lo stesso");
                Finish();
            }, null, CloseWaitSeconds * 1000, Timeout.Infinite))
            {
                try { OnClosing(); } catch (Exception ex) { ErrorLog.Write(ex.ToString()); }
            }
            Finish();
        }

        /// <summary>(miglioria di Claude) Quanto si aspetta la pulizia prima di dare la sessione per chiusa.</summary>
        private const int CloseWaitSeconds = 8;

        /// <summary>(miglioria di Claude) Dopo quanto silenzio dell'altro PC la sessione si considera caduta.</summary>
        public static readonly TimeSpan SilenceLimit = TimeSpan.FromSeconds(90);
        private int _silenceWatch;

        /// <summary>
        /// (miglioria di Claude) 31/12/2026: i due PC si mandano un ping ogni 2 s. Se dall'altro non arriva più niente
        /// per 90 s la sessione è morta anche quando il canale non dà errori (relè MQTT, solo UDP, PC sparito senza
        /// chiudere, ricezione ferma): si chiude come caduta. Prima restava aperta per sempre: sul PC comandato il
        /// riquadro «comandato da» non spariva e il visore non si ricollegava. Si avvia a sessione accettata.
        /// </summary>
        protected void StartSilenceWatch()
        {
            if (Interlocked.Exchange(ref _silenceWatch, 1) == 1) return;
            _ = Task.Run(async () =>
            {
                while (!Cts.IsCancellationRequested && !IsClosed)
                {
                    try { await Task.Delay(5000, Cts.Token); } catch { break; }
                    var quiet = DateTime.UtcNow - LastReceivedAt;
                    if (quiet < SilenceLimit || IsClosed) continue;
                    SessionLog.Write($"SESSIONE {Identity.Format(PeerNumber)} non manda più niente da {(int)quiet.TotalSeconds} s: la chiudo come caduta");
                    Dropped = true;
                    Close(L.F("l'altro PC non risponde più da {0} s", (int)SilenceLimit.TotalSeconds));
                    break;
                }
            });
        }

        /// <summary>Le capacità dichiarate dall'altro PC (vuoto finché non si sanno).</summary>
        protected virtual string PeerCapsText => "";

        /// <summary>Il motivo della chiusura, già pronto quando si chiama OnClosing.</summary>
        protected string CloseReason { get; private set; } = "";

        protected virtual void OnClosing() { }

        protected virtual void OnDatagram(byte[] m) { }
        protected virtual void OnUdpAudio(uint seq, byte[] data) { }

        // ------------------------------------------------------------------ UDP

        private void UdpLog(string s) => SessionLog.Write("UDP " + s);

        /// <summary>Prepara il socket UDP e manda i propri candidati all'altro PC.</summary>
        protected async Task OfferUdpAsync(int localPort, IPEndPoint? upnpEndpoint)
        {
            await _udpLock.WaitAsync();
            try
            {
                if (_udp != null || IsClosed) return;
                UdpLink link;
                try { link = new UdpLink(Link.UdpKey, localPort); }
                catch { link = new UdpLink(Link.UdpKey, 0); }
                link.Log += SessionLog.Write;
                link.DatagramReceived += OnDatagram;
                link.AudioReceived += OnUdpAudio;
                _udp = link;
                var cands = new List<string>();
                var nat = await Stun.DiscoverAsync(link, Stun.DefaultServers, SessionLog.Write, Cts.Token);
                if (nat.Public != null) cands.Add(nat.Public.ToString());
                if (upnpEndpoint != null && upnpEndpoint.Port > 0 && link.LocalPort == localPort) cands.Add(upnpEndpoint.ToString());
                string lan = Peer.LanIp();
                if (lan.Length > 0) cands.Add($"{lan}:{link.LocalPort}");
                cands = cands.Distinct().ToList();
                UdpLog(string.Format("NAT {0} · candidati {1}", nat.Type, string.Join(" ", cands)));
                await SendAsync(new MsgWriter(Msg.UdpOffer).Str(string.Join(";", cands)).I32(nat.PortDelta).Build());
            }
            catch (Exception ex) { UdpLog("errore: " + ex.Message); }
            finally { _udpLock.Release(); }
            if (_peerCands != null) await PunchAsync();
        }

        private async Task OnUdpOfferAsync(string cands, int delta)
        {
            var list = new List<IPEndPoint>();
            foreach (var c in cands.Split(';', StringSplitOptions.RemoveEmptyEntries))
                if (IPEndPoint.TryParse(c, out var ep)) list.Add(ep);
            _peerCands = list;
            _peerDelta = delta;
            UdpLog(string.Format("candidati dell'altro PC: {0}", cands));
            if (_udp == null) await OfferUdpAsync(0, null);
            else await PunchAsync();
        }

        private async Task PunchAsync()
        {
            var link = _udp;
            var cands = _peerCands;
            if (link == null || cands == null || cands.Count == 0) return;
            bool ok = await link.PunchAsync(cands, _peerDelta, TimeSpan.FromSeconds(10), Cts.Token);
            _udpMine = ok;
            UdpLog(ok ? string.Format("perforazione riuscita verso {0}", link.Remote) : "perforazione non riuscita: resta solo TCP");
            await SendAsync(new MsgWriter(Msg.UdpOn).U8((byte)(ok ? 1 : 0)).Build());
        }

        /// <summary>Se da UDP non arriva più nulla da un po', lo si dichiara spento e si torna a TCP.</summary>
        protected void CheckUdpAlive(TimeSpan silence)
        {
            var u = _udp;
            if (u == null || !_udpMine) return;
            if (DateTime.UtcNow - u.LastReceived > silence)
            {
                _udpMine = false;
                UdpLog(string.Format("nessun pacchetto UDP da {0:F0} s: torno a TCP", silence.TotalSeconds));
                Send(new MsgWriter(Msg.UdpOn).U8(0).Build());
            }
        }
    }
}
