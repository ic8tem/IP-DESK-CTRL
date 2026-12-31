# IP-DESK-CTRL

[![Sostieni il progetto su Ko-fi](https://img.shields.io/badge/Ko--fi-Sostieni%20il%20progetto-FF5E5B?logo=ko-fi&logoColor=white)](https://ko-fi.com/ic8tem)

Desktop remoto cifrato tra Windows (64 bit, 32 bit e ARM64), macOS (Apple Silicon e Intel), Linux (x86_64, aarch64, armv7l: .deb, .rpm, Slackware), Raspberry Pi (64 e 32 bit) e **Android**. Un unico programma: ogni PC è insieme **host** (si fa vedere e comandare) e **visore** (vede e comanda gli altri), senza che l'utente scelga niente.

Ogni PC ha un **numero fisso di 10 cifre** (es. `482 913 0675`) che non cambia mai: per collegarti a un PC scrivi il suo numero e premi **Collegati**. Sull'altro PC compare la richiesta da accettare.

## Funzioni

- **Numero fisso di 10 cifre**, creato al primo avvio e legato alla chiave crittografica del PC.
- **Storico dei collegamenti** nella finestra principale (in uscita e in arrivo), con **alias** per ricordare i numeri, data, durata, sistema operativo e pallino verde se il PC è in linea. Doppio clic per ricollegarsi.
- **Consenso** dell'utente del PC comandato a ogni collegamento (rifiuto automatico dopo 60 s), con la scelta di concedere mouse e tastiera o solo la visione. Per i PC di fiducia si può consentire l'**accesso senza conferma** (menu `···` dello storico).
- **Monitor multipli**: dalla plancia si sceglie quale schermo del PC remoto vedere, oppure tutti insieme.
- **Audio del sistema** del PC comandato riprodotto sul visore (32 kHz stereo).
- **Finestra adattabile**: zoom *Adatta* o in percentuale (25–200 %), schermo intero.
- **Plancia di comando in alto al centro**: finestra ⇄ schermo intero, zoom, monitor, qualità, audio, tasti speciali (Ctrl+Alt+Canc, Alt+Tab, Win/Cmd, Alt+F4, Stamp), aggiorna, disconnetti. A schermo intero si riduce a una linguetta: ricompare portando il mouse sul bordo alto. **Ctrl+Alt+Invio** passa da finestra a schermo intero e viceversa.
- **Copia e incolla**: il testo copiato su un PC si incolla sull'altro, nei due versi.
- **File tra i PC**: trascina file o cartelle sulla finestra del PC remoto e vengono incollati lì dove li lasci; dalla plancia (**File ▾**) prendi qui i file copiati (Ctrl+C) sul PC remoto, mandi quelli copiati qui o scegli file da mandare. I file ricevuti finiscono in `Scaricati/IP-DESK-CTRL` e negli appunti, pronti per Ctrl+V.
- Mentre il PC è comandato compare una piccola finestra sempre in primo piano con **Disconnetti** e l'interruttore di mouse e tastiera.
- **Password per l'accesso senza conferma** (facoltativa, Impostazioni): chi entra senza conferma deve dare anche la password; il visore può ricordarla per quel PC. Dopo 5 password sbagliate quel numero è bloccato per 10 minuti.
- **Riavvio del PC remoto** (plancia › Tasti › *Riavvia il PC remoto…*): la plancia aspetta che il PC torni in linea e si ricollega da sola (controlla ogni 15 s per 10 minuti).
- **Wake-on-LAN**: dallo storico (`···` › *Accendi*) si accende un PC spento. Dalla stessa rete il pacchetto parte direttamente; da fuori lo manda un altro PC acceso della stessa rete, solo se questo PC può entrare lì senza conferma. Il PC da accendere deve avere il Wake-on-LAN attivo nel BIOS e nella scheda di rete.
- **QR del numero**: il pulsante *QR* accanto al numero lo mostra come codice QR (`ipdesk:1234567890`); sul telefono *Inquadra QR* lo legge con un'app lettore QR compatibile e si collega.
- **Radio (IP-TRX-CTRL)**: se sul PC remoto è installato IP-TRX-CTRL, la plancia ha un pulsante che lo avvia lì e, se c'è, anche su questo PC.
- **Microfono verso il PC remoto** (plancia › *Microfono*): parli nei programmi del PC remoto. Perché arrivi come microfono serve un cavo audio virtuale sul PC remoto (VB-CABLE su Windows, BlackHole su Mac); su Linux il microfono virtuale «IP-DESK-CTRL-microfono» si crea da solo. Senza, la voce esce dalle casse.
- **Volume del PC remoto** (Tasti › Volume +, −, muto).
- **Risoluzione adatta** (plancia): il PC remoto passa alla risoluzione più adatta alla tua finestra o al telefono e a fine collegamento torna com'era (Windows e Linux X11).
- **Cartella condivisa come disco** (File ▾ › *Condividi una cartella come disco del PC remoto…*): la cartella scelta compare di là come unità (Windows, serve il servizio «WebClient»), in GVFS (Linux) o nel Finder (macOS), anche in sola lettura. I file passano nel canale cifrato.
- **Video compresso H.264 / H.265 / AV1** (plancia › *Video automatico*): con ffmpeg su tutti e due i PC lo schermo viaggia come video, con i codificatori hardware della scheda video se ci sono (NVIDIA NVENC, Intel Quick Sync, AMD AMF, Media Foundation, VideoToolbox) o con x264; molta meno banda e più fluidità. Su Windows: Impostazioni › *Scarica ffmpeg*; su Linux `sudo apt install ffmpeg`; su Mac `brew install ffmpeg`. Senza ffmpeg si usano i riquadri JPEG.
- **Tunnel di porte** (plancia › *Tunnel ▾*): un programma di qui si collega a 127.0.0.1:porta e arriva a un indirizzo visto dal PC remoto, per esempio **rigctld** (4532), **rotctld** (4533), **flrig** (12345), **fldigi** (7362) o l'**interfaccia web della radio**. Si salvano per ogni PC e si possono avviare da soli.
- **Controllo preliminare delle versioni**: nello storico compare la versione di ogni PC (⚠ se diversa) e prima di collegarsi il programma avvisa; con protocollo diverso non si collega e dice cosa aggiornare.
- **Avviso di nuova versione** nella schermata principale (controllo su GitHub all'avvio e ogni 12 ore).
- **38 lingue**, scelte in Impostazioni › «Lingua» o prese dal sistema; arabo, ebraico e urdu da destra a sinistra.
- **Sempre attivo**: la **X** della finestra la nasconde soltanto; IP-DESK-CTRL resta attivo con l'icona vicino all'orologio (barra dei menu su macOS), il PC resta raggiungibile e i collegamenti aperti continuano. Clic sull'icona per riaprirlo; per uscire davvero: clic destro sull'icona › **Esci da IP-DESK-CTRL**, oppure Impostazioni › **Esci dal programma**. Riavviarlo mentre è nascosto riapre la finestra di quello già attivo.

## Android

Lo stesso programma, per telefoni e tablet con Android 8.0 o successivo (`IP-DESK-CTRL-…-android.apk`).

- **Visore**: il dito fa da **touchpad** oppure, a scelta, **tocco diretto** (si clicca dove si tocca). Con il pulsante **✋** si sceglie il profilo dei gesti (Sofatap, Abitudini da touchpad, Pressione per il clic destro, Come la 0.4) e l'azione di ogni gesto, i tempi, la velocità del puntatore e i tasti della barra. **Pressione lunga** (profilo Sofatap): pannello scorciatoie, si sceglie il tasto scorrendo e si solleva il dito. **Due dita allargate**: zoom dell'immagine e spostamento. **Striscia sul bordo destro**: scorrimento. Il pulsante **Tastiera** apre la tastiera del telefono con la barra dei tasti speciali scelti (i tasti come frecce e Canc si ripetono tenendoli premuti); **🎤 Detta** manda al PC il testo dettato. Il testo arriva così com'è, qualunque sia la tastiera del PC.
- **Mouse e tastiera** Bluetooth o USB collegati al telefono o al tablet (anche Samsung DeX) vanno direttamente al PC remoto.
- **Host**: il telefono si fa vedere e comandare. Ad ogni collegamento Android chiede il consenso alla cattura dello schermo; per tocchi e testo va attivato una volta il servizio in Impostazioni › Accessibilità › IP-DESK-CTRL. I clic diventano tocchi, il trascinamento diventa scorrimento, il tasto destro ed Esc sono «Indietro», il tasto Win è «Home». L'audio del telefono (Android 10+) arriva al PC.
- Il telefono è raggiungibile col suo numero mentre l'app è aperta.
- **Inquadra QR** legge il QR del numero di un PC con un'app lettore QR compatibile (ZXing «Barcode Scanner» e simili); se non ce n'è, si scrive il numero a mano.

## Sicurezza

- Ogni PC ha una coppia di chiavi **ECDSA P-256** (Windows: DPAPI; macOS: Portachiavi; Linux: file cifrato con permessi 600).
- Il numero è ricavato dalla chiave pubblica (PBKDF2-SHA256, 100 000 iterazioni): chi si collega controlla che il PC che risponde abbia davvero la chiave di quel numero.
- A ogni collegamento: scambio **ECDH P-256 effimero** firmato da entrambi i PC, poi **AES-256-GCM** con due chiavi distinte (una per verso) e contatore anti-ripetizione; anche UDP è cifrato AES-256-GCM. Segretezza in avanti: le chiavi di sessione non si possono ricavare dopo.
- Sui broker MQTT passano solo indirizzo e porta (e, per il collegamento solo UDP e il Wake-on-LAN, candidati UDP, MAC e richieste), firmati con la chiave del PC e cifrati; i nomi dei canali derivano dal numero e non lo mostrano. La chiave dei datagrammi UDP nasce da uno scambio ECDH effimero firmato.
- Password dell'accesso senza conferma: il visore ricava dalla password una chiave PBKDF2-SHA256 (200 000 iterazioni, sale del PC) e la manda solo dentro il canale già cifrato; la password in chiaro non viaggia mai. Sul PC comandato restano solo il sale e un'impronta SHA-256 di quella chiave, che non basta per entrare. La password ricordata dal visore è protetta da un segreto che resta su quel dispositivo.
- Con il servizio di Windows la chiave privata del PC sta solo nel servizio (DPAPI di sistema): il programma gli chiede le firme e le verifica.

## Rete

Come IP-TRX-CTRL:

1. all'avvio il programma apre una porta casuale (TCP e UDP con lo stesso numero) sul router con **UPnP/NAT-PMP** e la **verifica dall'esterno** (ifconfig.co e portchecker.io); se non è raggiungibile ne prova un'altra;
2. lascia indirizzo pubblico, porta e indirizzo di rete locale, firmati e cifrati, sui **broker MQTT** pubblici (hivemq, mosquitto, emqx) e li aggiorna ogni 3 minuti;
3. il visore li legge e si collega **diretto** (prima la rete locale se i due PC sono nella stessa casa);
4. se non ci riesce chiede sul broker il **collegamento inverso**: è l'host a collegarsi alla porta del visore; se la rete del visore lascia uscire solo poche porte (443, 80…) l'host apre proprio quelle;
5. se anche il collegamento inverso non passa (due giri), i due PC si scambiano sul broker i **candidati UDP** (messaggi firmati) e fanno **tutto su UDP**: perforazione del NAT e un trasporto affidabile e ordinato (numeri di sequenza, conferme cumulative e selettive, ritrasmissione con tempo adattivo, finestra di congestione, pacchetti da 1150 byte) sotto lo stesso canale cifrato. La plancia mostra la strada: **TCP**, **UDP + TCP** o **solo UDP**;
6. con un collegamento TCP fatto, i due PC provano comunque **UDP** con perforazione del NAT (STUN): audio e movimenti del mouse passano lì; lo schermo resta su TCP.

Senza UPnP su nessuno dei due router di solito si arriva al collegamento **solo UDP**. Con NAT simmetrico (per esempio CGNAT dell'operatore) su entrambi i lati anche UDP può non passare.

## Note per sistema

- **Windows**: con l'installatore (come amministratore) e l'opzione **Accesso completo**, attiva di serie, si installa il servizio «IP-DESK-CTRL accesso completo». Durante i collegamenti accettati fa vedere e comandare anche le **richieste UAC**, la **schermata di blocco**, i **programmi avviati come amministratore** e permette **Ctrl+Alt+Canc**. Dalla versione 0.4 il servizio tiene anche **la rete**: il PC è raggiungibile **appena acceso, prima dell'accesso a Windows**, con lo stesso numero di prima (al primo avvio il programma passa la sua chiave al servizio). Se nessuno ha fatto l'accesso entrano solo i numeri «senza conferma» (con la password, se impostata); gli altri ricevono «nessuno al PC per accettare». Con un utente collegato la richiesta compare nel suo programma. Lo storico è condiviso in `dati\storico.json` nella cartella del programma. Senza il servizio (versione portatile o installazione per un solo utente) quelle schermate restano nere e il PC è raggiungibile solo con il programma aperto.
- **macOS**: al primo collegamento in arrivo concedi **Registrazione schermo** e **Accessibilità** (Impostazioni di Sistema › Privacy e sicurezza), poi riavvia il programma. Per mandare l'audio installa **BlackHole 2ch** e crea un *dispositivo a uscita multipla* (casse + BlackHole) in Configurazione MIDI Audio.
- **Linux e Raspberry Pi con X11**: tutto funziona (XGetImage, XTest, XRandR). Audio con `parec`/`pacat` (PulseAudio o PipeWire).
- **Wayland** (Raspberry Pi OS Bookworm, Sway…): schermo con `grim` (più lento, pochi fotogrammi al secondo), mouse e tastiera con `/dev/uinput` (il pacchetto .deb installa la regola udev: riavvia dopo l'installazione). GNOME e KDE su Wayland non permettono la cattura: scegli la sessione **Xorg** al login. Sul Raspberry si può passare a X11 con `sudo raspi-config` › Advanced Options › Wayland › X11.

## Scaricare

Gli installatori sono nella pagina **Releases**:

Windows: i pacchetti `win` servono per Windows 10 e 11; per **Windows 7 SP1, 8 e 8.1** ci sono i pacchetti `win7` (.NET 6, solo 64 e 32 bit).

| Distribuzione | File |
|---|---|
| Windows 64 bit | `…-win-x64-setup.exe` |
| Windows 32 bit | `…-win-x86-setup.exe` |
| Windows ARM64 (PC con Snapdragon) | `…-win-arm64-setup.exe` |
| Windows 7 SP1, 8, 8.1 - 64 bit | `…-win7-x64-setup.exe` (senza installare: `…-win7-x64-portatile.zip`) |
| Windows 7 SP1, 8, 8.1 - 32 bit | `…-win7-x86-setup.exe` (senza installare: `…-win7-x86-portatile.zip`) |
| Windows con Scoop | `scoop bucket add ip-desk-ctrl https://github.com/ic8tem/IP-DESK-CTRL` poi `scoop install ip-desk-ctrl` |
| Windows con Chocolatey | `ip-desk-ctrl.…nupkg` allegato alla release, poi `choco install ip-desk-ctrl -s .` |
| Linux x86_64 (64 bit) | `…-linux-x64-portatile.tar.gz` |
| Linux aarch64 (ARM 64 bit, PC e mini-PC non Raspberry) | `…-linux-arm64-portatile.tar.gz` |
| Debian / Ubuntu / Mint | `ip-desk-ctrl_…_amd64.deb` (`sudo apt install ./<file>.deb`) |
| Fedora / openSUSE | `ip-desk-ctrl-…-1.x86_64.rpm`, `…aarch64.rpm`, `…armv7hl.rpm` (`sudo dnf install ./<file>.rpm`) |
| Raspberry Pi OS 32 bit (armhf) | `ip-desk-ctrl_…_armhf.deb` |
| Raspberry Pi OS 64 bit (arm64) | `ip-desk-ctrl_…_arm64.deb` |
| Raspberry Pi Slackware ARM64 | `ip-desk-ctrl-…-aarch64-1_ic8tem.txz` (`installpkg`) |
| Linux armv7l | `…-linux-arm-portatile.tar.gz` |
| Arch / Manjaro / EndeavourOS / Arch Linux ARM | `ip-desk-ctrl-…-1-x86_64.pkg.tar.zst` · `…-aarch64.pkg.tar.zst` (`sudo pacman -U ./<file>`) |
| Qualsiasi Linux, un solo file (AppImage) | `…-x86_64.AppImage` · `…-aarch64.AppImage` |
| Snap | `ip-desk-ctrl_…_amd64.snap` · `…_arm64.snap` (`sudo snap install --dangerous --classic ./<file>`) |
| Flatpak (sessioni X11) | `…-x86_64.flatpak` · `…-aarch64.flatpak` (`flatpak install --user ./<file>`) |
| Alpine Linux (musl) | `…-linux-musl-x64-portatile.tar.gz` · `…-linux-musl-arm64-portatile.tar.gz` |
| Chromebook | l'APK Android, oppure il `.deb` nel Linux del Chromebook |
| macOS Apple Silicon (M1-M4) | `…-osx-arm64.dmg` (al primo avvio clic destro › Apri) |
| macOS Intel | `…-osx-x64.dmg` |
| macOS con Homebrew | `brew tap ic8tem/ip-desk-ctrl https://github.com/ic8tem/IP-DESK-CTRL` poi `brew install --cask ip-desk-ctrl` |
| Android 8.0 e successivi | `…-android.apk` |

L'installatore di Windows ha l'opzione per l'avvio automatico all'accesso, nascosto con la sola icona vicino all'orologio.
Per ogni sistema c'è anche una versione portatile.

## Aggiornamenti automatici

IP-DESK-CTRL controlla all'avvio e ogni 5 minuti se su GitHub c'è una versione nuova: in alto a destra compare **Nuova versione x.y.z** e, con l'opzione **Aggiornamenti automatici** (attiva di serie), dopo un minuto si scarica, si verifica (SHA-256) e si installa da sola, aspettando che non ci siano collegamenti aperti. Il programma si riapre e i collegamenti riprendono.

L'aggiornamento automatico c'è **per tutte le distribuzioni**, con queste eccezioni:

- **Android e Chromebook (APK)**: solo l'avviso; Android non lascia installare un'app da sola, l'APK si tocca a mano.
- **Snap**: si aggiorna da solo ma il sistema **chiede la password di amministratore**. I pacchetti .deb, .rpm, Arch e Slackware invece si aggiornano **senza password** (regola polkit per il solo script di aggiornamento, che scarica e verifica il pacchetto da GitHub).
- **Versioni portatili in una cartella di sistema** (non scrivibile dall'utente): solo l'avviso.

**Debian, Ubuntu, Mint e Raspberry Pi OS** (dalla 0.7.0): il `.deb` aggiunge anche l'archivio APT firmato di IP-DESK-CTRL, quindi le versioni nuove arrivano pure con `sudo apt update && sudo apt upgrade` e con gli aggiornamenti software della distribuzione. Togliendo il pacchetto se ne va anche l'archivio.

Del tutto senza domande: Windows con il servizio, Windows portatile, Scoop, Flatpak per l'utente, .deb, .rpm, Arch, Slackware, AppImage, Linux portatile e Alpine, macOS (salvo la password se l'app è in una cartella protetta). Dettagli nella [wiki](https://github.com/ic8tem/IP-DESK-CTRL/wiki/Installazione#aggiornamenti).

## Registri

Nella cartella dei dati (Impostazioni › Apri cartella dati): `sessioni.log`, un solo registro con collegamenti, porte, broker, UDP ed errori (righe «ERRORE»).

- Windows: `C:\Program Files\IP-DESK-CTRL\dati` (anche il servizio scrive lì); versione portatile: `dati` accanto al programma
- Linux e Raspberry Pi: `/opt/ip-desk-ctrl/dati`; AppImage: `dati` accanto al file; Snap e Flatpak: `~/.config/IP-DESK-CTRL`
- macOS: `~/.config/IP-DESK-CTRL`

## Storia delle versioni

Le versioni con protocollo diverso non si collegano tra loro: aggiorna tutti i dispositivi alla stessa versione principale (la 0.4.1 si collega con la 0.4.0; la 0.5 si collega con la 0.4).

### 0.7.6 — 31 dicembre 2026
- **«Disconnetti» sul PC comandato**: chiude sempre il collegamento, anche con il servizio di Windows. Prima, se la chiusura si bloccava, il riquadro «comandato da» restava aperto e i «Disconnetti» successivi non facevano nulla (segnalazione di IK0NHT). Ora la sessione si chiude al massimo in 8 secondi; con il servizio, se dopo 10 secondi il riquadro è ancora lì, il programma chiede al servizio se il collegamento c'è ancora: se non c'è il riquadro sparisce, se c'è ne richiede la chiusura.
- **Processo di sistema bloccato**: se il processo che cattura lo schermo e muove il mouse smette di rispondere, non blocca più mouse, tastiera e chiusura della sessione; dopo 20 secondi riparte da solo.
- **Collegamenti muti**: se dall'altro PC non arriva più niente per 90 secondi (i due PC si mandano un controllo ogni 2 secondi), il collegamento si chiude come caduto: sul PC comandato sparisce il riquadro «comandato da», il visore si ricollega da solo. Prima, passando dal relè MQTT o dal solo UDP, poteva restare aperto per sempre.
- **Riquadro «comandato da»**: si chiude anche quando il programma perde il collegamento con il servizio di Windows.

### 0.7.5 — 27 dicembre 2026
- **«Collegati» su un PC con la finestra già aperta**: la finestra torna davanti anche se era ridotta a icona o su un monitor che non c'è più e, se il collegamento era finito, si ricollega subito. Prima il clic non faceva nulla e il PC sembrava irraggiungibile.
- **PC comandato che si spegne o si riavvia**: avvisa chi lo comanda, che aspetta e rientra da solo appena il PC torna (per 10 minuti senza conferma, con il permesso di prima). Serve la 0.7.5 su tutti e due i PC.
- **PC remoto spento o bloccato**: dopo una caduta, se il PC remoto non si fa sentire sui server MQTT da più di 7 minuti, il visore smette i tentativi completi e aspetta che torni in linea, fino a 24 ore (pulsante «Riprova ora»). Anche dopo un riavvio che dura più di 10 minuti si continua ad aspettare. Il messaggio dice «spento, bloccato o senza internet» invece di consigliare UPnP.
- **Desktop remoto di Windows (RDP)**: con il servizio, la sessione lasciata scollegata da Desktop remoto si riporta sullo schermo del PC appena entra chi può comandarlo (il desktop torna visibile anche sul monitor del PC). Senza servizio compare un avviso chiaro con la proposta di installarlo, invece di «PC bloccato».
- **Router senza UPnP**: la ricerca del router e la prova esterna della porta non si ripetono più a ogni tentativo; l'esito vale 15 minuti.
- **Appunti**: il testo mandato appena collegati non va più perso mentre parte il processo di sistema.
- **Monitor virtuali**: quelli finiti sopra o sotto gli altri si mettono in fila a destra; con «Tutti gli schermi» il mouse nelle zone senza monitor va sul monitor più vicino (niente più falso «puntatore fermo»).
- **Video più fluido**: molte meno ripartenze del codificatore quando il Wi-Fi ha brevi rallentamenti.
- **Registro**: niente più avviso falso «scegli un solo schermo» all'inizio della sessione; con il servizio, dopo uno spegnimento improvviso, si legge cosa ha segnalato Windows (blocco, mancanza di corrente, schermata blu); tolte le righe innocue che sembravano errori.

### 0.7.4 — 25 dicembre 2026
- **Pulsante «Appunti» nella plancia**: acceso di serie. Spento, testo, immagini e file copiati non passano più da soli in nessuno dei due versi; la scelta si ricorda per ogni PC. Riaccendendo non parte niente di quello copiato nel frattempo; i file si possono sempre mandare con «File» o trascinandoli.
- **Server MQTT**: tolti Eclipse e Fluux, che dalla 0.7.0 non rispondevano mai sulla porta cifrata. Restano HiveMQ, Mosquitto ed EMQX, tutti cifrati; spariscono da soli anche dagli elenchi salvati.
- **Collegamenti inattivi**: il tempo conta solo mentre la finestra non si vede (ridotta a icona, nascosta o coperta del tutto da altre finestre; sul telefono, app in secondo piano). Chi guarda soltanto, per esempio per tenere d'occhio la stazione, non viene più chiuso. Corretta anche la chiusura di finestre con il collegamento già finito.
- **Grafica Intel con più monitor**: con la sola grafica Intel anche la codifica Media Foundation (hevc_mf, h264_mf) passa al software, come già Quick Sync.
- **Video**: se il visore non decodifica H.265 si prova H.264 prima di tornare ai riquadri JPEG.

### 0.7.3 — 24 dicembre 2026
- **Pulsanti GitHub e Ko-fi** nella finestra del programma. Nessun cambiamento nel collegamento.

### 0.7.2 — 23 dicembre 2026
- **Sloveno**: l'interfaccia passa da 37 a 38 lingue. Nessun cambiamento nel collegamento.

### 0.7.1 — 22 dicembre 2026
- **Mouse e tastiera con il servizio di Windows**: nella 0.7.0, sui PC con il servizio, mouse e tastiera venivano preparati prima che si collegasse il processo di sistema e non comandavano finché non venivano rifatti (con un visore più vecchio, mai). Ora si preparano di nuovo appena il processo di sistema è collegato.
- **Niente più «Il PC remoto è bloccato» falsi**: il servizio non vede il desktop dell'utente e lo scambiava per un PC bloccato. Ora, se serve, dice che il processo di sistema si sta riavviando.
- **Controllo del mouse fatto dal PC comandato**: lì comandi e puntatore si vedono insieme, senza ritardi di rete (nella 0.7.0 lo faceva il visore e scattava anche quando il puntatore arrivava solo in ritardo). Interviene solo se il puntatore resta fermo mentre arrivano i comandi, e l'avviso compare solo con un motivo vero. Le richieste dei visori 0.7.0 vengono ignorate quando il puntatore segue: niente più trascinamenti interrotti.

### 0.7.0 — 22 dicembre 2026
- **Mouse che non comanda il PC remoto**: mouse e tastiera del PC comandato sono pronti prima che il collegamento venga accettato (prima potevano arrivare dopo). Se il puntatore remoto non segue il mouse, il programma riprova da solo; se non basta, scrive il motivo: PC remoto bloccato, finestra UAC, solo visione o comandi che non arrivano. Con il PC remoto bloccato o sulla finestra UAC propone **Installa il servizio sul PC remoto…**. Un trascinamento rimasto «appeso» si sblocca da solo.
- **Ctrl+C sul PC remoto → Ctrl+V qui** per i file: funziona anche la prima volta (prima il primo annuncio veniva preso per file copiati prima del collegamento).
- **Trascinamento verso Mac e Linux**: i file portati fuori dalla finestra del visore arrivano sulla Scrivania (con il PC remoto Windows).
- **Più persone sullo stesso PC**: chi comanda insieme ad altri vede «Al PC remoto è collegato anche…» e l'avviso quando qualcuno si scollega.
- **Collegamenti inattivi**: all'avvio si sceglie dopo quante ore o minuti senza mouse, tastiera o tocco un collegamento si chiude da solo, oppure **Nessun limite** (e non lo chiede più). Un minuto prima compare l'avviso con **Resta collegato**. Si cambia in Impostazioni › *Collegamenti inattivi*.
- **Archivio APT firmato**: il `.deb` aggiunge l'archivio di IP-DESK-CTRL, così le versioni nuove arrivano anche con `sudo apt upgrade` e con gli aggiornamenti software della distribuzione, oltre che con l'aggiornamento automatico del programma.
- **Disinstalla ffmpeg** in Impostazioni (su Windows; su Mac e Linux indica il comando di brew o apt).
- **«Questo PC è comandato da…»** compare anche quando il collegamento passa dal servizio di Windows; nel riquadro della richiesta c'è **Mostra il riquadro**.
- **Schermi grandi (4K)**: un avviso propone come vederli: grandezza naturale (100 %), testi più grandi (risoluzione adatta alla finestra) o adattati alla finestra.
- **Rete**: due server MQTT cifrati in più (Eclipse IoT e Fluux), sempre prima di quelli non cifrati. Quando il collegamento passa dai server MQTT (ultima strada) un avviso spiega che l'immagine è lenta e come avere un collegamento veloce (UPnP sul router, Wi-Fi sul telefono).
- **Registro delle sessioni**: tiene gli ultimi 30 giorni e annota meglio i problemi di mouse, tastiera e appunti.

### 0.6.7 — 18 dicembre 2026
- **Immagine nitida in qualità automatica**: con la 0.6.6 la banda del video poteva scendere fino a 300 kbit/s anche su linee buone e l'immagine diventava sfocata e piena di aloni. Ora non scende sotto una soglia legata alla risoluzione (circa 1,5 Mbit/s a 1920×1080), cala al più del 30 % per volta e risale dopo 6 s senza blocchi.

### 0.6.6 — 17 dicembre 2026
- **Linee lente (4G, collegamento misto)**: in qualità automatica la banda del video compresso segue quello che la linea porta davvero. Se il video resta fermo ad aspettare le conferme scende sotto la velocità misurata; se scorre libero per 15 secondi risale del 30 %, fino al massimo di prima (6 Mbit/s, 10 in rete locale). Prima restava fissa a 6 Mbit/s e sul 4G si accumulava ritardo fino al blocco.
- **Code più corte**: 256 kB in TCP (prima 1 MB) e 512 kB nel collegamento solo UDP (prima 4 MB), così l'immagine non arriva più con secondi di ritardo.
- **Audio in TCP**: quando non c'è il canale UDP, i pezzi d'audio che troverebbero la coda piena si saltano invece di arrivare secondi dopo.

### 0.6.5 — 14 dicembre 2026
- **Cursore sulla rete mobile**: il movimento del mouse viaggia anche dal canale sicuro (al massimo 10 volte al secondo più la posizione finale); il PC comandato lo usa solo se dall'UDP non arriva niente. Il cursore si muove anche quando l'UDP della rete telefonica passa in un verso solo.

### 0.6.4 — 13 dicembre 2026
- **Sposta un programma su un nuovo monitor virtuale** (Windows x64): dal menu Tasti si sceglie un programma aperto sul PC remoto; IP-DESK-CTRL crea un monitor virtuale, ci porta la finestra a tutto schermo e lo apre in una nuova finestra del visore.
- **Monitor virtuali**: il puntatore arriva nel punto esatto anche sui monitor virtuali e con scale diverse tra i monitor (barra delle applicazioni e pulsante Start).
- **Collegamento dal telefono in rete mobile**: se dall'altra parte c'è un NAT simmetrico (CGNAT degli operatori), la perforazione UDP prova anche le 1024 porte vicine a quella prevista.

### 0.6.3 — 10 dicembre 2026
- **Trascinamento dentro una cartella (Windows)**: i file lasciati sopra l'icona di una cartella, in Esplora file o sulla Scrivania, finiscono dentro quella cartella, in tutti e due i versi; lasciati nello spazio vuoto di Esplora file vanno nella cartella aperta, lasciati su un altro programma si incollano lì come prima.

### 0.6.2 — 6 dicembre 2026
- **Riquadro «Questo PC è comandato da…»**: si trascina dove si vuole tenendo premuto il tasto sinistro, il pulsante «–» lo riduce a una riga («+» lo riapre); posizione e riduzione restano per i collegamenti successivi.

### 0.6.1 — 4 dicembre 2026
- **Android**: corretta la chiusura improvvisa dell'app durante i collegamenti UDP (errore «Arg_CryptographyException»): la cifratura non viene più usata da più parti del programma nello stesso istante.

### 0.6.0 — 4 dicembre 2026
- **Monitor virtuali (Windows x64)**: l'installatore include il driver open source Virtual Display Driver; dal visore, nel menu Tasti, «Aggiungi/Togli un monitor virtuale» crea o toglie monitor sul PC remoto (fino a 8), anche su un mini PC senza schermi.
- **Più monitor insieme**: con il pulsante ⧉ (plancia o menu Tasti) un altro schermo dello stesso PC remoto si apre in una finestra separata.
- **Stampa remota nei due versi**: «Stampa un documento sul PC remoto…» manda un documento qualsiasi alla stampante di là; con «Fai arrivare qui le stampe del PC remoto» sul PC Windows remoto compare la stampante «IP-DESK-CTRL» e quello che ci si stampa esce dalla stampante di qua.
- **Avvisi sul telefono (Android)**: nel «···» di un collegamento precedente, «Avvisami…»: ogni ora l'app controlla quel PC e avvisa se si spegne, si riaccende o rifiuta una richiesta di collegamento.
- **Ripresa dei file dopo una caduta**: se il collegamento cade durante un invio di file e torna entro 30 minuti, il trasferimento riparte da dove era rimasto (servono la 0.6.0 da tutte e due le parti).
- **Immagini negli appunti**: le immagini copiate passano da un PC all'altro su Windows, macOS, Linux e Android; il testo copiato prima di collegarsi arriva subito e prima di ogni Ctrl+V.
- **Ricollegamento più tenace**: dopo una caduta il visore riprova per 30 minuti e subito quando cambia la rete.
- **Meno traffico a schermo fermo**: con piccoli cambiamenti (un orologio, un cursore) e nessun comando la cattura scende a 10 immagini al secondo.

### 0.5.45 — 4 dicembre 2026
- **Android, l'app si chiudeva da sola dopo pochi secondi (0.5.43–0.5.44)**: il controllo del cambio di rete non può più far chiudere l'app e parte solo a programma avviato.
- **Android, errori che chiudono l'app**: l'app prova a restare aperta, annota l'errore e al riavvio propone di condividerne il dettaglio («L'app si è chiusa per un errore» → Condividi il registro).

### 0.5.44 — 3 dicembre 2026
- **Windows su ARM (Snapdragon)**: l'installatore della versione x64 si accorge di essere su un PC ARM, avvisa e propone la versione arm64 giusta (in emulazione la x64 non cattura bene lo schermo e non comanda); chi ha già la x64 su un PC ARM passa da solo alla arm64 con il prossimo aggiornamento automatico.

### 0.5.43 — 3 dicembre 2026
- **Accessi a questo PC**: nuovo pulsante accanto ai collegamenti precedenti con l'elenco di chi si è collegato a questo PC, quando, per quanto e da dove (UDP, TCP o relè), e di chi è stato rifiutato e perché; ricerca, solo i rifiutati, totali. Tiene l'ultimo anno; si riempie da questa versione.
- **Android, tocco diretto di base sui tablet**: sui tablet si parte con «si clicca dove si tocca», sui telefoni resta il touchpad; la scelta fatta con il pulsante ✋ resta quella.
- **Android, ricollegamento al cambio di rete**: quando il telefono passa da Wi-Fi a dati mobili o cambia rete, il collegamento si controlla subito e, se non risponde, si ricollega in pochi secondi invece di restare appeso.

### 0.5.42 — 2 dicembre 2026
- **Android, schermo sempre acceso anche quando si guarda**: con il telefono o il tablet che guarda un altro PC lo schermo non va più in standby finché la finestra del collegamento è aperta (prima restava acceso solo quando era il telefono a farsi vedere, e in standby il collegamento cadeva). Vale anche dopo una rotazione o un ritorno all'app.

### 0.5.41 — 30 novembre 2026
- **Trascinare dal PC remoto verso il proprio PC, fino in fondo**: lasciando il trascinamento sulla Scrivania o in una cartella aperta in Esplora file (anche nella scheda giusta di Windows 11), i file arrivano proprio lì, come un normale trascinamento; prima finivano in Scaricati con l'invito a incollarli. Su un'altra finestra restano in Scaricati e negli appunti come prima.
- **Registro più preciso sul consumo**: la riga «SCHERMO ultimo minuto» conta anche il processore del processo che cattura lo schermo e di ffmpeg che codifica il video (prima solo il servizio, la parte più leggera).
- **Broker MQTT cifrati**: se la porta cifrata di un broker da quella rete non risponde mai, la si riprova sempre più di rado (30 minuti, poi 1, 2, 4… fino a 12 ore) invece di ogni mezz'ora, e il registro non si riempie dello stesso avviso; attesa per il collegamento cifrato portata a 8 secondi.
- Chiudendo una sessione in modo video non compare più l'avviso «codificatore fermo, torno ai riquadri».

### 0.5.40 — 28 novembre 2026
- **Meno lavoro per processore e memoria, stessa qualità**: il visore in modo video usa sempre lo stesso spazio per ogni fotogramma decodificato (prima ne creava uno nuovo da 8 MB a fotogramma Full HD, circa 200 MB al secondo da far ripulire); in modo riquadri i blocchi temporanei vengono presi in prestito e restituiti; a schermo fermo il PC comandato non copia più l'immagine di riferimento e non la rimpicciolisce di nuovo.
- **Processore e memoria nel registro**: ogni minuto la riga «SCHERMO ultimo minuto» riporta anche il processore usato dal programma (in % del PC), la memoria occupata e quella di ffmpeg.

### 0.5.39 — 27 novembre 2026
- **Slovacco**: l'interfaccia passa da 36 a 37 lingue, le stesse degli altri programmi IC8TEM (YA-NEC, YA-MS, YAEC, E-LAYER ANALYZER, LIVETROPOVHF, YA-GT). Nessun cambiamento nel collegamento: la 0.5.39 si collega con la 0.5.38 come prima.

### 0.5.38 — 26 novembre 2026
- **IPv6**: se il PC ha un indirizzo IPv6 globale, il programma ascolta anche in IPv6 sulla stessa porta e lo annuncia sui broker; il visore prova per primo il collegamento diretto IPv6 (3 secondi), poi le strade IPv4 di sempre. La perforazione UDP scambia anche i candidati IPv6: in IPv6 non c'è NAT e il firewall del router di solito lascia passare i pacchetti che partono dai due lati insieme, anche quando in IPv4 si è dietro l'IP condiviso dell'operatore. Molti collegamenti che finivano sul relè MQTT lento passano così in diretta.
- **PCP verso il router** (Port Control Protocol, il successore di NAT-PMP): apre il varco nel firewall IPv6 per la porta del programma (rinnovato ogni 50 minuti) e, in IPv4, la porta quando UPnP e NAT-PMP non rispondono. Se il router non lo conosce non succede niente; il registro dice com'è andata.
- Compatibile con le versioni vecchie: i dati IPv6 viaggiano in coda ai messaggi e chi non li conosce li ignora. Per l'IPv6 servono la 0.5.38 su tutti e due i PC.

### 0.5.37 — 26 novembre 2026
- **Broker MQTT cifrati con TLS di serie**: hivemq ed emqx sulla 8883, test.mosquitto.org sulla 8886 (la sua 8883 usa un certificato fatto in casa). Chi non aveva cambiato l'elenco passa da solo a quello cifrato. Le versioni vecchie (in chiaro) e nuove (cifrate) si parlano lo stesso sugli stessi broker. Se la porta cifrata non risponde entro 5 secondi (reti che la bloccano, certificati vecchi su Windows 7) si ripiega sulla 1883 per 30 minuti e il registro lo dice; i messaggi restano comunque firmati e cifrati da un PC all'altro.

### 0.5.36 — 26 novembre 2026
- **Elenco protetto dei PC «senza conferma»**: con il servizio di Windows l'elenco dei numeri che entrano senza conferma sta nella cartella del servizio (solo sistema e amministratori), non più nello storico condiviso che ogni utente del PC può modificare. Prima un programma maligno, anche da un altro account senza privilegi, poteva aggiungersi da solo. I numeri già autorizzati passano da soli nell'elenco protetto e il registro li elenca con righe «SICUREZZA».
- **Chiave del PC chiamato ricordata**: se lo stesso numero risponde con una chiave diversa dalle altre volte, il collegamento si ferma prima di mandare qualunque cosa (password ricordata compresa).
- **Freno alle richieste**: un numero rifiutato non può richiedere per 2 minuti; oltre 5 richieste in un minuto da numeri sconosciuti, per 3 minuti quelli sconosciuti vengono respinti da soli. Chi è nella rubrica passa sempre.
- **Wake-on-LAN**: la richiesta di accendere un PC della stessa rete è accettata solo dai PC dell'elenco protetto.
- **GitHub**: analisi CodeQL a ogni modifica, avvisi e aggiornamenti di sicurezza Dependabot, segnalazioni private delle falle (`SECURITY.md`).

### 0.5.35 — 25 novembre 2026
- **File trascinati sul PC remoto: vanno dove li lasci**: lasciati sulla Scrivania finiscono sulla Scrivania, lasciati in una cartella aperta finiscono in quella cartella (l'incolla ora li sposta invece di copiarli). Se lì non si può incollare restano in Scaricati\IP-DESK-CTRL dell'utente.
- **Cartella dei file ricevuti con il servizio di Windows**: il processo di supporto gira come utente di sistema e indicava il profilo di sistema (`C:\Windows\system32\config\systemprofile`), invisibile all'utente e illeggibile per Esplora file. Ora la cartella la trova il servizio partendo dall'utente collegato a Windows, e il profilo di sistema viene sempre scartato. All'inizio di ogni collegamento il registro dice dove andranno i file.

### 0.5.34 — 23 novembre 2026
- **Trascinamento dal PC remoto verso il tuo**: su Windows, mentre tieni premuto il tasto, il programma guarda dove sta davvero il puntatore sullo schermo; appena esce dalla finestra del visore chiede i file al PC remoto. Prima si basava solo sugli spostamenti visti dalla finestra e, uscendo di scatto, il trascinamento non partiva. Se l'altro PC ha una versione troppo vecchia, il registro lo dice.
- **File ricevuti dal servizio di Windows**: non finiscono più in `C:\Windows\system32\config\systemprofile\Downloads`. Il servizio cerca la cartella dell'utente collegato in tre modi (profilo, registro, nome utente) e scrive nel registro quale non ha funzionato; se fallissero tutti usa `C:\Users\Public\Downloads\IP-DESK-CTRL`.
- **Avviso Quick Sync solo nel registro**: «grafica integrata Intel non usata con 2 monitor» non compare più a ogni collegamento.
- **Chiusura durante un invio di file**: nel registro resta un normale «collegamento chiuso», non più un errore del programma.

### 0.5.33 — 23 novembre 2026
- **Cattura rallentata a schermo fermo**: se lo schermo del PC comandato non cambia e chi guarda non muove il mouse né preme tasti, la cattura scende a 5 volte al secondo dopo 3 secondi e a 2 volte al secondo dopo 30 secondi. Al primo movimento del mouse (anche sul PC comandato), tasto o cambio dello schermo torna subito alla velocità piena. Nelle sessioni di ore la scheda grafica lavora molto meno: il quinto blocco del PC IW2DNI (22/11) è avvenuto dopo 10 ore di sessione con la codifica software, quindi la sola esclusione di Quick Sync non bastava.

### 0.5.32 — 23 novembre 2026
- **Immagine adattata alla finestra di chi guarda**: con lo zoom su «Adatta», il PC remoto non manda più pixel di quelli che la finestra può mostrare (uno schermo 4K visto in una finestra 1280×720 viaggia a 1280×720): meno banda e meno lavoro su entrambi i PC, stessa resa. Con uno zoom fisso o ingrandendo con le dita torna l'immagine intera. Non cambia la risoluzione del PC remoto, quindi funziona anche con la sola visione. Serve la 0.5.32 su entrambi i PC.
- **Qualità «Rete locale (bassa latenza)»**: 60 fotogrammi al secondo e video a 20 Mbit/s. In «Automatica», con collegamento diretto e ping sotto i 12 ms, si passa da soli a 50 fotogrammi al secondo (video a 10 Mbit/s).
- **Prudenza con la scheda video**: per i blocchi con `hevc_qsv` delle versioni precedenti, quando codifica la scheda video (Quick Sync, NVENC, AMF…) si resta al massimo a 30 fotogrammi al secondo e 12 Mbit/s, e il codificatore si riapre al massimo una volta ogni 5 secondi quando si ridimensiona la finestra. I 50-60 fotogrammi al secondo valgono per la codifica software (x264) e per i riquadri JPEG.
- **Voci della qualità tradotte** in tutte le lingue (prima restavano in italiano).
- **Note di terze parti**: aggiunto FFmpeg (licenza GPL, scaricato a parte) e la sigla SPDX GPL-3.0-or-later.

### 0.5.31 — 21 novembre 2026
- **Grafica integrata Intel più prudente**: i blocchi completi del PC visti con Intel Quick Sync sono avvenuti tutti su un PC con tre monitor collegati alla grafica integrata, mentre codificava in H.265 (`hevc_qsv`). Ora, se al PC comandato sono collegati **due o più monitor**, la grafica integrata Intel non si usa per il video e la codifica la fa il processore (x264); a chi comanda compare un avviso. Con **un solo monitor**, in modalità automatica si usa Quick Sync solo per H.264 (`h264_qsv`) e non più per H.265 o AV1. Le schede NVIDIA e AMD non cambiano.
- **Codifica software sempre pronta**: la prova dei codificatori all'avvio controlla sempre anche x264, x265 e SVT-AV1; prima, se c'era un codificatore hardware per lo stesso formato, quello software non veniva provato e non era disponibile come riserva.

### 0.5.30 — 21 novembre 2026
- **Nuove versioni trovate prima**: il controllo passa da ogni 30 minuti a **ogni 5 minuti**. Il controllo frequente guarda solo il rimando della pagina «ultima versione» di GitHub, che non ha limiti; i dettagli si chiedono all'API di GitHub solo quando c'è davvero una versione nuova, così anche più PC dietro la stessa connessione non superano le 60 richieste all'ora concesse senza account.
- **Collegamenti ripresi anche quando aggiorna il servizio**: se questo PC si aggiorna tramite il servizio di Windows mentre hai collegamenti aperti, il programma si chiude, il servizio lo riapre aggiornato e i collegamenti si riaprono da soli (prima si riprendevano solo con l'aggiornamento fatto dal programma).
- **Trascinamento verso di te**: il controllo che il PC remoto lo supporti si fa al momento del trascinamento (prima si faceva troppo presto e restava spento).
- **File copiati prima del collegamento**: invece di ignorarli in silenzio, il visore avvisa che sul PC remoto ci sono file copiati e mostra il pulsante **Prendili qui**.

### 0.5.29 — 21 novembre 2026
- **Trascinamento dal PC remoto verso il tuo**: trascina un file in Esplora file del PC remoto e portalo fuori dalla finestra del visore (o sul bordo, a schermo intero): sul PC remoto una finestrella invisibile raccoglie il file lasciato e lo manda qui, in Scaricati e negli appunti, pronto da incollare con Ctrl+V. Serve la 0.5.29 su tutti e due i PC.
- **File ricevuti con il servizio, cartella giusta**: i file trascinati o incollati verso un PC con il servizio di Windows potevano finire in `C:\Windows\system32\config\systemprofile\Downloads`, la cartella del sistema che l'utente non vede. Ora vanno sempre in Scaricati\IP-DESK-CTRL dell'utente collegato.
- **File copiati sul PC comandato, diagnosi**: se sul PC comandato si copiano file ma il processo di sistema non riesce a leggerli dagli appunti, il registro ora dice perché (appunti occupati, file annunciati ma non consegnati dal programma che li ha copiati, tempo scaduto) ed elenca i formati presenti negli appunti; prima restava tutto in silenzio. Si legge anche il formato «FileNameW» quando manca quello classico dei file.

### 0.5.28 — 21 novembre 2026
- **Protezione dai blocchi del driver grafico**: alcuni driver (visto con Intel Quick Sync, `hevc_qsv`) possono bloccare tutto il PC comandato dopo un po' di codifica video in hardware, tanto che serve staccare la corrente. Ora, mentre si codifica in hardware, IP-DESK-CTRL tiene un segnaposto: se il PC viene riacceso e il segnaposto è rimasto, vuol dire che si è spento o bloccato durante la codifica, e per 30 giorni usa solo la codifica software (x264). Lo scrive nel registro e lo dice anche a chi comanda. Per riattivare prima la codifica in hardware basta cancellare `video-hw-sospeso.txt` nella cartella dati.

### 0.5.27 — 21 novembre 2026
- **Trascinamento dei file, diagnosi e riserva**: all'apertura del visore il registro dice se la finestra ha il bersaglio di trascinamento di Windows (OLE) e a che livello gira il programma (utente normale o amministratore). Se il bersaglio manca, o il programma gira da amministratore (Windows blocca il trascinamento da Esplora risorse verso i programmi da amministratore), i file si accettano anche con il vecchio sistema di Windows (WM_DROPFILES), che Windows lascia passare se lo si permette.
- **Installatore**: «Avvia IP-DESK-CTRL» a fine installazione apre il programma da utente normale e non più da amministratore.

### 0.5.26 — 21 novembre 2026
- **Ricollegamento automatico**: se il collegamento cade per la rete («collegamento interrotto», tempo scaduto) e non perché l'altro PC l'ha chiuso, il visore si ricollega da solo: fino a 6 tentativi in circa 3 minuti, con «Annulla» sempre disponibile. Solo se non ci riesce compare la finestra «Collegamento terminato» con «Ricollegati».
- **Trascinamento su tutta la finestra**: i file si possono lasciare in qualsiasi punto della finestra del visore. Prima erano accettati solo sopra l'immagine del PC remoto: sulle bande ai lati, sopra la plancia o sopra un avviso Windows rifiutava il trascinamento.
- **Appunti nel registro all'inizio della sessione**: una riga dice se la condivisione degli appunti con l'altro PC è attiva, se vale anche per i file e quale sistema di appunti si usa; se non è attiva, perché.
- **Registro del collegamento**: la verifica esterna della porta «RAGGIUNGIBILE» compariva con ✗ rossa quando uno dei due servizi di prova non rispondeva; ora ha la ✓.

### 0.5.25 — 21 novembre 2026
- **Aggiornamento che non riparte, corretto**: dalla 0.5.21 l'installatore, per chiudere il programma rimasto aperto, chiudeva anche tutti i processi «figli» di IP-DESK-CTRL. Ma l'installatore stesso è figlio di IP-DESK-CTRL (del programma che lo lancia, o del servizio quando si aggiorna da solo): si chiudeva a metà, senza finire l'installazione né riaprire il programma, e il PC restava fuori linea finché qualcuno non lo riavviava a mano. Ora chiude solo il programma e i suoi processi di sistema, non sé stesso.
- **Riavvio del PC remoto anche con un account senza diritti**: senza il servizio di Windows il riavvio passava solo da shutdown.exe, e se Windows lo negava all'account (utente senza diritti di arresto o criterio dell'organizzazione) non succedeva niente. Ora si provano tre strade: il servizio (funziona sempre, qualunque sia l'account), shutdown.exe e le API di Windows con il privilegio di arresto. Se nessuna funziona il visore lo dice chiaramente e propone di installare il servizio sul PC remoto. Ogni tentativo va nel registro con il motivo.

### 0.5.24 — 21 novembre 2026
- **Appunti nel registro**: quando chi comanda preme Ctrl+C, Ctrl+X o Ctrl+V, sessioni.log del PC comandato scrive cosa c'era negli appunti prima e dopo (testo, quanti file, niente) e dove andrà: verso chi comanda, oppure perché non è cambiato niente (niente selezionato, programma da amministratore senza servizio, schermata protetta di UAC o di blocco). In tutti e due i PC si vede anche quando il testo copiato parte, arriva e finisce negli appunti, quando i file copiati vengono annunciati e se il visore li prende o perché no, e gli errori di lettura degli appunti, che prima venivano ignorati in silenzio.

### 0.5.23 — 21 novembre 2026
- **Avviso UAC nella plancia**: quando sul PC remoto si apre una richiesta UAC, il visore lo dice chiaramente: con il servizio «la vedi sullo schermo, rispondi Sì o No», senza il servizio «non si vede da qui, deve rispondere chi è al PC».
- **Servizio installabile a distanza**: se il PC remoto ha IP-DESK-CTRL installato con l'installatore ma senza il servizio, da Tasti ▾ (o dall'avviso UAC) si chiede di installarlo. Chi è al PC risponde Sì alla richiesta di Windows una volta sola, il programma si riavvia lì con lo stesso numero e il collegamento riprende da solo con l'accesso completo (UAC, schermata di blocco, Ctrl+Alt+Canc, programmi da amministratore).
- **Avvia come amministratore** (Tasti ▾): con il servizio, apre sul PC remoto Prompt dei comandi, PowerShell, Gestione attività, Editor del Registro, Servizi, Gestione computer o Gestione dispositivi già da amministratore, senza la richiesta UAC. È spento di serie: lo permette chi è al PC remoto in Impostazioni, e solo se il suo account è amministratore. Ogni avvio va nel registro.
- **Registrazione e privacy**: prima di registrare una finestra spiega che il video riprende tutto lo schermo remoto e chiede di confermare il consenso di chi usa quel PC; chi è davanti al PC remoto vede un avviso rosso «Sessione registrata» finché la registrazione è attiva.
- **«Adatta la risoluzione» rispettato anche dal servizio**: se chi è al PC toglieva il permesso nelle Impostazioni, il servizio non lo sapeva e la risoluzione cambiava lo stesso.

### 0.5.22 — 21 novembre 2026
- **Gestione file a due pannelli** (File ▾ › «Gestione file a due pannelli…»): a sinistra le cartelle di questo PC, a destra quelle del PC remoto, con dischi e cartelle utente (Desktop, Documenti, Scaricati, Immagini) a portata di mano. Si trasferisce nei due versi con i pulsanti → e ←, con il doppio clic, trascinando da un pannello all'altro o da Esplora risorse sul pannello remoto; si creano cartelle, si rinomina (F2) e si elimina (Canc, con conferma). I trasferimenti vanno in coda, uno alla volta, con avanzamento e velocità, e si possono fermare. Sul PC remoto si lavora con i permessi dell'utente collegato, anche quando il collegamento lo riceve il servizio. È anche l'alternativa al trascinamento quando Windows lo blocca.
- **Chat**: pulsante «Chat» nella plancia. Chi è davanti al PC comandato vede aprirsi una finestra in primo piano e risponde da lì (anche dal pulsante «Chat» nel riquadro del collegamento in arrivo). I messaggi restano nel registro.
- **Lavagna** (✎ nella plancia): si disegna con il mouse sopra l'immagine e i tratti rossi compaiono sullo schermo del PC remoto, per indicare un pulsante o una riga. Clic destro cancella; ripremendo ✎ si torna a comandare e i disegni spariscono. Sul PC remoto la lavagna si toglie anche con un clic o da sola dopo 20 secondi senza nuovi tratti.
- **Registrazione della sessione** (⏺ nella plancia): l'immagine del PC remoto va in un video MP4 nella cartella Video\IP-DESK-CTRL, finché non si preme ⏹ o ci si scollega. Serve ffmpeg (lo stesso del video compresso).
- **Rubrica**: i collegamenti precedenti si possono mettere in gruppi (··· › «Metti in un gruppo…»), cercare per nome, numero o gruppo e ordinare per ultimo collegamento, nome o «in linea prima»; per ogni gruppo si vede quanti PC sono in linea.
- **Relè sul broker MQTT**: quando tra i due PC non passa niente (né diretto, né inverso, né solo UDP: per esempio con l'IP condiviso dell'operatore da entrambe le parti) il collegamento passa dal broker MQTT, sempre cifrato da un capo all'altro. È lento e l'immagine si alleggerisce, ma ci si collega lo stesso. Funziona tra PC entrambi alla 0.5.22.
- **Risoluzione adattata anche con il servizio**: «Adatta risoluzione» non cambiava lo schermo dei PC con il servizio di Windows («Monitor DISPLAY1 non trovato»), perché il servizio non vede gli schermi dell'utente. Ora la cambia il processo di sistema nella sessione dell'utente, e a fine collegamento la rimette com'era.

### 0.5.21 — 20 novembre 2026
- **Mai come amministratore**: se IP-DESK-CTRL viene avviato come amministratore su un PC con il servizio, si riavvia da solo come utente normale. Tutto quello che richiede i privilegi (UAC, schermata di blocco, programmi da amministratore, Ctrl+Alt+Canc) lo fa già il servizio, mentre un programma avviato come amministratore non riceve i file trascinati da Esplora risorse: Windows lo impedisce. Nella versione portatile, senza il servizio, resta come lo si avvia.
- **Trascinamento dei file nel registro**: inizio sopra la finestra del visore, uscita senza rilasciare, rilascio con il numero di file, e sul PC remoto l'esito dell'incolla, per capire dove si ferma quando non funziona.
- **Aggiornamento con il servizio senza «timed out»**: se un altro PC aveva appena chiesto a questo di aggiornarsi, il servizio stava già installando la versione nuova e la finestra di aggiornamento del programma, chiedendo la stessa cosa, si fermava dopo 5 secondi con «The operation has timed out». Ora il servizio risponde che l'aggiornamento è già in corso, il programma aspetta fino a un minuto se il servizio è occupato e non apre la sua finestra quando l'aggiornamento lo sta già facendo il servizio: anzi si chiude subito, e lo riapre il servizio a installazione finita. In più l'installatore stesso chiude il programma rimasto aperto: chiudendo la finestra il programma si nasconde vicino all'orologio invece di uscire, e l'installatore restava fermo ad aspettarlo finché qualcuno non lo chiudeva a mano.
- **Intestazione in ordine**: un messaggio di stato lungo (per esempio «… ha una versione più nuova: il servizio aggiorna IP-DESK-CTRL…») allargava la fila in alto a destra fino a coprire il titolo e i pulsanti. Ora lo stato in alto resta su una riga corta, con il testo intero al passaggio del mouse, e il messaggio dell'aggiornamento va nella riga di stato sotto il numero.

### 0.5.20 — 20 novembre 2026
- **Registro in diretta nel collegamento**: la finestra «Collegamento a …» mostra sotto lo stato una finestrella scura, come quella dell'abbinamento di IP-TRX-CTRL, con ogni passo del collegamento, l'ora al millesimo e un segno colorato (▶ inviato, ◀ ricevuto, ✓ riuscito, ✗ non riuscito): broker, porte, collegamento inverso, UDP, aggiornamento dell'altro PC. Se il collegamento non riesce resta visibile per vedere dove si è fermato; «Copia registro» copia tutto negli appunti.
- **Processo di sistema che riparte da solo**: su un PC con il servizio, quando la sessione di Windows cambia (utente scollegato, cambio utente, desktop remoto) il processo di sistema che fa vedere e comandare lo schermo si chiudeva e per il resto della sessione mouse e tastiera non arrivavano più. Ora riparte da solo nella sessione attiva entro pochi secondi.
- **Arresti del servizio nel registro**: se il servizio si chiude da solo, al riavvio copia da Windows (Visualizzatore eventi) il motivo dell'arresto in sessioni.log come riga «ERRORE», così non serve cercarlo a mano.
- **Avvisi senza ripetizioni**: due avvisi che si alternavano (PC bloccato / processo di sistema chiuso) finivano nel registro due volte al secondo; ora ogni avviso al massimo una volta al minuto.
- **Registro più leggibile**: «nessuna uscita audio attiva» compare una volta sola invece di una riga ogni 5 secondi; gli avvisi normali di ffmpeg all'avvio del video diventano una riga con il conteggio; i collegamenti di prova dei servizi che verificano la porta non risultano più come «handshake non riuscito».
- **Spegnimento del PC nel registro**: quando il PC si spegne o si riavvia il servizio di Windows scrive «SERVIZIO fermato: il PC si spegne o si riavvia». Prima mancava, e un normale riavvio sembrava un arresto improvviso del servizio.

### 0.5.19 — 18 novembre 2026
- **Windows 7 SP1, 8 e 8.1**: nuovi pacchetti `win7` a 64 e 32 bit (installatore e versione senza installazione), compilati con .NET 6 come in YA-MS, perché .NET 8 su quei sistemi non parte. Si aggiornano da soli con i pacchetti `win7`; quelli per Windows 10 e 11 restano come prima.

### 0.5.18 — 16 novembre 2026
- **Più persone comandano insieme**: se due o più si collegano allo stesso PC, ora possono comandarlo tutti (fino a 5 in tutto), non più uno solo con gli altri a guardare. Gli altri entrano con le stesse regole del primo: richiesta da accettare oppure accesso senza conferma, con la password se è impostata. L'interruttore di mouse e tastiera e «Disconnetti» valgono per tutti; se il primo esce, la finestrella «comandato da» passa al successivo.

### 0.5.17 — 16 novembre 2026
- **Due porte scelte da te**: in Impostazioni › «Porte aperte sul router» si possono scrivere due porte aperte a mano sul router (inoltro TCP e UDP verso il PC, stesso numero dentro e fuori). Si provano per prime, anche con l'UPnP; vale la prima raggiungibile da internet. Con il servizio di Windows le apre il servizio.
- **Tipo di NAT riconosciuto meglio**: per capire se il NAT è «a cono» (perforabile) o simmetrico si interrogavano due server STUN di Google che a volte hanno lo stesso indirizzo, e così un NAT simmetrico (frequente con le chiavette e i router 4G/5G) sembrava «a cono», la previsione della porta non partiva e la perforazione UDP falliva. Ora il secondo server è di un altro gestore (Cloudflare) e due server con lo stesso indirizzo non valgono come due prove.
- **Porte che rispondono ma non sono del programma**: se i servizi di verifica trovano la porta aperta ma al programma non arriva nessun collegamento, a rispondere è un altro apparecchio (spesso la pagina del router sulla porta 80 o 443): la porta ora si considera chiusa, invece di mandare l'altro PC a bussare alla porta sbagliata.

### 0.5.16 — 16 novembre 2026
- **UPnP dall'apparecchio sbagliato**: in alcune case all'UPnP non risponde il router che porta a internet ma un altro apparecchio della rete (un ripetitore o nodo mesh in modalità router, un decoder, un router collegato a un altro router). Si riconosce perché il suo «IP esterno» sta nella stessa rete del PC (per esempio PC 192.168.1.186, «router» 192.168.1.157). Le porte che apre restano dentro quell'apparecchio, perciò ora il programma non lo usa e scrive nel registro di attivare l'UPnP sul router principale. Prima provava 6 porte inutili e si collegava solo con il collegamento inverso o con UDP.

### 0.5.15 — 15 novembre 2026
- **Dati nella cartella del programma**: impostazioni, chiavi, storico e registri stanno ora nella sottocartella `dati` di dove è installato IP-DESK-CTRL (Windows: `C:\Program Files\IP-DESK-CTRL\dati`; Linux: `/opt/ip-desk-ctrl/dati`; versione portatile e AppImage: accanto al programma). Al primo avvio tutto quello che c'era in AppData, in `~/.config` o in ProgramData si sposta lì da solo e la cartella vecchia si cancella: in AppData non si scrive più niente. Ogni utente ha la sua sottocartella `dati/utenti/<nome>`, leggibile solo da lui; la chiave del servizio di Windows sta in `dati/servizio`, leggibile solo dal sistema e dagli amministratori. Restano nelle cartelle del sistema solo macOS (l'app si sostituisce intera a ogni aggiornamento), Snap, Flatpak e Android.
- **Un solo registro**: `sessioni.log` e `errori.log` sono fusi in `sessioni.log`, in ordine di tempo; gli errori compaiono come righe «ERRORE». Anche il servizio di Windows scrive nello stesso file, così un problema si legge tutto di seguito.
- **Collegamento più rapido nelle reti chiuse**: 2 giri invece di 4. Al primo giro si chiede subito il collegamento inverso e parte in parallelo la strada solo UDP; al secondo le porte si invertono su 443, 8443, 80 o 8080.
- **Doppio NAT / CGNAT**: se l'IP che vede internet non è quello del router, si prova una sola porta invece di 6 (le altre sarebbero bloccate allo stesso modo dal router davanti) e le verifiche esterne non vengono più rifiutate per troppe richieste.
- **Aggiornamento prima della sessione**: collegandoti a un PC con una versione più vecchia, IP-DESK-CTRL gli chiede di aggiornarsi (fino a 3 volte, aspettando ogni volta che ricompaia con la versione nuova) e poi si collega. Su Windows con il servizio l'aggiornamento lo scarica e lo installa il servizio, anche se al PC non c'è nessuno; altrimenti il programma si aggiorna da solo dopo 5 secondi. Vale per i PC che hanno già almeno la 0.5.15: con le versioni prima la richiesta non si capisce e il collegamento parte subito. Se il PC remoto non può aggiornarsi da solo (Android, installazione da Flathub) lo dice subito e il collegamento parte senza aspettare.

### 0.5.14 — 14 novembre 2026
- **Tasto Windows e le sue combinazioni** (Win+R, Win+E, Win+D, Win+X…): con la finestra del PC remoto in primo piano ora vanno al PC remoto invece di aprire «Esegui» o il menu Start su questo. Restano a questo PC solo Win+L e Ctrl+Alt+Canc, che Windows non lascia intercettare (Ctrl+Alt+Canc si manda dal menu «Tasti»).
- **Windows 7 e 8**: l'installatore ora si ferma subito con un avviso («serve Windows 10 o successivo») invece di installare un programma che poi non parte con l'errore «GetSystemTimePreciseAsFileTime».

### 0.5.13 — 14 novembre 2026
- **Video compresso (H.264, H.265, AV1) che non partiva**: il visore buttava il primo fotogramma intero mentre riconosceva il flusso, quindi non decodificava niente e il PC comandato ripartiva ogni 4 secondi. Ora il primo fotogramma arriva; e se il visore non restituisce fotogrammi per due volte di fila, si torna da soli ai riquadri JPEG con un avviso.
- **Lingua automatica giusta**: con «Automatico» il programma per PC sceglieva sempre l'inglese; ora legge la lingua di Windows, di Linux (LANG/LANGUAGE) e di macOS.
- **Registro sempre in italiano**: alcune righe di `sessioni.log` comparivano tradotte (anche a metà); ora il registro resta in italiano qualunque sia la lingua scelta.

### 0.5.12 — 14 novembre 2026
- **36 lingue** (Impostazioni › «Lingua»): italiano, inglese, tedesco, francese, spagnolo, portoghese (anche brasiliano), olandese, svedese, norvegese, danese, islandese, estone, lettone, lituano, polacco, ceco, ungherese, rumeno, greco, russo, ucraino, turco, afrikaans, arabo, ebraico, urdu, hindi, bengalese, thailandese, indonesiano, filippino, cinese semplificato e tradizionale, giapponese, coreano. «Automatico» segue la lingua del sistema; la nuova lingua vale dal riavvio (pulsante «Riavvia ora»). Arabo, ebraico e urdu si leggono da destra a sinistra; lo schermo del PC remoto resta com'è.
- **Pacchetti Linux aggiornati senza password**: .deb, .rpm, Arch e Slackware installano una regola di sistema (polkit) che lascia girare senza password solo lo script di aggiornamento di IP-DESK-CTRL. Lo script non installa file passati dal programma: scarica da solo il pacchetto dalla release ufficiale su GitHub, ne controlla l'impronta SHA-256 e accetta solo versioni più nuove. Vale per l'utente della sessione attiva (anche quando il PC è comandato da IP-DESK-CTRL). Lo Snap chiede ancora la password.
- **Broker MQTT a scelta** (Impostazioni › «Broker MQTT»): uno per riga, anche cifrati con TLS (`mqtts://host:8883` o la porta 8883). Valgono subito, senza riavviare; con il servizio di Windows li usa anche lui. «Predefiniti» rimette hivemq, mosquitto ed emqx, cifrati con TLS dalla 0.5.37 (8883, 8886 per mosquitto).
- **Nuovi modi di installare**: **Scoop** (bucket in questo repository: `scoop bucket add ip-desk-ctrl https://github.com/ic8tem/IP-DESK-CTRL`, poi `scoop install ip-desk-ctrl`), **Chocolatey** (pacchetto `.nupkg` allegato alla release), **Flatpak** (`.flatpak` per x86_64 e aarch64, sessioni X11) e i manifesti per **winget** (nel catalogo quando Microsoft li accetterà). Tutti si aggiornano da soli come le altre versioni.
- Su Android le frasi con «dispositivo» ora si traducono anche loro.

### 0.5.11 — 14 novembre 2026
- **Tunnel per la radio**: il modello rigctld usa di qua la porta **4542** (arriva alla 4532 del PC remoto), perché la 4532 di qua è spesso già occupata da un rigctld locale (IP-TRX-CTRL, WSJT-X…); scegliendolo compare l'avviso con l'indirizzo da impostare.
- **Installatore di Windows**: nuova opzione «Scarica ffmpeg» (attiva di serie), che mette ffmpeg nella cartella del programma: il video compresso H.264/H.265/AV1 c'è subito, anche per il servizio.
- **Collegamento più rapido nelle reti difficili**: dal giro 3 dei tentativi la strada solo UDP parte in parallelo ai giri con le porte invertite, e vince la prima che riesce (prima partiva solo dopo il giro 4).

### 0.5.10 — 14 novembre 2026
- **Aggiornamenti automatici spiegati** nel README, nella wiki e nella pagina della release: ci sono per tutte le distribuzioni, tranne Android/Chromebook (solo avviso); i pacchetti di sistema Linux chiedono la password di amministratore.
- **Altre distribuzioni**: pacchetti per **Arch, Manjaro, EndeavourOS e Arch Linux ARM** (`.pkg.tar.zst`, x86_64 e aarch64), **AppImage** (un solo file per qualsiasi Linux, x86_64 e aarch64), **Snap** (amd64 e arm64), **Alpine Linux** e altre distribuzioni con musl (x64 e arm64), **Homebrew** sul Mac (`brew install --cask ip-desk-ctrl` dopo il `brew tap`). Anche questi si aggiornano da soli (pacman, snap, file AppImage sostituito, Homebrew aggiornato a ogni release). Nella guida c'è anche il Chromebook (APK Android o `.deb` nel Linux interno).

### 0.5.9 — 13 novembre 2026
- **Plancia del collegamento in alto, a sinistra o a destra** (Impostazioni › «Plancia del collegamento»): sotto resta la fascia arancione degli avvisi. La plancia è **sempre a scomparsa**: compare passando sulla linguetta o sul bordo scelto e si nasconde da sola, ma non mentre un suo menu è aperto. Di lato i comandi stanno in colonna e la linguetta col numero è scritta in verticale. Le finestre già aperte si spostano subito.
- **Guida e Ko-fi in alto** nella finestra principale, accanto allo stato «In linea». La guida apre la wiki.
- Controllo delle nuove versioni: ogni 30 minuti (come dalla 0.5.4).

### 0.5.8 — 12 novembre 2026
- **Audio del PC comandato senza uscita predefinita**: invece dell'errore «Audio di Windows non catturabile: Impossibile trovare elemento (0x80070490)» la cattura prova la prima uscita attiva; se il PC non ne ha (casse o cuffie scollegate o disattivate) lo dice chiaramente e riprova ogni 5 secondi, così l'audio parte da solo appena colleghi qualcosa. Se l'uscita sparisce durante il collegamento si riapre da sola.

### 0.5.7 — 12 novembre 2026
- **Copia e incolla di file da qualsiasi posizione, nei due versi**: su Windows gli appunti dei file si leggono e si scrivono con le funzioni di Windows (prima passavano da Avalonia, che con i file copiati in Esplora file non funzionava). I file copiati sul PC remoto con Ctrl+C arrivano da soli negli appunti di qua (fino a 2 GB); i file copiati qui si mandano con Ctrl+V nella finestra del PC remoto e di là si incollano appena arrivano. Niente rimbalzi: i file appena passati non tornano indietro.

### 0.5.6 — 12 novembre 2026
- **Più distribuzioni**: Windows ARM64 (PC con Snapdragon, con installatore e servizio), pacchetti **.rpm** per Fedora e openSUSE (x86_64, aarch64, armv7hl) e pacchetti **Slackware** (.txz) per Slackware ARM64, anche su Raspberry Pi, e Slackware64. Anche questi si aggiornano da soli (dnf, zypper o upgradepkg). Su Windows ARM64 ffmpeg si scarica nella versione ARM.

### 0.5.5 — 12 novembre 2026
- **L'aggiornamento automatico non interrompe i collegamenti**: se esce una versione nuova mentre comandi un PC o qualcuno comanda il tuo, compare solo il pulsante «Nuova versione» in alto a destra e l'installazione parte da sola appena si chiude l'ultimo collegamento (dopo il solito minuto per fermarla). «Aggiorna ora» la fa subito, con circa 45 secondi di interruzione e ripresa automatica.

### 0.5.4 — 12 novembre 2026
- **Aggiornamenti automatici**: il programma guarda ogni 30 minuti (prima ogni 12 ore) se è uscita una nuova versione. In alto a destra, accanto a «In linea», compare il pulsante **Nuova versione x.y.z**. Con l'opzione **Aggiornamenti automatici** (Impostazioni, attiva di serie) il riquadro si apre da solo e dopo 60 secondi la versione nuova si scarica, si controlla e si installa; il programma si riapre e i collegamenti riprendono. **Più tardi** la ferma per quella versione. Android: solo l'avviso.

### 0.5.3 — 12 novembre 2026
- **Finestre UAC con il servizio di Windows**: quando compariva la richiesta UAC l'immagine diventava nera («Cattura dello schermo non riuscita (BitBlt, errore 6)») e non si poteva rispondere. Ora cattura, mouse e tastiera girano su un thread che, a ogni cambio di desktop (UAC, schermata di blocco, Ctrl+Alt+Canc), viene rifatto nuovo e spostato sul desktop attivo: la finestra UAC si vede e si comanda. Nel registro delle sessioni compaiono le righe «AIUTO desktop attivo: Winlogon» / «Default».

### 0.5.2 — 11 novembre 2026
- **Porte sul router** (come IP-TRX-CTRL 0.2.8): il router si cerca prima con UPnP e solo dopo con NAT-PMP. Alcuni router rispondono a NAT-PMP ma rifiutano tutte le porte («Failed to create portmap», «overflow» oltre la porta 32767): ora, dopo 5 rifiuti, si prova l'altro protocollo, e con NAT-PMP le porte restano sotto 32768. Così si aprono anche 443, 80, 8443, 8080 per i visori su reti che fanno uscire solo quelle.
- **Copia/incolla di testi e file con i PC che hanno il servizio di Windows**: dalla 0.4 i collegamenti in arrivo li riceve il servizio, che non vede gli appunti dell'utente; ora testi e file passano dal processo di supporto, nei due versi, e i file ricevuti finiscono in Scaricati/IP-DESK-CTRL dell'utente.
- **Telefono**: la plancia di comando sta su una sola riga che scorre col dito (prima occupava mezzo schermo); il pulsante dei gesti si chiama «Gesti» (il simbolo non si vedeva); il menu dei monitor compare solo se il PC remoto ne ha più di uno.
- **Registro condivisibile dal telefono**: Informazioni › «Condividi il registro» lo manda per e-mail, WhatsApp…, per capire i collegamenti non riusciti.

### 0.5.1 — 11 novembre 2026
- **Telefono**: il numero si vede sempre intero (si rimpicciolisce per stare nella larghezza), il campo per il numero da chiamare è su tutta la larghezza con «Inquadra QR» e «Collegati» sotto, i titoli non si tagliano più.
- **Più visori insieme**: mentre uno comanda, fino a 4 altri possono collegarsi per **guardare** (solo visione: niente mouse, tastiera, file o tunnel). Chi è al PC accetta ognuno, oppure entrano da soli i numeri con accesso senza conferma; la finestrella «comandato da» dice quanti guardano e «Disconnetti» chiude tutti. Si può spegnere in Impostazioni.
- **Aggiornamento dal programma aperto**: quando esce una nuova versione compare un riquadro con «Aggiorna ora». Il programma scarica il file giusto, controlla l'impronta SHA-256 pubblicata da GitHub, lo installa da solo, si chiude e si riapre. I collegamenti aperti riprendono da soli: il PC comandato lascia rientrare senza conferma, per 5 minuti, chi era collegato; il visore si ricollega appena l'altro torna. Su Windows con il servizio l'installazione non chiede nulla (va bene anche quando il PC è comandato da remoto); senza, Windows chiede il permesso di amministratore. Linux .deb: password di amministratore; macOS: l'app si sostituisce da sola; Android: si apre il browser con l'APK.
- **Finestra del visore ridotta a icona**: il PC remoto va in pausa (un fotogramma al secondo) e la qualità automatica non scende più; alla riapertura arriva subito l'immagine intera. Durante i collegamenti Windows non rallenta più il programma né ffmpeg (risparmio energetico), e la qualità automatica risale più in fretta.
- **Collegamento inverso in 4 giri** invece di 2: al 3° e al 4° le porte si invertono, è il PC che chiama ad aprirne una nuova (al 4° tra 443, 8443, 80 e 8080, che escono quasi da ogni rete) prima di richiedere il collegamento.
- **Linux**: il pacchetto .deb installa da solo ffmpeg (video compresso), xrandr (risoluzione adatta) e gio (cartella condivisa).

### 0.5.0 — 11 novembre 2026
Si collega con la 0.4: le funzioni nuove si attivano quando entrambi i dispositivi hanno la 0.5.
- **Video compresso H.264, H.265 e AV1** al posto dei riquadri JPEG, con ffmpeg e i codificatori della scheda video (NVIDIA, Intel, AMD, Media Foundation, VideoToolbox) o x264: molta meno banda, più fluido con video e scorrimenti. Su Windows ffmpeg si scarica con un clic dalle impostazioni.
- **Tunnel di porte**: rigctld, flrig, fldigi o l'interfaccia web della radio del PC remoto raggiungibili da qui, nel collegamento cifrato.
- **Controllo preliminare delle versioni**: prima di collegarsi, e nello storico, il programma dice se l'altro dispositivo ha una versione diversa e cosa comporta.
- **Telefono e tablet come visore** (idee da Sofatap e bVNC):
  - **gesti personalizzabili** con quattro profili pronti (Sofatap, Abitudini da touchpad, Pressione per il clic destro, Come la 0.4) e un'azione per ogni gesto: tocco, doppio tocco a sinistra o a destra, tocco con due o tre dita, pressione lunga, tocca e tieni, scorrimento con uno o due dita;
  - **pannello scorciatoie**: tieni il dito, scorri per scegliere il tasto (Spazio, Invio, Esc, frecce, Copia, Incolla, Annulla, Alt+Tab, volume…) e solleva;
  - **tocco diretto** (si clicca dove si tocca) oltre al touchpad;
  - **zoom con due dita** e spostamento sull'immagine ingrandita;
  - **striscia di scorrimento** lungo il bordo destro;
  - **velocità del puntatore** regolabile (0,25–3×), tempi della pressione e del doppio tocco;
  - **barra dei tasti personalizzabile**, con i tasti che si ripetono tenendoli premuti;
  - **dettatura vocale** con il riconoscimento del telefono;
  - **mouse e tastiera Bluetooth o USB** collegati al telefono o al tablet (anche Samsung DeX): il tasto destro non chiude più il collegamento.
- **Microfono** dal visore al PC remoto: con un cavo audio virtuale (VB-CABLE su Windows, BlackHole su Mac; su Linux il microfono virtuale si crea da solo) la tua voce diventa il microfono dei programmi di là, anche della radio.
- **Volume del PC remoto** (+, −, muto) dalla plancia, dal pannello scorciatoie e dalla barra dei tasti.
- **Risoluzione adatta**: il PC remoto passa alla risoluzione più adatta alla finestra o al telefono e a fine collegamento torna com'era (Windows e Linux X11).
- **Cartella condivisa**: una cartella del visore compare sul PC remoto come un disco (Windows: lettera di unità; Linux: GVFS; macOS: Finder), anche in sola lettura.

### 0.4.1 — 11 novembre 2026
- **La X non chiude più il programma**: nasconde la finestra e IP-DESK-CTRL resta attivo, con l'icona vicino all'orologio (barra dei menu su macOS). Il PC resta raggiungibile e i collegamenti aperti non si interrompono. Si riapre con un clic sull'icona o riavviandolo; si esce con clic destro sull'icona › «Esci da IP-DESK-CTRL» o con Impostazioni › «Esci dal programma».
- Un solo programma per utente: riavviarlo mentre è nascosto mostra la finestra di quello già attivo.
- Con l'avvio automatico all'accesso a Windows il programma parte nascosto, solo con l'icona.

### 0.4.0 — 11 novembre 2026 (protocollo 3)
- **Collegamento solo UDP**: se la connessione TCP non passa (nessuna porta aperta, niente UPnP), il collegamento va su un canale UDP affidabile e cifrato, attraverso il foro aperto nei NAT.
- **Rete nel servizio di Windows**: il PC è raggiungibile anche prima dell'accesso dell'utente, subito dopo l'accensione.
- **Riavvio del PC remoto** dalla plancia, con ricollegamento automatico.
- **Password facoltativa** per l'accesso senza conferma; il visore può ricordarla.
- **Wake-on-LAN** per accendere un PC della stessa rete dalla cronologia.
- **QR del numero**, da inquadrare con il telefono.
- **Avviso di nuova versione** con il link per scaricarla.
- **Legame con IP-TRX-CTRL**.
- **Pulsante «♥ Sostieni il progetto»** (Ko-fi) nelle impostazioni e nelle informazioni.
- **Sicurezza**: la chiave privata del PC resta dentro il servizio, che firma per conto del programma; sul PC si salva solo una verifica della password, che non basta per entrare.

### 0.3.1 — 11 novembre 2026
- **Audio su Windows**: riproduzione con WASAPI sull'uscita predefinita; se non va, prova ogni uscita waveOut.
- Se l'uscita audio sparisce o non c'è (errore «BadDeviceId»), il programma lo dice chiaramente e la riapre appena torna disponibile.

### 0.3.0 — 11 novembre 2026
- **Servizio di Windows** (facoltativo, scelto nell'installazione): il visore vede e comanda anche le finestre UAC, la schermata di blocco e i programmi avviati come amministratore.
- **Ctrl+Alt+Canc** dalla plancia.

### 0.2.1 — 11 novembre 2026
- Avvisi chiari quando il PC remoto è bloccato o lo schermo è nero.
- Nel registro delle sessioni: avvisi, monitor e fotogrammi ricevuti, per capire i problemi.

### 0.2.0 — 11 novembre 2026 (protocollo 2)
- **App Android** (APK firmato), sia come visore sia come host: il telefono si può comandare da un PC.
- **Copia/incolla** tra i dispositivi.
- **File tra i PC** con il trascinamento (drag and drop).
- Testo Unicode da tastiera (lettere accentate e simboli).

### 0.1.0 — 11 novembre 2026 (protocollo 1)
- Prima versione: desktop remoto cifrato (ECDH P-256, AES-256-GCM) per Windows a 64 e 32 bit, macOS, Linux e Raspberry Pi.
- Numero fisso di 10 cifre per ogni PC; ritrovo sui broker MQTT di IP-TRX-CTRL.
- Apertura delle porte come in IP-TRX-CTRL: UPnP/NAT-PMP, verifica dall'esterno, collegamento inverso, prova delle porte in uscita, UDP.
- Cronologia dei collegamenti con alias.
- Più monitor, audio del PC remoto.
- Zoom in percentuale e schermo intero, con la plancia di comando in alto al centro.

## Guida

La guida passo per passo è nella [wiki](https://github.com/ic8tem/IP-DESK-CTRL/wiki).

## Sostieni il progetto

IP-DESK-CTRL è gratuito e senza pubblicità. Se ti è utile puoi offrire un caffè su [Ko-fi](https://ko-fi.com/ic8tem): il pulsante «♥ Sostieni il progetto» è anche nelle impostazioni del programma.

## Licenza

IP-DESK-CTRL è software libero, Copyright (C) 2026 Costantino IC8TEM, distribuito secondo la **GNU General Public License versione 3 o successiva** (file [`LICENSE`](LICENSE)), senza alcuna garanzia. Le licenze dei componenti di terze parti sono in `THIRD-PARTY-NOTICES.txt` e nella finestra «Informazioni e licenze».
