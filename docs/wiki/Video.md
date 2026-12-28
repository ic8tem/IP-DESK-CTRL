# Video compresso (H.264, H.265, AV1)

Dalla 0.5 lo schermo del PC remoto può viaggiare come **video compresso** invece che a riquadri JPEG: a parità di qualità consuma molta meno banda ed è molto più fluido con video, scorrimenti e finestre che si muovono.

## Cosa serve

**ffmpeg** su tutti e due i PC (il visore e quello comandato):

| Sistema | Come averlo |
|---|---|
| Windows 64 bit | Impostazioni › **Scarica ffmpeg** (circa 150 MB, una volta sola) |
| Linux, Raspberry Pi | `sudo apt install ffmpeg` |
| macOS | `brew install ffmpeg` |

Senza ffmpeg da una delle due parti si usano i riquadri JPEG come prima. Su Android, per ora, sempre riquadri.

Per toglierlo: Impostazioni › **Disinstalla ffmpeg** (su Windows; su Mac e Linux il programma indica il comando, `brew uninstall ffmpeg` o `sudo apt remove ffmpeg`). Si può riscaricare quando vuoi.

## Codec e scheda video

Il PC comandato prova all'inizio i codificatori disponibili e usa, in quest'ordine:

1. **AV1** o **H.265** con la scheda video (NVIDIA NVENC, Intel Quick Sync, AMD AMF, Media Foundation di Windows, VideoToolbox del Mac);
2. **H.264** con la scheda video;
3. **H.264** software (x264, preimpostazione ultraveloce a bassa latenza).

Nella plancia, il menu **Video automatico** permette di forzare **H.264**, **H.265**, **AV1** o i **Riquadri JPEG**. Le statistiche in alto mostrano il codec e il codificatore in uso.

Se il visore non riesce a decodificare H.265, il PC comandato passa a H.264 prima di tornare ai riquadri JPEG (dalla 0.7.4).

**Grafica integrata Intel (Quick Sync).** Con più monitor collegati al PC comandato non si usa, perché la stessa grafica che disegna i monitor ha bloccato tutto il PC mentre codificava: si codifica in software e nel registro compare «VIDEO grafica integrata Intel (Quick Sync) non usata con … monitor collegati». Con un monitor solo, in automatico si usa solo per H.264 (i blocchi sono stati visti con `hevc_qsv`). Se il PC ha soltanto la grafica Intel, le stesse regole valgono anche per i codificatori Media Foundation di Windows (`h264_mf`, `hevc_mf`).

## Qualità

| Qualità | Velocità del video |
|---|---|
| Rete locale (bassa latenza) | 20 Mbit/s, 60 fotogrammi al secondo |
| Alta | 12 Mbit/s |
| Automatica | 6 Mbit/s (10 Mbit/s e 50 fotogrammi al secondo se il collegamento è diretto e il ping sta sotto i 12 ms) |
| Media | 4 Mbit/s |
| Bassa | 1,5 Mbit/s a metà risoluzione |

Le altre qualità vanno a 25 fotogrammi al secondo. Quando codifica la scheda video (Quick Sync, NVENC, AMF…) si resta comunque al massimo a 30 fotogrammi al secondo e 12 Mbit/s, per prudenza dopo i blocchi visti con `hevc_qsv`.

### Banda adattata alla linea

In qualità **Automatica** (dalla 0.6.6) la banda segue quello che la linea porta davvero, utile sul 4G e sulle linee lente. Ogni 2 secondi il PC comandato guarda se il video è rimasto fermo ad aspettare le conferme del visore:

- se succede spesso, la banda scende, al più del 30 % per volta e mai sotto una soglia legata alla risoluzione (circa 1,5 Mbit/s a 1920×1080): così l'immagine resta nitida e calano piuttosto i fotogrammi al secondo;
- dopo 6 secondi senza blocchi risale del 30 %, fino al massimo della qualità.

Nel registro compare «VIDEO banda adattata alla linea». In rete locale (dalla 0.7.5) si scende solo se il video resta fermo per due controlli di fila, e il passaggio tra la modalità veloce a 50 fotogrammi al secondo e quella normale chiede che la condizione duri 10 secondi, con almeno un minuto tra un cambio e l'altro: quando il Wi-Fi rallenta per un attimo il codificatore non riparte più ogni volta.

## Schermo fermo

Se lo schermo del PC comandato non cambia e chi guarda non muove il mouse e non preme tasti, la cattura rallenta: dopo 3 secondi 5 volte al secondo, dopo 30 secondi 2 volte al secondo. Con piccoli cambiamenti (un orologio, un cursore che lampeggia) e nessun comando scende a 10 immagini al secondo. Basta un movimento del mouse (anche sul PC comandato), un tasto o un cambio dello schermo per tornare subito alla velocità piena. Nelle sessioni lunghe la scheda grafica lavora molto meno; nel registro della sessione compare «SCHERMO fermo da 30 s».

## Immagine adattata alla finestra

Con lo zoom su **Adatta**, il PC remoto non manda più pixel di quelli che la finestra di chi guarda può mostrare: uno schermo 4K visto in una finestra da 1280×720 viaggia a 1280×720. Si risparmia banda e lavoro su entrambi i PC, senza perdere niente a video. Con uno zoom fisso (100 %, 150 %…) o ingrandendo con le dita sul telefono torna l'immagine a risoluzione piena. Funziona anche con chi ha solo la visione, perché non cambia la risoluzione del PC remoto (quella la cambia il pulsante **Risoluzione adatta**). Serve la versione 0.5.32 su entrambi i PC.

Se ffmpeg si ferma, il programma torna da solo ai riquadri e lo dice.
