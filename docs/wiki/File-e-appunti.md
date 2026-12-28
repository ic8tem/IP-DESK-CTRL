# File e appunti

## Gestione file a due pannelli

Da **File ▾ › Gestione file a due pannelli…** si apre una finestra con **a sinistra questo PC** e **a destra il PC remoto**. In ogni pannello c'è l'elenco dei dischi e delle cartelle utente (Desktop, Documenti, Scaricati, Immagini), il percorso (si può scrivere), ↑ per la cartella superiore e ⟳ per aggiornare.

- **Trasferire**: seleziona file o cartelle e premi **→** (da qui al PC remoto) o **←** (dal PC remoto a qui); oppure doppio clic su un file, oppure trascinalo nell'altro pannello. Si possono anche trascinare file da Esplora risorse sul pannello del PC remoto.
- **Nuova cartella**, **Rinomina** (F2) ed **Elimina** (Canc, con conferma) valgono sul pannello evidenziato.
- I trasferimenti vanno **in coda**, uno alla volta, con avanzamento e velocità; «Ferma i trasferimenti» li interrompe.

Sul PC remoto si lavora con i permessi dell'utente collegato, anche quando il collegamento lo riceve il servizio di Windows. Serve la 0.5.22 su tutti e due i PC; funziona anche dove il trascinamento è bloccato da Windows.

## Copia e incolla

Testi, **immagini** e **file** copiati su un PC si incollano sull'altro, **nei due versi**, con i soliti Ctrl+C e Ctrl+V (Cmd sul Mac). Il testo copiato prima di collegarsi arriva subito.

Il pulsante **Appunti** della plancia (dalla 0.7.4) è acceso di serie. Spento, testo, immagini e file copiati non passano più da soli in nessuno dei due versi; la scelta si ricorda per ogni PC. Riaccendendolo non parte niente di quello copiato nel frattempo. I file si possono sempre mandare con **File ▾** o trascinandoli.

## File dal tuo PC al PC remoto

- Copia file o cartelle **da qualsiasi posizione** di questo PC (Esplora file, desktop, Finder…) con Ctrl+C, poi clicca nella finestra del PC remoto dove vuoi incollarli e premi **Ctrl+V**: i file partono, e di là si incollano da soli appena arrivano.
- Oppure **trascinali** sulla finestra del PC remoto: vengono incollati lì dove li lasci. Su un PC remoto Windows, lasciati sopra l'icona di una cartella (in Esplora file o sulla Scrivania) finiscono dentro quella cartella; nello spazio vuoto di Esplora file vanno nella cartella aperta.
- Oppure **File ▾ › Manda i file copiati su questo PC** o **File ▾ › Scegli file da mandare…**.

Un secondo Ctrl+V degli stessi file non li rimanda: incolla di là la copia già arrivata.

## File dal PC remoto al tuo PC

Sul PC remoto seleziona file o cartelle **in qualsiasi posizione** e premi **Ctrl+C**: arrivano da soli (fino a 2 GB) in `Scaricati/IP-DESK-CTRL` e finiscono negli appunti di questo PC. Poi incollali dove vuoi con **Ctrl+V**. La barra in basso nella finestra mostra l'avanzamento.

Sopra i 2 GB, o per file che erano già copiati prima di collegarti, usa **File ▾ › Prendi qui i file copiati sul PC remoto**.

Con il PC remoto Windows i file si possono anche **trascinare fuori** dalla finestra del visore. Su Windows arrivano proprio dove li lasci: sulla Scrivania, in una cartella aperta in Esplora file o sopra l'icona di una cartella. Su Mac e Linux arrivano sulla Scrivania. Lasciati su un'altra finestra restano in `Scaricati/IP-DESK-CTRL` e negli appunti.

## Ripresa dopo una caduta

Se il collegamento cade mentre si mandano file e torna entro 30 minuti, il trasferimento riparte da dove era rimasto invece che da capo (serve la 0.6.0 o successiva da tutte e due le parti).

## Cartella condivisa come disco

Da **File ▾ › Condividi una cartella come disco del PC remoto…** scegli una cartella di qui: sul PC remoto compare come un **disco** e i programmi di là possono aprire, modificare e salvare i file direttamente lì. Con **…in sola lettura** di là si possono solo leggere. Si toglie da **File ▾ › Togli la cartella condivisa**, e comunque alla fine del collegamento.

| PC remoto | Dove compare |
|---|---|
| Windows | Una lettera di unità (Z:, Y:…) in Esplora file. Serve il servizio **WebClient** (Client WebDAV), di solito già presente; i file oltre 50 MB vanno copiati con «File ▾». |
| Linux | Nel file manager (GVFS, con `gio`). |
| macOS | Nel Finder, in /Volumes. |

I file passano nel canale cifrato del collegamento: sul PC remoto c'è solo un piccolo server raggiungibile da quel PC stesso, con un indirizzo segreto. Dal telefono si condivide la cartella dei file ricevuti. Chi è al PC remoto può rifiutare le cartelle condivise (Impostazioni).

## Dove finiscono

I file ricevuti vanno nella cartella **`Scaricati/IP-DESK-CTRL`** e finiscono anche negli appunti, pronti per Ctrl+V. La cartella si apre da Impostazioni › **File ricevuti** o dalla plancia con **File ▾ › Apri la cartella dei file ricevuti**.
