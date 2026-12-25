using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using IpDeskCtrl.Net;

namespace IpDeskCtrl.Core
{
    /// <summary>Un file da mandare: percorso relativo (con le sottocartelle), dimensione e come aprirlo.</summary>
    public sealed record TransferItem(string RelPath, long Size, Func<Task<Stream>> Open);

    /// <summary>Scopo di un invio di file.</summary>
    public enum TransferPurpose : byte
    {
        Drop = 0,        // trascinati sulla finestra del visore: di là si incollano dove sono stati lasciati
        Paste = 1,       // copiati negli appunti di qua e mandati con il pulsante della plancia
        Fetch = 2,       // chiesti dall'altro PC (i file che ho negli appunti)
        PasteKeys = 3,   // Ctrl+V nella finestra del visore con file negli appunti di qua: di là si incollano subito
        Print = 4,       // (miglioria di Claude) documento da stampare sul PC che lo riceve
        PrintHere = 5    // (miglioria di Claude) stampa fatta sulla stampante «IP-DESK-CTRL» del PC remoto: si stampa da chi comanda
    }

    /// <summary>Avanzamento di un trasferimento, per l'interfaccia.</summary>
    public sealed record TransferProgress(int Id, bool Outgoing, int Files, long Done, long Total, bool Finished, string Message);

    /// <summary>
    /// Appunti e file tra i due PC.
    ///   • Testo degli appunti: chi lo cambia lo manda all'altro, che lo mette nei suoi appunti (nei due versi).
    ///   • File: viaggiano a pezzi da 256 kB sul canale cifrato; chi li riceve li salva in Scaricati/IP-DESK-CTRL
    ///     (stessi nomi e sottocartelle, senza sovrascrivere) e li mette negli appunti come file, pronti per
    ///     Ctrl+V nella cartella o nel programma che si vuole.
    /// </summary>
    public abstract partial class SessionBase
    {
        private const int Chunk = 256 * 1024;
        private string? _lastLocalClip, _lastRemoteClip;
        private int _nextTransferId;
        private readonly ConcurrentDictionary<int, Incoming> _incoming = new();
        private readonly ConcurrentDictionary<int, CancellationTokenSource> _outgoing = new();

        public event Action<TransferProgress>? TransferChanged;

        /// <summary>Gli appunti e i file sono permessi in questa sessione (l'host li permette solo con mouse e tastiera).</summary>
        protected virtual bool FilesAllowed => true;

        /// <summary>File ricevuti e messi negli appunti (o solo salvati).</summary>
        protected virtual void OnFilesReceived(TransferPurpose purpose, string folder, List<string> topLevel, bool onClipboard) { }

        private sealed class Incoming
        {
            public TransferPurpose Purpose;
            public List<(string rel, long size)> Files = new();
            public string Folder = "";
            public List<string> TopLevel = new();
            public Dictionary<string, string> Renamed = new();   // primo livello originale → nome libero
            public int Index = -1;
            public FileStream? Stream;
            public long Done, Total;
            public DateTime LastReport;
            public string Key = "";          // (miglioria di Claude) chiave per la ripresa dopo una caduta ("" = vecchia versione)
        }

        protected void Report(TransferProgress p) => TransferChanged?.Invoke(p);

        // ================================================================== testo degli appunti

        private readonly Dictionary<string, long> _clipLogged = new();

        /// <summary>Riga «APPUNTI» nel registro; quelle ripetitive (errori, rifiuti) al massimo una volta ogni 5 minuti.</summary>
        protected void ClipLog(string text, string? onceKey = null)
        {
            if (onceKey != null)
            {
                long now = Environment.TickCount64;
                lock (_clipLogged)
                {
                    if (_clipLogged.TryGetValue(onceKey, out long t) && now - t < 300_000) return;
                    _clipLogged[onceKey] = now;
                }
            }
            SessionLog.Write("APPUNTI " + text);
        }

        protected string PeerLabel => Identity.Format(Link.PeerNumber);

        /// <summary>
        /// (miglioria di Claude) Appunti condivisi con l'altro PC: spenti dalla casella «Appunti» della plancia, testo,
        /// immagini e file copiati non passano più da soli in nessuno dei due versi.
        /// </summary>
        public volatile bool ClipShare = true;

        /// <summary>Ogni secondo guarda gli appunti di questo PC; se il testo è cambiato lo manda all'altro.</summary>
        protected async Task ClipboardLoopAsync()
        {
            var clip = Platform.Clipboard;
            if (clip == null) { ClipLog($"condivisione con {PeerLabel} non attiva: questo processo non ha accesso agli appunti"); return; }
            ClipLog($"condivisione con {PeerLabel} attiva (testo ogni secondo; file " + (FilesAllowed ? "sì" : "no, solo visione") + $") · {clip.GetType().Name}");
            try { _lastLocalClip = await clip.GetTextAsync(); }
            catch (Exception ex) { ClipLog("di questo PC non leggibili all'inizio della sessione: " + ex.Message, "read0"); }
            while (!Cts.IsCancellationRequested)
            {
                try { await Task.Delay(1000, Cts.Token); } catch { break; }
                if (!FilesAllowed) { ClipLog("non condivisi con " + PeerLabel + ": mouse e tastiera non consentiti (solo visione)", "denied"); continue; }
                if (!ClipShare)
                {
                    // spenti: si tiene il conto di cosa c'è qui, così riaccendendo non parte il testo copiato nel frattempo
                    try { _lastLocalClip = await clip.GetTextAsync(); _clipSeq = await clip.SequenceAsync(); } catch { }
                    continue;
                }
                try
                {
                    string? t = await clip.GetTextAsync();
                    if (t == null || t == _lastLocalClip) continue;
                    _lastLocalClip = t;
                    if (t == _lastRemoteClip || t.Length == 0) continue;
                    if (t.Length > 1_000_000) { ClipLog($"testo copiato su questo PC troppo lungo ({t.Length} caratteri): non mandato"); continue; }
                    if (t == _lastSentClip) continue;
                    _lastSentClip = t;
                    await SendAsync(new MsgWriter(Msg.Clipboard).Str(t).Build());
                    ClipLog($"testo copiato su questo PC ({t.Length} caratteri): mandato negli appunti di {PeerLabel}");
                }
                catch (Exception ex) { ClipLog("di questo PC non leggibili: " + ex.Message, "read"); }
                try { await ClipImageTickAsync(clip); } catch (Exception ex) { ClipLog("immagine negli appunti non letta: " + ex.Message, "img"); }
            }
        }

        // ------------------------------------------------ immagini negli appunti (miglioria di Claude)
        private uint _clipSeq;
        private string _lastImgHash = "";

        private static string Hash(byte[] b) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b));

        /// <summary>Se gli appunti di qui sono cambiati e contengono un'immagine (senza testo), la si manda all'altro PC.</summary>
        private async Task ClipImageTickAsync(IClipboardBridge clip)
        {
            if (!AppVersion.Has(PeerCapsText, "clipimg")) return;
            uint seq = await clip.SequenceAsync();
            if (seq == 0 || seq == _clipSeq) return;
            bool first = _clipSeq == 0;
            _clipSeq = seq;
            if (first) return;                                    // all'inizio non si manda l'immagine già presente
            var png = await clip.GetImageAsync();
            if (png == null) return;
            string h = Hash(png);
            if (h == _lastImgHash) return;
            _lastImgHash = h;
            if (png.Length > 24 * 1024 * 1024) { ClipLog($"immagine copiata su questo PC troppo grande ({png.Length / 1048576} MB): non mandata"); return; }
            await SendAsync(new MsgWriter(Msg.ClipImage).U8(0).Bytes(png).Build());
            ClipLog($"immagine copiata su questo PC ({png.Length / 1024} kB PNG): mandata negli appunti di {PeerLabel}");
        }

        private void OnRemoteClipImage(byte[] png, bool compressed)
        {
            var clip = Platform.Clipboard;
            if (clip == null || !FilesAllowed) { ClipLog($"immagine da {PeerLabel} scartata: " + (clip == null ? "su questo PC non ci sono appunti" : "solo visione"), "imgdenied"); return; }
            if (!ClipShare) { ClipLog($"immagine da {PeerLabel} scartata: appunti non condivisi (casella «Appunti»)", "imgoff"); return; }
            _ = Task.Run(async () =>
            {
                try
                {
                    _lastImgHash = Hash(png);
                    bool ok = await clip.SetImageAsync(png);
                    _clipSeq = await clip.SequenceAsync();          // il cambio fatto da qui non va rimandato indietro
                    ClipLog(ok ? $"immagine da {PeerLabel} ({png.Length / 1024} kB) messa negli appunti di questo PC"
                               : $"immagine da {PeerLabel} non messa negli appunti: su questo sistema le immagini negli appunti non sono gestite");
                }
                catch (Exception ex) { ClipLog($"immagine da {PeerLabel} non messa negli appunti: {ex.Message}"); }
            });
        }

        private string? _lastSentClip;

        /// <summary>
        /// (miglioria di Claude) Manda subito il testo degli appunti di questo PC, se l'altro non ce l'ha già. Serve
        /// quando si incolla (Ctrl+V) appena dopo aver copiato, prima del controllo di ogni secondo, e all'inizio della
        /// sessione per il testo copiato prima di collegarsi. Ritorna dopo al massimo mezzo secondo.
        /// </summary>
        public async Task PushClipboardNowAsync(string why)
        {
            var clip = Platform.Clipboard;
            if (clip == null || !FilesAllowed || IsClosed || !ClipShare) return;
            try
            {
                var read = clip.GetTextAsync();
                if (await Task.WhenAny(read, Task.Delay(500)) != read) return;
                string? t = read.Result;
                if (string.IsNullOrEmpty(t) || t == _lastSentClip || t == _lastRemoteClip || t.Length > 1_000_000) return;
                _lastLocalClip = t;
                _lastSentClip = t;
                await SendAsync(new MsgWriter(Msg.Clipboard).Str(t).Build());
                ClipLog($"testo copiato su questo PC ({t.Length} caratteri): mandato negli appunti di {PeerLabel} ({why})");
            }
            catch (Exception ex) { ClipLog("di questo PC non leggibili: " + ex.Message, "read"); }
        }

        private void OnRemoteClipboard(string text)
        {
            var clip = Platform.Clipboard;
            if (clip == null) { ClipLog($"testo da {PeerLabel} ({text.Length} caratteri) scartato: su questo PC non ci sono appunti"); return; }
            if (!FilesAllowed) { ClipLog($"testo da {PeerLabel} scartato: mouse e tastiera non consentiti (solo visione)", "rdenied"); return; }
            if (!ClipShare) { ClipLog($"testo da {PeerLabel} scartato: appunti non condivisi (casella «Appunti»)", "roff"); return; }
            _lastRemoteClip = text;
            _lastLocalClip = text;
            _ = Task.Run(async () =>
            {
                try
                {
                    await clip.SetTextAsync(text);
                    ClipLog($"testo da {PeerLabel} ({text.Length} caratteri) messo negli appunti di questo PC");
                }
                catch (Exception ex) { ClipLog($"testo da {PeerLabel} non messo negli appunti di questo PC: {ex.Message}"); }
            });
        }

        // ================================================================== invio

        /// <summary>File e cartelle locali → elenco di file (le cartelle diventano percorsi relativi).</summary>
        public static List<TransferItem> FromPaths(IEnumerable<string> paths)
        {
            var list = new List<TransferItem>();
            foreach (string p in paths)
            {
                try
                {
                    if (File.Exists(p))
                    {
                        string fp = p;
                        list.Add(new TransferItem(Path.GetFileName(p), new FileInfo(p).Length, () => Task.FromResult<Stream>(File.OpenRead(fp))));
                    }
                    else if (Directory.Exists(p))
                    {
                        string root = Path.GetDirectoryName(Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? "";
                        foreach (string f in Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories))
                        {
                            string ff = f;
                            string rel = Path.GetRelativePath(root, f).Replace('\\', '/');
                            list.Add(new TransferItem(rel, new FileInfo(f).Length, () => Task.FromResult<Stream>(File.OpenRead(ff))));
                        }
                    }
                }
                catch (Exception ex) { SessionLog.Write($"FILE {p} non leggibile: {ex.Message}"); }
            }
            return list;
        }

        /// <summary>(miglioria di Claude) Sono stati offerti dei file (prima che arrivino): il PC comandato guarda dove sono stati lasciati.</summary>
        protected virtual void OnOffer(TransferPurpose purpose) { }

        public Task SendFilesAsync(List<TransferItem> items, TransferPurpose purpose) =>
            SendCoreAsync(items, purpose, Guid.NewGuid().ToString("N"), false);

        // ------------------------------------------------------------------ (miglioria di Claude) ripresa dopo una caduta
        // Se il collegamento cade a metà di un invio, chi invia e chi riceve mettono da parte il trasferimento per
        // 30 minuti; quando torna la sessione con lo stesso numero, chi invia lo ripropone con la stessa chiave e chi
        // riceve dice da quale file e da quale byte ripartire.
        private static readonly TimeSpan ParkTime = TimeSpan.FromMinutes(30);
        private sealed record ParkedOut(string Peer, List<TransferItem> Items, TransferPurpose Purpose, DateTime Until);
        private sealed record ParkedIn(string Peer, Incoming Inc, DateTime Until);
        private static readonly ConcurrentDictionary<string, ParkedOut> _parkedOut = new();
        private static readonly ConcurrentDictionary<string, ParkedIn> _parkedIn = new();
        private readonly ConcurrentDictionary<int, TaskCompletionSource<(int idx, long off)>> _resumeAt = new();
        private readonly ConcurrentDictionary<int, bool> _userCancelled = new();

        private static void PurgeParked()
        {
            var now = DateTime.UtcNow;
            foreach (var kv in _parkedOut) if (kv.Value.Until < now) _parkedOut.TryRemove(kv.Key, out _);
            foreach (var kv in _parkedIn) if (kv.Value.Until < now && _parkedIn.TryRemove(kv.Key, out var p))
                    SessionLog.Write($"FILE ricezione sospesa scaduta ({p.Inc.Files.Count} file in {p.Inc.Folder})");
        }

        /// <summary>A sessione accettata: riparte quello che questo PC stava inviando a quel numero quando è caduto il collegamento.</summary>
        protected async Task ResumeParkedAsync()
        {
            PurgeParked();
            if (!AppVersion.Has(PeerCapsText, "fileresume")) return;
            foreach (var kv in _parkedOut.ToList())
            {
                if (kv.Value.Peer != PeerNumber || !_parkedOut.TryRemove(kv.Key, out var p)) continue;
                SessionLog.Write($"FILE riprendo l'invio di {p.Items.Count} file a {Identity.Format(PeerNumber)}");
                await SendCoreAsync(p.Items, p.Purpose, kv.Key, true);
            }
        }

        private async Task SendCoreAsync(List<TransferItem> items, TransferPurpose purpose, string key, bool resume)
        {
            if (items.Count == 0 || IsClosed) return;
            bool canResume = AppVersion.Has(PeerCapsText, "fileresume");
            if (resume && !canResume) return;
            int id = Interlocked.Increment(ref _nextTransferId);
            var cts = CancellationTokenSource.CreateLinkedTokenSource(Cts.Token);
            _outgoing[id] = cts;
            long total = items.Sum(i => i.Size), done = 0;
            try
            {
                var w = canResume
                    ? new MsgWriter(Msg.FileOffer2).I32(id).Str(key).Bool(resume).U8((byte)purpose).I32(items.Count)
                    : new MsgWriter(Msg.FileOffer).I32(id).U8((byte)purpose).I32(items.Count);
                foreach (var i in items) w.Str(i.RelPath).I64(i.Size);
                TaskCompletionSource<(int idx, long off)>? at = null;
                if (resume) { at = new(TaskCreationOptions.RunContinuationsAsynchronously); _resumeAt[id] = at; }
                await Link.SendAsync(w.Build(), cts.Token);
                int startK = 0;
                long startOff = 0;
                if (at != null)
                {
                    var (i0, o0) = await at.Task.WaitAsync(TimeSpan.FromSeconds(30), cts.Token);
                    startK = Math.Clamp(i0, 0, items.Count);
                    startOff = startK < items.Count ? Math.Clamp(o0, 0, items[startK].Size) : 0;
                    done = items.Take(startK).Sum(x => x.Size) + startOff;
                    SessionLog.Write($"FILE ripresa da file {startK + 1}/{items.Count}, byte {startOff} ({done / 1024} kB già arrivati)");
                    Report(new TransferProgress(id, true, items.Count, done, total, false, L.T("Riprendo l'invio dopo la caduta del collegamento…")));
                }
                else SessionLog.Write($"FILE invio {items.Count} file ({total / 1024} kB) a {Identity.Format(PeerNumber)}");
                var buf = new byte[Chunk];
                var last = DateTime.MinValue;
                for (int k = startK; k < items.Count; k++)
                {
                    await using var s = await items[k].Open();
                    if (k == startK && startOff > 0)
                    {
                        if (s.CanSeek) s.Seek(startOff, SeekOrigin.Begin);
                        else for (long left = startOff; left > 0;)
                            {
                                int n0 = await s.ReadAsync(buf.AsMemory(0, (int)Math.Min(buf.Length, left)), cts.Token);
                                if (n0 <= 0) break;
                                left -= n0;
                            }
                    }
                    while (true)
                    {
                        int n = await s.ReadAsync(buf, cts.Token);
                        if (n <= 0) break;
                        await Link.SendAsync(new MsgWriter(Msg.FileChunk).I32(id).I32(k).I32(n).Bytes(buf, 0, n).Build(), cts.Token);
                        done += n;
                        if (DateTime.UtcNow - last > TimeSpan.FromMilliseconds(300))
                        {
                            last = DateTime.UtcNow;
                            Report(new TransferProgress(id, true, items.Count, done, total, false, L.F("Invio {0}", items[k].RelPath)));
                        }
                    }
                }
                await Link.SendAsync(new MsgWriter(Msg.FileDone).I32(id).Build(), cts.Token);
                Report(new TransferProgress(id, true, items.Count, total, total, true, items.Count == 1 ? L.F("Inviato {0}", items[0].RelPath) : L.F("Inviati {0} file", items.Count)));
            }
            catch (Exception ex)
            {
                // il collegamento si chiude un attimo dopo l'errore di scrittura: si aspetta di saperlo
                if (canResume && !_userCancelled.ContainsKey(id))
                    for (int t = 0; t < 30 && !IsClosed; t++) await Task.Delay(100);
                if (canResume && IsClosed && Dropped && !_userCancelled.ContainsKey(id))
                {
                    _parkedOut[key] = new ParkedOut(PeerNumber, items, purpose, DateTime.UtcNow.Add(ParkTime));
                    SessionLog.Write($"FILE invio sospeso ({done / 1024} di {total / 1024} kB): riprende se il collegamento torna entro 30 minuti");
                    Report(new TransferProgress(id, true, items.Count, done, total, true, L.T("Invio sospeso: riprende da dove era rimasto se il collegamento torna entro 30 minuti")));
                }
                else
                {
                    if (!IsClosed) { try { await SendAsync(new MsgWriter(Msg.FileCancel).I32(id).Str(ex.Message).Build()); } catch { } }
                    Report(new TransferProgress(id, true, items.Count, done, total, true, L.T("Invio interrotto: ") + ex.Message));
                }
            }
            finally
            {
                _outgoing.TryRemove(id, out _);
                _resumeAt.TryRemove(id, out _);
                _userCancelled.TryRemove(id, out _);
                cts.Dispose();
            }
        }

        public void CancelTransfers()
        {
            foreach (var kv in _outgoing) { _userCancelled[kv.Key] = true; kv.Value.Cancel(); }
            foreach (var id in _incoming.Keys.ToList()) DropIncoming(id, "annullato");
        }

        // ================================================================== ricezione

        private async Task OnFileMessageAsync(MsgReader r)
        {
            switch (r.Type)
            {
                case Msg.FileOffer:
                {
                    int id = r.I32();
                    var purpose = (TransferPurpose)r.U8();
                    int n = Math.Clamp(r.I32(), 0, 100_000);
                    var inc = new Incoming { Purpose = purpose };
                    for (int i = 0; i < n; i++) inc.Files.Add((Safe(r.Str()), r.I64()));
                    if (!FilesAllowed)
                    {
                        await SendAsync(new MsgWriter(Msg.FileCancel).I32(id).Str(L.T("su quel PC i file non sono permessi (solo visione)")).Build());
                        return;
                    }
                    inc.Total = inc.Files.Sum(f => f.size);
                    inc.Folder = Platform.Received;
                    _incoming[id] = inc;
                    OnOffer(purpose);
                    SessionLog.Write($"FILE ricevo {n} file ({inc.Total / 1024} kB) da {Identity.Format(PeerNumber)} in {inc.Folder}");
                    Report(new TransferProgress(id, false, n, 0, inc.Total, false, L.T("Ricevo file…")));
                    if (n == 0) { await FinishAsync(id, inc); }
                    break;
                }
                case Msg.FileOffer2:
                {
                    // (miglioria di Claude) offerta con chiave: se è la ripresa di una ricezione sospesa si riparte da lì
                    int id = r.I32();
                    string key = r.Str();
                    bool resume = r.Bool();
                    var purpose = (TransferPurpose)r.U8();
                    int n = Math.Clamp(r.I32(), 0, 100_000);
                    var files = new List<(string rel, long size)>();
                    for (int i = 0; i < n; i++) files.Add((Safe(r.Str()), r.I64()));
                    if (!FilesAllowed)
                    {
                        await SendAsync(new MsgWriter(Msg.FileCancel).I32(id).Str(L.T("su quel PC i file non sono permessi (solo visione)")).Build());
                        return;
                    }
                    PurgeParked();
                    Incoming inc;
                    int idx = 0;
                    long off = 0;
                    if (resume && _parkedIn.TryRemove(key, out var p) && p.Peer == PeerNumber && p.Inc.Files.Count == n)
                    {
                        inc = p.Inc;
                        idx = Math.Max(inc.Index, 0);
                        if (inc.Index >= 0)
                        {
                            try
                            {
                                string path = Target(inc, inc.Files[idx].rel);
                                var fs = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.None, 1 << 16, true);
                                off = Math.Min(fs.Length, inc.Files[idx].size);
                                fs.SetLength(off);
                                fs.Seek(off, SeekOrigin.Begin);
                                inc.Stream = fs;
                            }
                            catch (Exception ex) { SessionLog.Write("FILE ripresa: " + ex.Message); inc.Index = -1; off = 0; }
                        }
                        inc.Done = inc.Files.Take(idx).Sum(f => f.size) + off;
                        SessionLog.Write($"FILE riprendo la ricezione da {Identity.Format(PeerNumber)}: file {idx + 1}/{n}, {inc.Done / 1024} kB già arrivati");
                        Report(new TransferProgress(id, false, n, inc.Done, inc.Total, false, L.T("Riprendo la ricezione dopo la caduta del collegamento…")));
                    }
                    else
                    {
                        inc = new Incoming { Purpose = purpose, Files = files, Total = files.Sum(f => f.size), Folder = Platform.Received };
                        SessionLog.Write($"FILE ricevo {n} file ({inc.Total / 1024} kB) da {Identity.Format(PeerNumber)} in {inc.Folder}");
                        Report(new TransferProgress(id, false, n, 0, inc.Total, false, L.T("Ricevo file…")));
                    }
                    inc.Key = key;
                    _incoming[id] = inc;
                    if (!resume) OnOffer(inc.Purpose);
                    if (resume) await SendAsync(new MsgWriter(Msg.FileResumeAt).I32(id).I32(inc.Index >= 0 ? idx : 0).I64(off).Build());
                    if (n == 0) { await FinishAsync(id, inc); }
                    break;
                }
                case Msg.FileResumeAt:
                {
                    int id = r.I32(), idx = r.I32();
                    long off = r.I64();
                    if (_resumeAt.TryGetValue(id, out var at)) at.TrySetResult((idx, off));
                    break;
                }
                case Msg.FileChunk:
                {
                    int id = r.I32(), idx = r.I32();
                    byte[] data = r.Bytes(r.I32());
                    if (!_incoming.TryGetValue(id, out var inc)) return;
                    try
                    {
                        if (idx != inc.Index)
                        {
                            inc.Stream?.Dispose();
                            inc.Index = idx;
                            string path = Target(inc, inc.Files[idx].rel);
                            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                            inc.Stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1 << 16, true);
                        }
                        await inc.Stream!.WriteAsync(data);
                        inc.Done += data.Length;
                        if (DateTime.UtcNow - inc.LastReport > TimeSpan.FromMilliseconds(300))
                        {
                            inc.LastReport = DateTime.UtcNow;
                            Report(new TransferProgress(id, false, inc.Files.Count, inc.Done, inc.Total, false, L.T("Ricevo ") + inc.Files[idx].rel));
                        }
                    }
                    catch (Exception ex)
                    {
                        DropIncoming(id, ex.Message);
                        await SendAsync(new MsgWriter(Msg.FileCancel).I32(id).Str(L.T("errore di scrittura: ") + ex.Message).Build());
                    }
                    break;
                }
                case Msg.FileDone:
                {
                    int id = r.I32();
                    if (_incoming.TryGetValue(id, out var inc)) await FinishAsync(id, inc);
                    break;
                }
                case Msg.FileCancel:
                {
                    int id = r.I32();
                    string why = r.Str();
                    if (_outgoing.TryGetValue(id, out var c)) { _userCancelled[id] = true; c.Cancel(); }
                    DropIncoming(id, why);
                    Report(new TransferProgress(id, false, 0, 0, 0, true, L.T("Trasferimento annullato: ") + why));
                    break;
                }
            }
        }

        private async Task FinishAsync(int id, Incoming inc)
        {
            _incoming.TryRemove(id, out _);
            inc.Stream?.Dispose();
            inc.Stream = null;
            // file vuoti (nessun pezzo ricevuto): vanno creati lo stesso
            for (int i = 0; i < inc.Files.Count; i++)
            {
                if (inc.Files[i].size != 0) continue;
                try
                {
                    string p = Target(inc, inc.Files[i].rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(p)!);
                    if (!File.Exists(p)) File.Create(p).Dispose();
                }
                catch { }
            }
            var top = inc.TopLevel.Distinct().Select(t => Path.Combine(inc.Folder, t)).ToList();
            bool onClip = false;
            var clip = Platform.Clipboard;
            if (clip != null && top.Count > 0 && inc.Purpose != TransferPurpose.Print && inc.Purpose != TransferPurpose.PrintHere)
            {
                // trascinati sul PC remoto: all'incolla si spostano dove sono stati lasciati (Scrivania, cartella…)
                try { onClip = await clip.SetFilesAsync(top, inc.Purpose == TransferPurpose.Drop); } catch { }
            }
            SessionLog.Write($"FILE ricevuti {inc.Files.Count} file in {inc.Folder}" + (onClip ? " (negli appunti)" : ""));
            Report(new TransferProgress(id, false, inc.Files.Count, inc.Total, inc.Total, true,
                (inc.Files.Count == 1 ? L.T("Ricevuto 1 file") : L.F("Ricevuti {0} file", inc.Files.Count)) + L.F(" in {0}", inc.Folder) + (onClip ? L.T(" · negli appunti: Ctrl+V per incollarli") : "")));
            OnFilesReceived(inc.Purpose, inc.Folder, top, onClip);
        }

        /// <summary>Percorso di arrivo: il primo livello (file o cartella) prende un nome libero, il resto segue.</summary>
        private static string Target(Incoming inc, string rel)
        {
            var parts = rel.Split('/', StringSplitOptions.RemoveEmptyEntries);
            string first = parts[0];
            if (!inc.Renamed.TryGetValue(first, out var free))
            {
                free = first;
                string stem = Path.GetFileNameWithoutExtension(first), ext = parts.Length == 1 ? Path.GetExtension(first) : "";
                if (parts.Length > 1) stem = first;
                for (int k = 2; File.Exists(Path.Combine(inc.Folder, free)) || Directory.Exists(Path.Combine(inc.Folder, free)); k++)
                    free = $"{stem} ({k}){ext}";
                inc.Renamed[first] = free;
                inc.TopLevel.Add(free);
            }
            parts[0] = free;
            return Path.Combine(new[] { inc.Folder }.Concat(parts).ToArray());
        }

        /// <summary>Nessun «..», nessun percorso assoluto, niente caratteri vietati: il file resta nella cartella di arrivo.</summary>
        private static string Safe(string rel)
        {
            var bad = Path.GetInvalidFileNameChars().Concat(new[] { ':', '*', '?', '"', '<', '>', '|' }).ToHashSet();
            var parts = rel.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => new string(p.Select(c => bad.Contains(c) || c < 32 ? '_' : c).ToArray()).Trim())
                .Where(p => p.Length > 0 && p != "." && p != "..")
                .ToList();
            return parts.Count == 0 ? "file" : string.Join('/', parts);
        }

        private void DropIncoming(int id, string why)
        {
            if (!_incoming.TryRemove(id, out var inc)) return;
            try { inc.Stream?.Dispose(); } catch { }
            SessionLog.Write($"FILE ricezione interrotta: {why}");
        }

        private void AbortTransfers()
        {
            foreach (var c in _outgoing.Values) { try { c.Cancel(); } catch { } }
            foreach (var id in _incoming.Keys.ToList())
            {
                // (miglioria di Claude) caduta del collegamento: la ricezione si mette da parte per 30 minuti
                if (Dropped && _incoming.TryGetValue(id, out var inc) && inc.Key.Length > 0 && _incoming.TryRemove(id, out _))
                {
                    try { inc.Stream?.Dispose(); } catch { }
                    inc.Stream = null;
                    _parkedIn[inc.Key] = new ParkedIn(PeerNumber, inc, DateTime.UtcNow.Add(ParkTime));
                    SessionLog.Write($"FILE ricezione sospesa ({inc.Done / 1024} di {inc.Total / 1024} kB): riprende se il collegamento torna entro 30 minuti");
                    Report(new TransferProgress(id, false, inc.Files.Count, inc.Done, inc.Total, true, L.T("Ricezione sospesa: riprende da dove era rimasta se il collegamento torna entro 30 minuti")));
                    continue;
                }
                DropIncoming(id, L.T("collegamento chiuso"));
            }
        }
    }
}
