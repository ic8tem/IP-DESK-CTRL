using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace IpDeskCtrl.Core
{
    /// <summary>Un collegamento fatto in passato (verso un altro PC o da un altro PC verso questo).</summary>
    public sealed class HistoryEntry
    {
        public string Number { get; set; } = "";          // 10 cifre, senza spazi
        public string Alias { get; set; } = "";
        public string Group { get; set; } = "";           // gruppo della rubrica (vuoto = senza gruppo)
        public DateTime LastUtc { get; set; }
        public int Count { get; set; }
        public bool Outgoing { get; set; } = true;        // ultimo collegamento: io verso lui (true) o lui verso di me
        public string PeerKey { get; set; } = "";         // chiave pubblica dell'altro PC (esadecimale), fissata al primo collegamento
        public bool AllowUnattended { get; set; }         // può entrare in questo PC senza conferma
        public string LastSeconds { get; set; } = "";     // durata dell'ultimo collegamento, testo
        public string Os { get; set; } = "";              // sistema operativo dell'altro PC
        public string Version { get; set; } = "";         // versione dell'altro PC all'ultimo collegamento («P3 0.5.0»)
        public string SavedPassword { get; set; } = "";
        public string Mac { get; set; } = "";             // Wake-on-LAN: scheda di rete dell'altro PC
        public string Broadcast { get; set; } = "";       // Wake-on-LAN: broadcast della sua rete locale
        public List<string> Tunnels { get; set; } = new();   // tunnel di porte verso quel PC (TunnelSpec: porta|indirizzo|porta|nome)
        public bool TunnelsAuto { get; set; } = true;         // aprili da soli a ogni collegamento
        public bool Watch { get; set; }                   // (miglioria di Claude) avvisami sul telefono se si spegne/riaccende o rifiuta una richiesta
        public int WatchState { get; set; }               // ultimo stato visto: 0 non noto, 1 acceso, 2 spento
        public long WatchRefused { get; set; }            // ultima richiesta rifiutata già segnalata (ticks)
        public string PublicIp { get; set; } = "";        // IP pubblico dell'altro PC (stessa rete = stesso IP)   // password di quel PC ricordata (sale:PBKDF2 cifrato, vedi AccessPassword)
    }

    /// <summary>Impostazioni salvate nella cartella dati dell'utente (IP-DESK-CTRL/settings.json).</summary>
    public sealed class AppSettings
    {
        public string Theme { get; set; } = "chiaro";
        public List<HistoryEntry> History { get; set; } = new();
        public int HistorySort { get; set; }              // rubrica: 0 ultimo collegamento, 1 nome, 2 in linea prima

        // ---------------- questo PC visto da fuori
        public bool AcceptIncoming { get; set; } = true;   // gli altri possono chiedere di collegarsi
        public bool AllowInput { get; set; } = true;       // mouse e tastiera dall'altro PC
        public bool ShareAudio { get; set; } = true;       // manda l'audio del sistema all'altro PC
        public string PasswordSalt { get; set; } = "";     // password per l'accesso senza conferma ("" = nessuna)
        public string PasswordHash { get; set; } = "";
        public int PasswordIterations { get; set; } = AccessPassword.DefaultIterations;
        public bool AcceptMic { get; set; } = true;        // riproduce qui il microfono di chi si collega
        public string MicOutput { get; set; } = "";        // uscita per quel microfono ("" = cavo virtuale se c'è, altrimenti predefinita)
        public bool AllowResize { get; set; } = true;
        public bool AllowAdminRun { get; set; }             // chi comanda può avviare programmi come amministratore senza UAC (solo col servizio)      // chi si collega può adattare la risoluzione alla sua finestra
        public bool AllowDrive { get; set; } = true;       // chi si collega può montare qui una sua cartella come disco
        public bool AllowTunnel { get; set; } = true;
        public string Language { get; set; } = "";         // "" = lingua del sistema (una delle 36, altrimenti inglese)
        public string ToolbarDock { get; set; } = "sopra";  // plancia del collegamento: sopra, sinistra, destra (sempre a scomparsa)
        public int ManualPort1 { get; set; }                // porte aperte a mano sul router (inoltro): provate per prime; 0 = nessuna
        public int ManualPort2 { get; set; }
        public bool AutoUpdate { get; set; } = true;
        // (miglioria di Claude) collegamenti verso altri PC senza mouse né tastiera: si chiudono dopo questi minuti
        // (chiesto all'avvio finché non si sceglie «Nessun limite»)
        public int IdleLimitMin { get; set; } = 60;
        // (miglioria di Claude) PC per cui gli appunti non si condividono (casella «Appunti» nella plancia)
        public List<string> ClipShareOff { get; set; } = new();
        public bool IdleNoLimit { get; set; }       // le nuove versioni si scaricano e si installano da sole
        public string SkipAutoVersion { get; set; } = "";  // versione per cui si è scelto «Più tardi»: niente installazione da sola
        public bool AllowObservers { get; set; } = true;   // mentre uno comanda, altri possono chiedere di guardare (solo visione)
        public List<string> ResumeGrants { get; set; } = new();   // numero|input|scadenza: rientrano senza conferma dopo un aggiornamento
        public List<string> ResumeViewers { get; set; } = new();  // collegamenti da riaprire dopo l'aggiornamento di questo PC
        // PC che possono entrare senza conferma: numero|chiave pubblica. Sta qui (con il servizio: nella sua cartella,
        // solo SYSTEM e amministratori) e non nello storico condiviso, che ogni utente del PC può modificare:
        // scrivere «AllowUnattended» in quel file non basta più per aprire una porta di servizio.
        public List<string> Trusted { get; set; } = new();
        public bool TrustedMigrated { get; set; }
        public long ResumeUntil { get; set; }                      // fino a quando (ticks UTC)      // chi si collega può aprire tunnel di porte attraverso questo PC

        // ---------------- visore
        public int ZoomPercent { get; set; } = 0;          // 0 = adatta alla finestra
        public string Quality { get; set; } = "auto";      // auto, alta, media, bassa
        public bool PlayAudio { get; set; } = true;
        public bool ShowRemoteCursor { get; set; } = true;
        public int CornerX { get; set; } = int.MinValue;    // (miglioria di Claude) dove l'utente ha messo il riquadro «comandato da»
        public int CornerY { get; set; } = int.MinValue;
        public bool CornerSmall { get; set; }               // riquadro ridotto a una riga
        public bool HideNoticeShown { get; set; }           // avviso «resta attivo» già mostrato alla prima chiusura
        public bool SendMic { get; set; }                   // manda il microfono di qui al PC remoto
        public bool FitResolution { get; set; }             // chiedi al PC remoto la risoluzione della finestra
        public string VideoCodec { get; set; } = "auto";    // auto, h264, hevc, av1, jpeg (riquadri)
        public string SharedFolder { get; set; } = "";      // ultima cartella condivisa come disco
        public bool SharedReadOnly { get; set; }
        public TouchSettings TouchInput { get; set; } = new();   // telefono e tablet: gesti, velocità, barra dei tasti

        // ---------------- rete (gestita in automatico)
        // broker pubblici, cifrati con TLS (dalla 0.5.37; test.mosquitto.org usa la 8886, perché la sua 8883 ha un
        // certificato fatto in casa). Se la porta cifrata non passa si ripiega sulla 1883 (vedi Mqtt.ConnectAsync).
        // (miglioria di Claude) 0.7.0: due broker pubblici in più, anche loro cifrati (Eclipse IoT e Fluux, senza registrazione)
        // (miglioria di Claude) 0.7.4: tolti Eclipse e Fluux, aggiunti nella 0.7.0 ma mai raggiungibili sulla porta cifrata
        public static readonly string[] DefaultBrokers = { "mqtts://broker.hivemq.com:8883", "mqtts://test.mosquitto.org:8886", "mqtts://broker.emqx.io:8883" };
        private static readonly string[] Removed074 = { "mqtts://mqtt.eclipseprojects.io:8883", "mqtts://mqtt.fluux.io:8883" };
        private static readonly string[] OldDefaultBrokers = { "broker.hivemq.com:1883", "test.mosquitto.org:1883", "broker.emqx.io:1883" };
        public List<string> MqttBrokers { get; set; } = new(DefaultBrokers);

        /// <summary>
        /// Windows con il servizio: lo storico sta in ProgramData (storico.json), condiviso tra il servizio, che
        /// riceve i collegamenti, e il programma di ogni utente. null = storico dentro settings.json.
        /// </summary>
        public static string? SharedHistoryPath { get; set; }
        private DateTime _sharedStamp;

        public static string Folder
        {
            get
            {
                if (Platform.DataFolder != null) { Directory.CreateDirectory(Platform.DataFolder); return Platform.DataFolder; }
                // cartella «dati» accanto al programma (vedi DataPaths); se non si può, quella di sempre
                string? mine = null;
                try { mine = DataPaths.UserFolder(); } catch { }
                if (mine != null) return mine;
                string f = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData, Environment.SpecialFolderOption.Create), "IP-DESK-CTRL");
                Directory.CreateDirectory(f);
                return f;
            }
        }

        private static string FilePath => Path.Combine(Folder, "settings.json");
        private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

        public static AppSettings Load()
        {
            AppSettings s;
            try
            {
                s = File.Exists(FilePath)
                    ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings()
                    : new AppSettings();
            }
            catch { s = new AppSettings(); }
            s.History = s.History.Where(h => Identity.IsValidNumber(h.Number)).ToList();
            s.ReloadShared();
            s.MigrateTrusted();
            // elenco dei broker mai cambiato a mano: passa a quello cifrato
            if (s.MqttBrokers.Count == OldDefaultBrokers.Length && !s.MqttBrokers.Except(OldDefaultBrokers, StringComparer.OrdinalIgnoreCase).Any())
            {
                s.MqttBrokers = DefaultBrokers.ToList();
                s.Save();
            }
            // (miglioria di Claude) 0.7.4: Eclipse e Fluux (messi di serie dalla 0.7.0) non rispondevano mai in cifrato
            else if (s.MqttBrokers.Any(b => Removed074.Contains(b, StringComparer.OrdinalIgnoreCase)))
            {
                s.MqttBrokers = s.MqttBrokers.Where(b => !Removed074.Contains(b, StringComparer.OrdinalIgnoreCase)).ToList();
                if (s.MqttBrokers.Count == 0) s.MqttBrokers = DefaultBrokers.ToList();
                s.Save();
            }
            L.Current = s.Language;            // lingua scelta, o quella del sistema
            return s;
        }

        /// <summary>Rilegge lo storico condiviso se un altro processo l'ha cambiato.</summary>
        public void ReloadShared()
        {
            string? p = SharedHistoryPath;
            if (p == null) return;
            lock (_saveLock)
            {
                try
                {
                    if (!File.Exists(p)) return;
                    var stamp = File.GetLastWriteTimeUtc(p);
                    if (stamp == _sharedStamp) return;
                    var list = JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(p));
                    _sharedStamp = stamp;
                    if (list != null) History = list.Where(h => Identity.IsValidNumber(h.Number)).OrderByDescending(h => h.LastUtc).ToList();
                }
                catch { }
            }
        }

        /// <summary>Porta nello storico condiviso le righe di uno storico personale (le più recenti vincono).</summary>
        public void MergeHistory(IEnumerable<HistoryEntry> mine)
        {
            lock (_saveLock)
            {
                foreach (var h in mine)
                {
                    var cur = History.FirstOrDefault(x => x.Number == h.Number);
                    if (cur == null) History.Add(h);
                    else
                    {
                        if (cur.Alias.Length == 0) cur.Alias = h.Alias;
                        if (cur.Group.Length == 0) cur.Group = h.Group;
                        if (cur.PeerKey.Length == 0) cur.PeerKey = h.PeerKey;
                        cur.AllowUnattended |= h.AllowUnattended;
                        if (h.LastUtc > cur.LastUtc) { cur.LastUtc = h.LastUtc; cur.Outgoing = h.Outgoing; }
                        cur.Count = Math.Max(cur.Count, h.Count);
                    }
                }
                History = History.OrderByDescending(x => x.LastUtc).ToList();
            }
            Save();
        }

        private readonly object _saveLock = new();

        public void Save()
        {
            lock (_saveLock)
            {
                try
                {
                    string tmp = FilePath + ".tmp";
                    File.WriteAllText(tmp, JsonSerializer.Serialize(this, JsonOpts));
                    File.Move(tmp, FilePath, true);
                }
                catch { }
                string? p = SharedHistoryPath;
                if (p != null)
                {
                    // scritto sul posto: il file conserva i permessi dati dal servizio a tutti gli utenti
                    try
                    {
                        File.WriteAllText(p, JsonSerializer.Serialize(History, JsonOpts));
                        _sharedStamp = File.GetLastWriteTimeUtc(p);
                    }
                    catch { }
                }
            }
        }

        /// <summary>Il numero, con quella chiave, può entrare senza conferma (elenco protetto)?</summary>
        public bool IsTrusted(string number, string keyHex)
        {
            lock (_saveLock) return keyHex.Length > 0 && Trusted.Contains(number + "|" + keyHex.ToUpperInvariant());
        }

        public void SetTrusted(string number, string keyHex, bool on)
        {
            lock (_saveLock)
            {
                Trusted.RemoveAll(t => t.StartsWith(number + "|", StringComparison.Ordinal));
                if (on && keyHex.Length > 0) Trusted.Add(number + "|" + keyHex.ToUpperInvariant());
            }
            Save();
        }

        /// <summary>Una volta sola: i «senza conferma» dello storico passano nell'elenco protetto (scritti nel registro).</summary>
        private void MigrateTrusted()
        {
            if (TrustedMigrated) return;
            List<HistoryEntry> list;
            lock (_saveLock) list = History.Where(h => h.AllowUnattended && h.PeerKey.Length > 0).ToList();
            foreach (var h in list)
            {
                lock (_saveLock) if (!Trusted.Any(t => t.StartsWith(h.Number + "|", StringComparison.Ordinal))) Trusted.Add(h.Number + "|" + h.PeerKey.ToUpperInvariant());
                SessionLog.Write($"SICUREZZA {Identity.Format(h.Number)} resta tra i PC che entrano senza conferma (elenco protetto)");
            }
            TrustedMigrated = true;
            Save();
        }

        public HistoryEntry? Find(string number)
        {
            ReloadShared();
            lock (_saveLock) return History.FirstOrDefault(h => h.Number == number);
        }

        /// <summary>Aggiorna (o crea) la riga dello storico per un collegamento riuscito.</summary>
        public HistoryEntry Touch(string number, bool outgoing, string peerKeyHex, string os)
        {
            HistoryEntry h;
            ReloadShared();
            lock (_saveLock)
            {
                h = History.FirstOrDefault(x => x.Number == number) ?? new HistoryEntry { Number = number };
                if (!History.Contains(h)) History.Add(h);
                h.LastUtc = DateTime.UtcNow;
                h.Count++;
                h.Outgoing = outgoing;
                if (peerKeyHex.Length > 0) h.PeerKey = peerKeyHex;
                if (os.Length > 0) h.Os = os;
                History = History.OrderByDescending(x => x.LastUtc).ToList();
            }
            Save();
            return h;
        }
    }

    /// <summary>Registro degli errori (errori.log).</summary>
    public static class ErrorLog
    {
        public static void Write(string? text)
        {
            // un solo registro: gli errori finiscono in sessioni.log con la parola ERRORE
            if (string.IsNullOrWhiteSpace(text)) return;
            SessionLog.Write("ERRORE " + text.Trim().Replace("\r", "").Replace("\n", "\n    "));
        }
    }

    /// <summary>Registro delle sessioni: collegamenti, porte, broker.</summary>
    public static class SessionLog
    {
        internal static readonly object Lock = new();
        public static string FilePath => Path.Combine(DataPaths.Shared, "sessioni.log");

        /// <summary>Ogni riga scritta (testo senza data), per il registro in diretta della finestra di collegamento.</summary>
        public static event Action<string>? Written;

        // (miglioria di Claude) il registro tiene solo gli ultimi 30 giorni: le righe più vecchie si tolgono da sole
        private static DateTime _lastTrim = DateTime.MinValue;
        private const int KeepDays = 30;

        private static void TrimOld()
        {
            try
            {
                string cut = DateTime.UtcNow.AddDays(-KeepDays).ToString("yyyy-MM-dd");
                string first;
                using (var fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(fs)) first = r.ReadLine() ?? "";
                if (first.Length < 10 || string.CompareOrdinal(first.Substring(0, 10), cut) >= 0) return;
                string[] lines;
                using (var fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var r = new StreamReader(fs)) lines = r.ReadToEnd().Split('\n');
                int start = lines.Length;
                for (int i = 0; i < lines.Length; i++)
                {
                    var l = lines[i];
                    // le righe di seguito (errori su più righe, rientrate) restano con la loro riga di data
                    if (l.Length >= 10 && char.IsDigit(l[0]) && l[4] == '-' && string.CompareOrdinal(l.Substring(0, 10), cut) >= 0) { start = i; break; }
                }
                var keep = string.Join("\n", lines, start, lines.Length - start);
                string tmp = FilePath + ".tmp";
                File.WriteAllText(tmp, keep);
                File.Move(tmp, FilePath, true);
                if (!OperatingSystem.IsWindows()) try { Compat.SetUnixMode(FilePath, 0b110_110_110); } catch { }
            }
            catch { }
        }

        public static void Write(string line)
        {
            try { line = L.ToItalian(line); } catch { }
            try { Written?.Invoke(line); } catch { }
            lock (Lock)
            {
                try
                {
                    var fi = new FileInfo(FilePath);
                    if (fi.Exists && fi.Length > 5_000_000) File.Move(FilePath, FilePath + ".1", true);
                    else if (fi.Exists && DateTime.UtcNow - _lastTrim > TimeSpan.FromHours(12)) { _lastTrim = DateTime.UtcNow; TrimOld(); }
                    bool fresh = !File.Exists(FilePath);
                    // il servizio e il processo di supporto scrivono nello stesso file: se è occupato si riprova
                    byte[] data = System.Text.Encoding.UTF8.GetBytes($"{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}Z | {line}{Environment.NewLine}");
                    for (int i = 0; i < 20; i++)
                    {
                        try
                        {
                            using var fs = new FileStream(FilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                            fs.Write(data, 0, data.Length);
                            if (fresh && !OperatingSystem.IsWindows()) try { Compat.SetUnixMode(FilePath, 0b110_110_110); } catch { }
                            break;
                        }
                        catch (IOException) { System.Threading.Thread.Sleep(15); }
                    }
                }
                catch { }
            }
        }
    }
}
